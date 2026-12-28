using Godot;

internal partial class RadioReminder : Node2D
{
    private const double RepeatSeconds = 5.0;
    private const float BurstSeconds = 0.5f;
    private const float SignalStaggerSeconds = 0.085f;
    private const string TextureDirectory = "res://Assets/Images/Base/";
    private const string ReminderSound = "res://Assets/sound/radio_daily.mp3";

    // 相对机身底部支点的位置，与基地里的收音机贴图对齐。
    private static readonly Vector2 ReceiverPivot = new(-5f, -4f);
    private static readonly Vector2 SignalOrigin = new(2f, -61f);
    private static readonly Color[] SignalColors = [new("#fff0ba"), new("#ffd384"), new("#f5ac61")];
    private static readonly Color Outline = new("#30211c");
    private static readonly Color InnerShakeColor = new("#ffde9b");
    private static readonly Color OuterShakeColor = new("#eaa668");
    private static readonly float ArcStart = Mathf.DegToRad(-140f);
    private static readonly float ArcEnd = Mathf.DegToRad(-40f);

    private Sprite2D _original;
    private Marker2D _entryAnchor;
    private Vector2 _entryPosition;
    private Node2D _pose;
    private Sprite2D _desk;
    private Sprite2D _receiver;
    private Node2D _marks;
    private AudioStreamPlayer _sound;
    private Timer _repeat;
    private (Texture2D Desk, Texture2D Receiver) _dryTextures;
    private (Texture2D Desk, Texture2D Receiver) _rainTextures;
    private int _reminderDay;
    private float _pulse;

    public override void _Ready()
    {
        var radio = GetParent();
        _original = radio.GetNode<Sprite2D>("Table");
        _entryAnchor = radio.GetNode<Marker2D>("EntryAnchor");
        _entryPosition = _entryAnchor.Position;
        _dryTextures = LoadTextures(TextureDirectory);
        _rainTextures = LoadTextures(TextureDirectory + "Rain/");

        _pose = new Node2D { Name = "ShakingRadio", Visible = false };
        _desk = new Sprite2D { Name = "Desk" };
        _receiver = new Sprite2D { Name = "Receiver", Offset = -ReceiverPivot };
        AddChild(_pose);
        _pose.AddChild(_desk);
        _pose.AddChild(_receiver);

        _marks = new Node2D { Name = "SignalAndVibration", ZIndex = 4, Visible = false };
        _marks.Draw += DrawMarks;
        AddChild(_marks);

        _sound = new AudioStreamPlayer
        {
            Name = "DailyRadioSound",
            Bus = "Effects",
            Stream = GD.Load<AudioStreamMP3>(ReminderSound),
        };
        AddChild(_sound);
        _repeat = new Timer { Name = "RepeatDelay", OneShot = true, WaitTime = RepeatSeconds, IgnoreTimeScale = true };
        AddChild(_repeat);
        _sound.Finished += OnSoundFinished;
        _repeat.Timeout += PlayBurst;
    }

    public override void _ExitTree()
    {
        _sound.Finished -= OnSoundFinished;
        _repeat.Timeout -= PlayBurst;
        _sound.Stop();
        _sound.Stream = null;
    }

    private static (Texture2D, Texture2D) LoadTextures(string directory) =>
        (GD.Load<Texture2D>(directory + "radio_reminder_desk.png"),
         GD.Load<Texture2D>(directory + "radio_reminder_receiver.png"));

    public override void _Process(double delta)
    {
        var game = GameManager.Instance;
        var ui = UIManager.Instance;
        if (!CanRemind(game, ui))
        {
            ResetReminder();
            return;
        }

        if (_reminderDay != game.DayCount)
        {
            if (TaskManager.Instance?.ActiveRadioDialogue != null && ui.IsSceneClickBlocked()) return;
            ResetReminder();
            _reminderDay = game.DayCount;
            PlayBurst();
        }

        bool unobscured = !ui.IsSceneClickBlocked();
        // 提高收音机按钮，给天线上方留出三道弧线的空间。
        _entryAnchor.Position = unobscured ? _entryPosition + new Vector2(0f, -56f) : _entryPosition;
        _pulse += (float)delta;
        bool bursting = unobscured && _pulse < BurstSeconds;
        SetBurstVisible(bursting);
        if (!bursting) return;

        var textures = game.IsRaining ? _rainTextures : _dryTextures;
        if (_desk.Texture != textures.Desk)
        {
            _desk.Texture = textures.Desk;
            _receiver.Texture = textures.Receiver;
        }
        float amplitude = Mathf.SmoothStep(0f, 1f, Mathf.Clamp((BurstSeconds - _pulse) / 0.12f, 0f, 1f));
        float shake = Mathf.Sin(Mathf.Tau * 9f * _pulse) * amplitude;
        _receiver.Position = ReceiverPivot + new Vector2(shake * 2f, 0f);
        _receiver.RotationDegrees = shake * 3f;
        _marks.QueueRedraw();
    }

