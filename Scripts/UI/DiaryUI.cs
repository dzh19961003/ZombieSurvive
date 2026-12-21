using Godot;
using MyProject;
using System;
using System.Diagnostics;

/// <summary>
/// 日记面板：封面翻开后先写日期与天气，稍停后写正文，后续段落点按续写。
/// 点击提示跟随最后一段，全文写完后提示关闭。
/// 由 StartMenu.OpenDiary() 创建并调用 Show()。
/// </summary>
public partial class DiaryUI : Control
{
    [Signal]
    public delegate void WritingStartedEventHandler();

    private const double OpeningSeconds = 1.0;
    private const double BodyStartDelaySeconds = 0.5;
    private const double ReviewEntranceSeconds = 0.35;
    private const float ReviewStartScale = 0.4f;
    private const float PenFadeInSeconds = 0.18f;
    private const float PenPassSeconds = 0.75f;
    private const float WritingTailSeconds = 0.3f;
    private const float PenFadeOutStart = PenPassSeconds - 0.15f;
    private const float PenReferencePageHeight = 1695.0f;
    private const float PenLowestTipRatio = 5.0f / 6.0f;
    private const string ContinueHint = "点击续写日记";
    private const string CloseHint = "点击关闭日记本";

    private Label dateLabel;
    private Control titleRow;
    private VBoxContainer contentBox;
    private Label hintLabel;
    private Panel panel;
    private ColorRect backdrop;
    private DiaryNotebook notebook;
    private string pendingBody;
    private string entryKey;
    private bool review;
    private long? entranceStartedAt;
    private long? openingStartedAt;
    private long? bodyDelayStartedAt;
    private bool closeHintPending;
    private bool canClose;
    private bool closeTapStarted;
    private Node2D _pen;
    private AudioStreamPlayer _openSound;
    private AudioStreamPlayer _writingTemplate;
    private AudioStreamPlayer _writingSound;
    private float _writingVolume;
    private Label _pendingParagraph;
    private Label _penParagraph;
    private int _penPasses;
    private long? _penStartedAt;

    // 提示的淡入淡出计时（0~1 三角波，来回变透明）
    private float _hintTimer;

    public override void _Ready()
    {
        notebook = GetNode<DiaryNotebook>("Panel/Notebook");
        titleRow = GetNode<Control>("Panel/TitleRow");
        dateLabel = GetNode<Label>("Panel/TitleRow/dateLabel");
        contentBox = GetNode<VBoxContainer>("Panel/ContentBox");
        panel = GetNode<Panel>("Panel");
        backdrop = GetNode<ColorRect>("ColorRect");
        _pen = GetNode<Node2D>("Panel/Pen");
        _openSound = GetNode<AudioStreamPlayer>("OpenSound");
        _writingTemplate = GetNode<AudioStreamPlayer>("WritingSound");
        _writingVolume = _writingTemplate.VolumeLinear;
        var debugClose = GetNode<Button>("DebugClose");
        debugClose.Visible = OS.IsDebugBuild();
        debugClose.Pressed += CloseDiary;
        Hidden += () =>
        {
            _openSound.Stop();
            StopPenAnimation();
        };
        // 提示 Label 在 Panel 下（不在 ContentBox 里），自己控制坐标
        hintLabel = GetNode<Label>("Panel/HintLabel");

        contentBox.ChildEnteredTree += OnParagraphAdded;
        contentBox.SortChildren += PlayPendingParagraph;
        hintLabel.Visible = false;
    }

    public override void _Process(double delta)
    {
        // 每帧把 hint 跟随到 ContentBox 最后一段的下方（只在 hint 可见时定位）
        if (!IsVisibleInTree()) return;
        AdvanceEntrance();
        AdvanceOpening();
        AdvancePen();
        AdvanceBodyDelay();
        if (!IsInstanceValid(hintLabel)) return;

        if (closeHintPending && _pendingParagraph == null && _penParagraph == null)
        {
            closeHintPending = false;
            canClose = true;
            hintLabel.Text = CloseHint;
            hintLabel.Show();
        }

        if (hintLabel.Visible)
        {
            Label lastLabel = contentBox.GetChildCount() > 0 ? contentBox.GetChild<Label>(-1) : dateLabel;
            float lastInPanelY = lastLabel.GlobalPosition.Y - panel.GlobalPosition.Y + lastLabel.Size.Y;
            hintLabel.Position = new Vector2(hintLabel.Position.X, lastInPanelY + 24);

            _hintTimer += (float)delta / 0.8f;
            float t = _hintTimer % 2f;
            float alpha = t < 1f ? 1f - t : t - 1f;
            hintLabel.Modulate = new Color(1, 1, 1, 0.2f + alpha * 0.8f);
        }
        else
        {
            _hintTimer = 0;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (!canClose) return;

        bool pressed;
        switch (input)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } mouse:
                pressed = mouse.Pressed;
                break;
            case InputEventScreenTouch { Index: 0 } touch:
                if (touch.Canceled)
                {
                    closeTapStarted = false;
                    return;
                }
                pressed = touch.Pressed;
                break;
            default:
                return;
        }

