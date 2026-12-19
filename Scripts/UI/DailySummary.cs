using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class DailySummary : Control
{
    private GameManager game;
    private const int Line = 53;
    private const float WritingSpeed = 32f;
    private const float MinimumWritingSeconds = 0.42f;
    private const float PenReferencePageHeight = 1695f;
    private const string Cards = "res://Assets/Images/UI/Explore/Strategy/Cards/";
    private static readonly Color Ink = new("#412c21");
    private static readonly Color[] TalentColors = { new("#276038"), new("#18598c"), new("#753d96"), new("#a34c09") };
    private readonly List<(TextureRect Icon, Label Number)> rewards = new();
    private Control stage, content;
    private ScrollContainer page;
    private TextureRect walletIcon;
    private Label balance, hint;
    private Node2D pen;
    private AudioStreamPlayer writingSound;
    private float writingVolume;
    private Label writingLabel;
    private Tween writingTween;
    private TaskCompletionSource writingCompletion;
    private int y = 114;
    private bool canClose;
    private Vector2? press;

    public override async void _Ready()
    {
        stage = GetNode<Control>("Stage");
        page = stage.GetNode<ScrollContainer>("Page");
        SetProcess(false);
        content = page.GetNode<Control>("Content");
        walletIcon = stage.GetNode<TextureRect>("Wallet/Icon");
        hint = stage.GetNode<Label>("Hint");
        pen = stage.GetNode<Node2D>("Pen");
        writingSound = GetNode<AudioStreamPlayer>("WritingSound");
        writingVolume = writingSound.VolumeLinear;
        if (writingSound.Stream is AudioStreamMP3 stream)
        {
            var loop = (AudioStreamMP3)stream.Duplicate();
            loop.Loop = true;
            writingSound.Stream = loop;
        }
        VisibilityChanged += OnVisibilityChanged;
        try
        {
            game = GameManager.Instance;
            game.TimeChanged += OnTimeChanged;
            var today = game.Today;
            int gain = today.TotalXp;
            var (before, awarded) = today.Settle(game.SummaryKey);
            balance = TextAt(walletIcon.GetParent<Control>(), "", 72, 0, 154, 67, 40, new Color("#fff2c7"), true);
            balance.HorizontalAlignment = HorizontalAlignment.Right;
            UpdateBalance(before);
            await OpenBook();
            await Write(TextAt(content, "今日总结", 5, 4, 730, 96, 60, Ink, true));
            await ShowResults(today, awarded);
            await ShowGrowth(today);
            SetProcess(false);
            if (awarded)
            {
                await Wait(0.55);
                await FlyRewards(before, gain);
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception error)
        {
            if (!IsInstanceValid(this) || !IsInsideTree()) return;
            GD.PushError(error.ToString());
            hint.Text = "结算异常，点击关闭";
        }
        SetProcess(false);
        hint.Show();
        canClose = true;
    }

    // 当晚复用已完成的页面，保留回家时的数字和图片，天亮后释放。
    internal void ScrollToTop() => page.ScrollVertical = 0;

    private void OnTimeChanged(int period, int day)
    {
        if (period != GameManager.MaxTimePeriod)
            UIManager.Instance.DeleteUI(this);
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(game)) game.TimeChanged -= OnTimeChanged;
        VisibilityChanged -= OnVisibilityChanged;
        FinishWriting(cancel: true);
        if (IsInstanceValid(writingSound)) writingSound.Stream = null;
    }

    private async Task OpenBook()
    {
        var book = stage.GetNode<DiaryNotebook>("Book");
        book.SetOpeningProgress(0);
        Modulate = new Color(1, 1, 1, 0);
        GetNode<AudioStreamPlayer>("OpenSound").Play();
        var tween = CreateTween().SetIgnoreTimeScale(true);
        tween.TweenProperty(this, "modulate:a", 1f, 0.28);
        tween.Parallel().TweenMethod(Callable.From<float>(book.SetOpeningProgress), 0f, 1f, 1.0);
        await ToSignal(tween, Tween.SignalName.Finished);
    }

    private async Task ShowResults(DailyResults today, bool awarded)
    {
        var config = ConfigManager.Instance;
        var names = today.Buildings.Select(pair => config.buildingDic[pair.Key].Name +
            (pair.Value > 1 ? $"x{pair.Value}" : ""));
        var places = today.Buildings.Count == 0 ? "无" : string.Join("、", names);
        var visitsText = $"{places}，探索{today.Flips}次";
        await Row("探索建筑：", visitsText, awarded ? today.SearchXp : 0);
        foreach (var (id, visits) in today.Buildings)
            await Picture(Buildings.LoadPortrait(config.buildingDic[id].Image), visits > 1 ? visits : 0);
        EndPictures();

        await Row("获得物品：", $"{today.ItemCount} 个，获得高品质物品：{today.EpicCount} 个",
            awarded ? today.ItemXp : 0);
        foreach (var (id, count) in today.EpicItems)
            await Picture(WarehouseItem.GetFittedIcon(UIManager.Instance.GetItemIcon(id)), count, isItem: true);
        EndPictures();

        if (today.Zombies + today.Elites == 0) return;
        var kills = new List<string>();
        if (today.Zombies > 0) kills.Add($"{today.Zombies} 个丧尸");
        if (today.Elites > 0) kills.Add($"{today.Elites} 个精英丧尸");
        await Row("解决掉了", " " + string.Join("和 ", kills), awarded ? today.BattleXp : 0);
        if (today.Zombies > 0) await Picture(GD.Load<Texture2D>(Cards + "zombie.png"), today.Zombies);
        if (today.Elites > 0) await Picture(GD.Load<Texture2D>(Cards + "elite-zombie.png"), today.Elites);
        EndPictures();
    }

    private async Task Row(string heading, string description, int xp)
    {
        int width = xp > 0 ? 570 : 730;
        await WriteLine(heading, description, width, Ink, true, 29);
        if (xp > 0)
        {
            var group = Block(576, y - Line, 160, Line);
            var icon = ImageAt(group, walletIcon.Texture, 0, -5, 64, 64);
            icon.PivotOffset = icon.Size / 2;
            icon.Rotation = walletIcon.Rotation;
            var number = TextAt(group, $"x{xp}", 68, 0, 92, Line, 35, new Color("#104748"), true);
            rewards.Add((icon, number));
            await Fade(group);
        }
    }

    private async Task WriteLine(string prefix, string text, int width, Color color, bool bold, int size)
    {
        var heading = TextAt(content, prefix, 5, y, 0, Line, size, color, bold);
        int offset = Mathf.CeilToInt(heading.GetMinimumSize().X);
        var body = TextAt(content, "", 5 + offset, y, width - offset, Line, size, Ink);
        if (bold && body.GetThemeFont("font").GetStringSize(text, fontSize: size).X > width - offset)
            text = text.Replace("，探索", "，\n探索");
        body.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        body.AddThemeConstantOverride("line_spacing", Line - size);
        body.Text = text;
        int height = Line * Math.Max(1, body.GetLineCount());
        if (height > Line)
        {
            body.VerticalAlignment = VerticalAlignment.Top;
            body.Position += new Vector2(0, (Line - size) / 2f);
        }
        RevealThrough(y + height);
        body.Hide();
        await Write(heading);
        body.Show();
        await Write(body);
        y += height;
    }

    private int pictureX = 5;
    private int pictureHeight;
    private async Task Picture(Texture2D texture, int count, bool isItem = false)
    {
        if (texture == null) return;
        int height = (isItem ? 2 : 3) * Line;
        int width = isItem ? height : Mathf.Clamp(Mathf.RoundToInt(height * texture.GetSize().Aspect()), 148, 225);
        pictureHeight = height;
        if (pictureX + width > 735)
        {
            pictureX = 5;
            y += height + 8;
        }
        RevealThrough(y + height);
        var group = Block(pictureX, y, width, height);
        int inset = isItem ? 5 : 0;
        ImageAt(group, texture, inset, inset, width - 2 * inset, height - 2 * inset);
        if (count > 0)
        {
            int badgeSize = isItem ? 28 : 34;
            var badge = TextAt(group, $"x{count}", 0, height - badgeSize - 12,
                width - (isItem ? 2 : 8), badgeSize + 10, badgeSize, Colors.White, true);
            badge.HorizontalAlignment = HorizontalAlignment.Right;
            badge.AddThemeColorOverride("font_outline_color", Colors.Black);
            badge.AddThemeConstantOverride("outline_size", isItem ? 6 : 8);
        }
        pictureX += width + (isItem ? 18 : 26);
        await Fade(group);
    }

    private void EndPictures()
    {
        y += pictureHeight;
        pictureHeight = 0;
        pictureX = 5;
        y += Line;
    }

    private async Task ShowGrowth(DailyResults today)
    {
        RevealThrough(y + 3 * Line);
        var stats = Block(5, y, 730, 3 * Line);
        string[] names = { "强健", "速度", "智力" };
        string[] icons = { "strong", "speed", "brain" };
        for (int i = 0; i < names.Length; i++)
        {
            TextAt(stats, names[i] + "提升：", 0, i * Line, 170, Line, 32, Ink, true);
            ImageAt(stats, GD.Load<Texture2D>($"res://Assets/Images/UI/{icons[i]}.png"), 175, i * Line + 5, 43, 43);
            TextAt(stats, today.AttributeGains[i].ToString("+0;-0;0"), 240, i * Line, 200, Line, 33, Ink);
        }
        await Fade(stats);
        y += 4 * Line;
        RevealThrough(y + Line);
        if (today.Talents.Count == 0)
        {
            await WriteLine("获得天赋：", "无", 730, Ink, true, 32);
            return;
        }
        await Write(TextAt(content, "获得天赋", 5, y, 730, Line, 32, Ink, true));
        y += Line;
        foreach (int id in today.Talents)
        {
            var talent = ConfigManager.Instance.talentDic[id];
            await WriteLine(talent.Name, "：" + talent.Effect, 730,
                TalentColors[Math.Clamp(talent.Rarity, 1, 4) - 1], false, 32);
        }
    }

    private void RevealThrough(int bottom)
    {
        if (bottom <= page.Size.Y) return;
        content.CustomMinimumSize = new Vector2(740, bottom);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        // ScrollContainer 在子节点重新布局后才会更新滚动范围。
        page.ScrollVertical = (int)(content.CustomMinimumSize.Y - page.Size.Y);
    }

    private async Task FlyRewards(long before, int amount)
    {
        if (page.ScrollVertical > 0)
        {
            var scroll = CreateTween().SetIgnoreTimeScale(true);
            scroll.TweenProperty(page, "scroll_vertical", 0, 0.35);
            await ToSignal(scroll, Tween.SignalName.Finished);
        }
        var flight = CreateTween().SetIgnoreTimeScale(true).SetParallel();
        var target = walletIcon.GlobalPosition + walletIcon.PivotOffset;
        int index = 0;
        foreach (var (icon, number) in rewards)
        {
            flight.TweenProperty(number, "modulate:a", 0f, 0.14);
            var start = icon.GlobalPosition;
            icon.Reparent(stage);
            icon.GlobalPosition = start;
            double delay = 0.14 + index++ * 0.09;
            var destination = target - icon.PivotOffset;
            flight.TweenMethod(Callable.From<float>(t =>
            {
                icon.GlobalPosition = start.Lerp(destination, t) + Vector2.Right * (92 * Mathf.Sin(Mathf.Pi * t));
                icon.Scale = Vector2.One * (1f - 0.38f * t);
            }), 0f, 1f, 0.56).SetDelay(delay).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            flight.TweenCallback(Callable.From(icon.Hide)).SetDelay(delay + 0.56);
        }
        await ToSignal(flight, Tween.SignalName.Finished);
        var count = CreateTween().SetIgnoreTimeScale(true);
        count.TweenMethod(Callable.From<float>(t => UpdateBalance(before + (long)(amount * t))), 0f, 1f, 1.0);
        await ToSignal(count, Tween.SignalName.Finished);
        UpdateBalance(before + amount);
    }

    private void UpdateBalance(long value)
    {
        balance.Text = value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        balance.AddThemeFontSizeOverride("font_size", Math.Min(40, 278 / balance.Text.Length));
    }

    private Control Block(int x, int top, int width, int height)
    {
        var group = new Control { Position = new(x, top), Size = new(width, height), MouseFilter = MouseFilterEnum.Ignore };
        content.AddChild(group);
        return group;
    }

    private static TextureRect ImageAt(Control parent, Texture2D texture, int x, int top, int width, int height)
    {
        var image = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = texture, Position = new(x, top), Size = new(width, height), MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear
        };
        parent.AddChild(image);
        return image;
    }

    private static Label TextAt(Control parent, string text, int x, int top, int width, int height,
        int size, Color color, bool bold = false)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeFontSizeOverride("font_size", size);
        if (bold)
        {
            label.AddThemeColorOverride("font_outline_color", color);
            label.AddThemeConstantOverride("outline_size", 2);
        }
        parent.AddChild(label);
        label.Position = new(x, top);
        label.Size = new(width, height);
        return label;
    }

    private Task Write(Label label)
    {
        if (!IsVisibleInTree()) return Task.CompletedTask;

        int characters = 0;
        foreach (var rune in label.Text.EnumerateRunes()) characters++;
        if (characters == 0) return Task.CompletedTask;

        label.VisibleCharactersBehavior = TextServer.VisibleCharactersBehavior.CharsAfterShaping;
        label.VisibleCharacters = 0;
        pen.Scale = Vector2.One * (page.Size.Y / PenReferencePageHeight);
        writingLabel = label;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        writingCompletion = completion;

        float duration = Mathf.Max(MinimumWritingSeconds, characters / WritingSpeed);
        if (writingSound.Stream != null)
        {
            float maxStart = Mathf.Max(0f, (float)writingSound.Stream.GetLength() - duration - 0.1f);
            writingSound.VolumeLinear = 0.001f;
            writingSound.Play(Random.Shared.NextSingle() * Mathf.Min(1.4f, maxStart));
        }

        writingTween = CreateTween().SetIgnoreTimeScale(true);
        writingTween.TweenMethod(Callable.From<float>(time => UpdateWriting(time, duration, characters)),
            0f, duration, duration);
        writingTween.TweenCallback(Callable.From(() => FinishWriting()));
        return completion.Task;
    }

    private void UpdateWriting(float time, float duration, int characters)
    {
        float progress = time / duration * characters;
        int index = Mathf.Min((int)progress, characters - 1);
        writingLabel.VisibleCharacters = index + 1;

        float fade = Mathf.SmoothStep(0f, 0.12f, time)
            * (1f - Mathf.SmoothStep(duration - 0.12f, duration, time));
        writingSound.VolumeLinear = writingVolume * Mathf.Max(0.001f, fade);

        var bounds = writingLabel.GetCharacterBounds(index);
        if (!bounds.HasArea()) return;

        float bob = Mathf.Sin(time * Mathf.Tau * 3f);
        var tip = bounds.Position + new Vector2(
            bounds.Size.X * Mathf.Lerp(0.10f, 0.95f, Mathf.Clamp(progress - index, 0f, 1f)),
            bounds.Size.Y * (5f / 6f) + bob * 3f);
        pen.GlobalPosition = writingLabel.GetGlobalTransform() * tip;
        pen.Rotation = bob * 0.025f;
        pen.Modulate = new Color(1f, 1f, 1f, fade);
        pen.Visible = page.GetGlobalRect().HasPoint(pen.GlobalPosition);
    }

    private void FinishWriting(bool cancel = false)
    {
        if (writingCompletion == null) return;

        writingTween?.Kill();
        writingTween = null;
        if (!cancel && IsInstanceValid(writingLabel))
            writingLabel.VisibleCharacters = -1;
        if (IsInstanceValid(pen)) pen.Hide();
        if (IsInstanceValid(writingSound)) writingSound.Stop();

        var completion = writingCompletion;
        writingLabel = null;
        writingCompletion = null;
        if (cancel) completion.TrySetCanceled();
        else completion.TrySetResult();
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
            FinishWriting(cancel: IsQueuedForDeletion());
    }

    private async Task Fade(Control group)
    {
        group.Modulate = new Color(1, 1, 1, 0);
        var tween = CreateTween().SetIgnoreTimeScale(true);
        tween.TweenProperty(group, "modulate:a", 1f, 0.23);
        await ToSignal(tween, Tween.SignalName.Finished);
    }

    private async Task Wait(double seconds)
    {
        await ToSignal(GetTree().CreateTimer(seconds, ignoreTimeScale: true), SceneTreeTimer.SignalName.Timeout);
    }

    public override void _Input(InputEvent input)
    {
        if (!IsVisibleInTree()) return;
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse)
        {
            if (mouse.Pressed)
            {
                press = canClose ? mouse.Position : null;
                if (writingCompletion != null)
                {
                    GetViewport().SetInputAsHandled();
                    FinishWriting();
                }
            }
            else if (canClose && press.HasValue && press.Value.DistanceTo(mouse.Position) < 12)
            {
                GetViewport().SetInputAsHandled();
                press = null;
                Hide();
                UIManager.Instance.ShowUI(Paths.MainUI);
            }
            return;
        }
        if (input is InputEventKey key)
        {
            GetViewport().SetInputAsHandled();
            if (key is { Keycode: Key.Space, Pressed: true, Echo: false })
                FinishWriting();
        }
    }
}