    private bool CanRemind(GameManager game, UIManager ui) =>
        game != null && game.HasClosedCurrentDiary && game.RadioLastOpenedDay != game.DayCount
        && TaskManager.Instance?.AllowsRadioReminder != false
        && game.CurrentTimePeriod < GameManager.MaxTimePeriod && game.ExplorationBattle == null
        && IsVisibleInTree() && ui?.MainHud?.IsVisibleInTree() == true;

    private void PlayBurst()
    {
        var game = GameManager.Instance;
        if (!CanRemind(game, UIManager.Instance) || _reminderDay != game.DayCount) return;
        _pulse = 0f;
        if (_sound.Stream != null) _sound.Play();
        else _repeat.Start();
    }

    private void OnSoundFinished() => _repeat.Start();

    internal void ResetReminder()
    {
        if (_reminderDay == 0) return;
        _reminderDay = 0;
        _sound.Stop();
        _repeat.Stop();
        _entryAnchor.Position = _entryPosition;
        SetBurstVisible(false);
    }

    private void SetBurstVisible(bool visible)
    {
        if (_pose.Visible == visible) return;
        _original.Visible = !visible;
        _pose.Visible = visible;
        _marks.Visible = visible;
    }

    private void DrawMarks()
    {
        Vector2 origin = _receiver.Transform * SignalOrigin;
        float tail = Mathf.Clamp((BurstSeconds - _pulse) / 0.14f, 0f, 1f);
        _marks.DrawCircle(origin, 4f, WithAlpha(Outline, tail), antialiased: true);
        _marks.DrawCircle(origin, 2.75f, WithAlpha(SignalColors[0], tail), antialiased: true);

        for (int i = 0; i < SignalColors.Length; i++)
        {
            float age = _pulse - i * SignalStaggerSeconds;
            if (age < 0f) break;
            float alpha = tail * Mathf.Clamp(age / 0.045f, 0f, 1f);
            float radius = 15f + 13.5f * i + Mathf.Min(age * 8f, 3f);
            float width = 3.4f - 0.23f * i;
            DrawSignalArc(origin, radius, width + 2.3f, WithAlpha(Outline, alpha));
            DrawSignalArc(origin, radius, width, WithAlpha(SignalColors[i], alpha));
        }

        DrawVibration(-1, tail);
        DrawVibration(1, tail);
    }

    private void DrawSignalArc(Vector2 center, float radius, float width, Color color)
    {
        _marks.DrawArc(center, radius, ArcStart, ArcEnd, 24, color, width, antialiased: true);
        _marks.DrawCircle(center + Vector2.FromAngle(ArcStart) * radius, width * 0.5f, color, antialiased: true);
        _marks.DrawCircle(center + Vector2.FromAngle(ArcEnd) * radius, width * 0.5f, color, antialiased: true);
    }

    private void DrawVibration(int direction, float alpha)
    {
        var center = _receiver.Transform * new Vector2(2f, -12f);
        float sway = _receiver.Position.X - ReceiverPivot.X;
        for (int i = 0; i < 2; i++)
        {
            float beat = 0.63f + 0.37f * (i == 0 ? direction * sway / 2f : -direction * sway / 2f);
            float x = (44.5f + i * 7f) * direction;
            float y = -2f - i * 1.5f;
            float height = 9f - i * 1.5f;
            Vector2[] line =
            [
                center + new Vector2(x, y - height),
                center + new Vector2(x + 3.8f * direction, y - 3f),
                center + new Vector2(x + 5f * direction, y + 3f),
                center + new Vector2(x + 2f * direction, y + height)
            ];
            _marks.DrawPolyline(line, WithAlpha(Outline, alpha * beat), 4.5f, antialiased: true);
            _marks.DrawPolyline(line, WithAlpha(i == 0 ? InnerShakeColor : OuterShakeColor, alpha * beat),
                2.4f, antialiased: true);
        }
    }

    private static Color WithAlpha(Color color, float alpha) => new(color.R, color.G, color.B, alpha);
}