        AcceptEvent();
        if (pressed)
            closeTapStarted = true;
        else if (closeTapStarted)
            CloseDiary();
    }

    /// <summary>
    /// 显示日记。date 为 1~22，正文按"点按续写"逐段显示：
    /// 先写日期与天气，再写正文第一段，之后点屏幕出下一段。
    /// </summary>
    public void Show(int date, string text)
    {
        StartEntry(date, text, false);
    }

    public void ShowCompleted(int date, string text)
    {
        StartEntry(date, text, true);
    }

    private void StartEntry(int date, string text, bool openForReview)
    {
        Visible = true;
        TextTyper.CancelClickTyping();
        StopPenAnimation();
        closeHintPending = false;
        canClose = false;
        closeTapStarted = false;
        _hintTimer = 0;
        var game = GameManager.Instance;
        entryKey = date == game.DayCount ? game.SummaryKey : null;
        dateLabel.Text = $"第{date}天 {game.DailyWeatherName}";
        dateLabel.Modulate = new Color(1f, 1f, 1f, 0f);
        titleRow.Hide();

        // 清掉上一轮残留的段落 Label（hintLabel 在 Panel 下，不是 ContentBox 子节点，不会被误删）
        foreach (var child in contentBox.GetChildren())
        {
            contentBox.RemoveChild(child);
            child.QueueFree();
        }

        if (hintLabel != null && IsInstanceValid(hintLabel))
        {
            hintLabel.Text = ContinueHint;
            hintLabel.Visible = false;
            hintLabel.Modulate = new Color(1, 1, 1, 1);
        }

        notebook.SetOpeningProgress(0f);
        review = openForReview;
        pendingBody = text;
        bodyDelayStartedAt = null;
        long startedAt = Stopwatch.GetTimestamp();
        entranceStartedAt = review ? startedAt : null;
        openingStartedAt = review ? null : startedAt;
        if (!review) _openSound.Play();

        Vector2 closedCenter = notebook.ClosedCenter;
        panel.PivotOffset = review
            ? closedCenter + (Size / 2f - panel.Position - closedCenter) / (1f - ReviewStartScale)
            : Vector2.Zero;
        ApplyEntrance(review ? 0f : 1f);
    }

    private void AdvanceEntrance()
    {
        if (entranceStartedAt is not long startedAt) return;

        double elapsed = Stopwatch.GetElapsedTime(startedAt).TotalSeconds;
        float progress = Mathf.Clamp((float)(elapsed / ReviewEntranceSeconds), 0f, 1f);
        ApplyEntrance(Mathf.SmoothStep(0f, 1f, progress));
        if (elapsed < ReviewEntranceSeconds) return;

        entranceStartedAt = null;
        openingStartedAt = startedAt + (long)(ReviewEntranceSeconds * Stopwatch.Frequency);
        _openSound.Play();
    }

    private void ApplyEntrance(float progress)
    {
        var tint = new Color(1f, 1f, 1f, progress);
        panel.Scale = Vector2.One * Mathf.Lerp(ReviewStartScale, 1f, progress);
        panel.Modulate = tint;
        backdrop.Modulate = tint;
    }

    private void AdvanceOpening()
    {
        if (openingStartedAt is not long startedAt) return;

        double elapsed = Stopwatch.GetElapsedTime(startedAt).TotalSeconds;
        notebook.SetOpeningProgress((float)(elapsed / OpeningSeconds));
        if (elapsed < OpeningSeconds) return;

        openingStartedAt = null;
        titleRow.Show();
        if (review)
        {
            dateLabel.Modulate = Colors.White;
            TextTyper.ShowCompletedDiary(contentBox, pendingBody);
            pendingBody = null;
            closeHintPending = true;
        }
        else
        {
            PlayPen(dateLabel);
            EmitSignal(SignalName.WritingStarted);
        }
    }

    private void AdvanceBodyDelay()
    {
        if (bodyDelayStartedAt is not long startedAt
            || Stopwatch.GetElapsedTime(startedAt).TotalSeconds < BodyStartDelaySeconds)
            return;

        bodyDelayStartedAt = null;
        string text = pendingBody;
        pendingBody = null;
        if (string.IsNullOrWhiteSpace(text))
            closeHintPending = true;
        else
            TextTyper.TypeParagraphsByClick(contentBox, text, hintLabel, () => closeHintPending = true);
    }

    private void OnParagraphAdded(Node child)
    {
        if (review || child is not Label paragraph) return;

        StopPenAnimation();
        _pendingParagraph = paragraph;
        contentBox.QueueSort();
    }

    private void PlayPendingParagraph()
    {
        var paragraph = _pendingParagraph;
        _pendingParagraph = null;
        if (!IsInstanceValid(paragraph) || !paragraph.IsInsideTree()) return;

        PlayPen(paragraph);
    }

    // Closing the diary frees the panel immediately. Let its final sounds finish independently.
    private AudioStreamPlayer CreatePlayback(AudioStreamPlayer source)
    {
        var player = new AudioStreamPlayer
        {
            Stream = source.Stream,
            Bus = source.Bus,
            VolumeDb = source.VolumeDb
        };
        GetTree().Root.AddChild(player);
        player.Finished += player.QueueFree;
        return player;
    }

    private void PlayPen(Label paragraph)
    {
        // Count wrapped lines once the container has assigned the paragraph its width.
        _penParagraph = paragraph;
        _penPasses = paragraph.GetLineCount() <= 2 ? 1 : 2;
        // The sprite is authored at the reference page height, with its origin at the nib.
        _pen.Scale = Vector2.One * (panel.Size.Y / PenReferencePageHeight);
        _writingSound = CreatePlayback(_writingTemplate);
        UpdatePen(0.0f, 0);
        _pen.Show();
        float maxStart = Mathf.Max(0f, (float)_writingSound.Stream.GetLength() - PenPassSeconds * _penPasses - WritingTailSeconds - 0.1f);
        _writingSound.Play(Random.Shared.NextSingle() * Mathf.Min(1.4f, maxStart));
    }

    private void AdvancePen()
    {
        if (_penParagraph == null) return;
        // Begin at the first animation frame, after wrapping and positioning the text.
        _penStartedAt ??= Stopwatch.GetTimestamp();
        float elapsed = (float)Stopwatch.GetElapsedTime(_penStartedAt.Value).TotalSeconds;
        bool writingDate = _penParagraph == dateLabel;
        if (elapsed >= PenPassSeconds * _penPasses)
        {
            StopPenAnimation(playTail: true);
            if (writingDate)
            {
                dateLabel.Modulate = Colors.White;
                bodyDelayStartedAt = Stopwatch.GetTimestamp();
            }
            return;
        }

        if (writingDate)
            dateLabel.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(elapsed / TextTyper.DiaryParagraphFadeSeconds, 0f, 1f));

        int section = (int)(elapsed / PenPassSeconds);
        UpdatePen(elapsed - section * PenPassSeconds, section);
    }

    private void UpdatePen(float elapsed, int section)
    {
        var paragraph = _penParagraph;
        float travel = elapsed / PenPassSeconds;
        float bob = Mathf.Sin(elapsed * Mathf.Tau * 3.0f);
        Vector2 origin = paragraph.GlobalPosition - panel.GlobalPosition;
        float writingWidth = paragraph.Size.X;
        float sectionHeight = paragraph.Size.Y / _penPasses;
        bool writingDate = paragraph == dateLabel;
        if (writingDate)
        {
            var font = dateLabel.GetThemeFont("font");
            writingWidth = font.GetStringSize(dateLabel.Text, fontSize: dateLabel.GetThemeFontSize("font_size")).X;
            sectionHeight = dateLabel.GetLineHeight();
            origin.Y += (dateLabel.Size.Y - sectionHeight) / 2f;
        }
        float bobAmplitude = Mathf.Min(8.0f, sectionHeight / 12.0f);
        _pen.Position = origin + new Vector2(
            writingWidth * Mathf.Lerp(writingDate ? 0.04f : 0.27f, writingDate ? 0.98f : 0.92f, travel),
            sectionHeight * (section + PenLowestTipRatio) - bobAmplitude * (1.0f - bob));
        _pen.Rotation = 0.025f * bob;

        float fadeIn = Mathf.SmoothStep(0.0f, PenFadeInSeconds, elapsed);
        float fadeOut = 1.0f - Mathf.SmoothStep(PenFadeOutStart, PenPassSeconds, elapsed);
        _pen.Modulate = new Color(1.0f, 1.0f, 1.0f, fadeIn * fadeOut);
        _writingSound.VolumeLinear = _writingVolume * Mathf.Lerp(0.001f, 1f, section == 0 ? fadeIn : 1f);
    }

    private void StopPenAnimation(bool playTail = false)
    {
        _pendingParagraph = null;
        _penParagraph = null;
        _penStartedAt = null;
        _pen.Hide();
        if (!IsInstanceValid(_writingSound)) return;
        var sound = _writingSound;
        _writingSound = null;
        if (!playTail)
        {
            sound.QueueFree();
            return;
        }

        var tail = sound.CreateTween();
        tail.TweenInterval(WritingTailSeconds - 0.1f);
        tail.TweenProperty(sound, "volume_linear", 0f, 0.1f);
        tail.TweenCallback(Callable.From(sound.QueueFree));
    }

    private void CloseDiary()
    {
        if (IsQueuedForDeletion()) return;
        canClose = false;
        entranceStartedAt = null;
        openingStartedAt = null;
        bodyDelayStartedAt = null;
        pendingBody = null;
        StopPenAnimation();
        TextTyper.CancelClickTyping();
        CreatePlayback(_openSound).Play();
        if (UIManager.Instance != null)
            UIManager.Instance.DeleteUI(this);
        else
            QueueFree();
        GameManager.Instance?.MarkCurrentDiaryClosed(entryKey);
    }
}
