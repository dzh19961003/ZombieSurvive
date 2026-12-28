using Godot;

namespace MyProject;

public partial class BaseZombiePreview : Node2D
{
    internal const string Group = "base_zombie_preview";
    private const string AvatarPath = "res://Assets/Images/UI/Explore/Strategy/Cards/zombie.png";
    private const string SpritePath = "res://Assets/Images/Base/street_zombie.png";
    private static readonly Color Amber = new("#efb35d");
    private static readonly Vector2[] FarPositions = { new(384, 2575), new(553, 2607), new(741, 2560) };
    private static readonly Vector2[] NearPositions = { new(453, 2460), new(574, 2426), new(724, 2455) };
    private static readonly Vector2[] Travel = { new(37, 8), new(-39, -7), new(32, -6) };
    private readonly Node2D[] _wanderers = new Node2D[3];
    private readonly Sprite2D[] _bodies = new Sprite2D[3];
    private Texture2D _portrait;
    private Button _avatar;
    private Control _overlay;
    private CameraDragger _camera;
    private readonly PopupEffect _popupEffect = new();
    private static readonly Vector2 DoorCenter = new(590, 2314);
    private double _elapsed;
    internal bool IsNear { get; private set; }

    public override void _Ready()
    {
        AddToGroup(Group);
        Hide();
        SetProcess(false);
        SetProcessInput(false);
        Callable.From(BindSchedule).CallDeferred();
    }

    private void BindSchedule()
    {
        if (GameManager.Instance is not { } game) return;
        game.TimeChanged += RefreshSchedule;
        RefreshSchedule(game.CurrentTimePeriod, game.DayCount);
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance is { } game) game.TimeChanged -= RefreshSchedule;
        CloseWarning();
    }

    private void RefreshSchedule(int period, int day)
    {
        if (period != 0) return;
        int remaining = int.MaxValue;
        foreach (int breach in Consts.ZombieBreachDays.Keys)
            if (breach >= day) remaining = Mathf.Min(remaining, breach - day);
        IsNear = remaining == 1;
        bool gathering = remaining > 0 && remaining <= Consts.ZombieGatheringDays;
        if (Visible != gathering) ToggleZombies();
        else if (gathering) UpdateWanderers();
    }

    internal void ToggleZombies()
    {
        if (_avatar == null) BuildPreview();
        Visible = !Visible;
        SetProcess(Visible);
        if (!Visible)
        {
            _camera.CancelStreetPan();
            CloseWarning();
        }
        else
        {
            UpdateAvatar();
            UpdateWanderers();
        }
    }

    internal void SetNear(bool near)
    {
        IsNear = near;
        if (Visible) UpdateWanderers();
    }

    private void BuildPreview()
    {
        var texture = new AtlasTexture
        {
            Atlas = GD.Load<Texture2D>(SpritePath),
            Region = new Rect2(236, 224, 820, 810),
            FilterClip = true
        };
        _portrait = GD.Load<Texture2D>(AvatarPath);
        for (int i = 0; i < _wanderers.Length; i++)
        {
            var wanderer = new Node2D { Name = $"Wanderer{i + 1}" };
            var shadow = new Polygon2D { Position = new Vector2(0, 9) };
            var oval = new Vector2[24];
            for (int j = 0; j < oval.Length; j++)
                oval[j] = Vector2.FromAngle(Mathf.Tau * j / oval.Length) * new Vector2(21, 9);
            shadow.Polygon = oval;
            shadow.Color = new Color(0.09f, 0.08f, 0.07f, 0.32f);
            var body = new Sprite2D
            {
                Texture = texture,
                Scale = Vector2.One * ((48f + i * 2f) / texture.GetWidth()),
                Modulate = i == 1 ? new Color("#aeb9c1") : i == 2 ? new Color("#c5ad9c") : Colors.White
            };
            AddChild(wanderer);
            wanderer.AddChild(shadow);
            wanderer.AddChild(body);
            _wanderers[i] = wanderer;
            _bodies[i] = body;
        }

        _avatar = new Button
        {
            Name = "ZombieAvatar",
            Size = new Vector2(136, 136),
            PivotOffset = new Vector2(68, 68),
            FocusMode = Control.FocusModeEnum.None,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand
        };
        _camera = GetNode<CameraDragger>("../Camera2D");
        _avatar.AddThemeStyleboxOverride("normal", AvatarStyle("#102736", Amber));
        _avatar.AddThemeStyleboxOverride("hover", AvatarStyle("#213d4e", new Color("#ffe7a4")));
        _avatar.AddThemeStyleboxOverride("pressed", AvatarStyle("#37281d", Amber));
        AddChild(_avatar);
        var ring = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
        var rim = Box(Colors.Transparent, new Color("#ad763a"), 59);
        rim.SetBorderWidthAll(2);
        rim.CornerDetail = 20;
        ring.AddThemeStyleboxOverride("panel", rim);
        _avatar.AddChild(ring);
        ring.Position = new Vector2(9, 9);
        ring.Size = new Vector2(118, 118);
        var portrait = new TextureRect
        {
            Texture = _portrait,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Position = new Vector2(19, 16),
            Size = new Vector2(98, 98),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _avatar.AddChild(portrait);
        _avatar.AddChild(new Polygon2D
        {
            Color = Amber,
            Polygon = new Vector2[] { new(52, 132), new(84, 132), new(68, 149) }
        });
        _avatar.Pressed += OnAvatarPressed;
    }

    private static StyleBoxFlat AvatarStyle(string fill, Color border)
    {
        var style = Box(new Color(fill), border, 68);
        style.CornerDetail = 24;
        style.SetBorderWidthAll(5);
        style.ShadowColor = new Color("#010a12ca");
        style.ShadowSize = 10;
        style.ShadowOffset = new Vector2(0, 4);
        return style;
    }

    private void UpdateAvatar()
    {
        var canvas = GetGlobalTransformWithCanvas();
        var door = canvas * DoorCenter;
        // 为底部属性栏和睡觉按钮留出空间。
        var screen = GetViewportRect().Size;
        float markerY = screen.Y - 395f;
        var center = new Vector2(door.X, Mathf.Min(door.Y, markerY));
        _avatar.Position = canvas.AffineInverse() * center - _avatar.PivotOffset;
        _avatar.Scale = Vector2.One * (1f + 0.065f * Mathf.Sin((float)_elapsed * Mathf.Pi));
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        UpdateAvatar();
        UpdateWanderers();
    }
    private void UpdateWanderers()
    {
        var positions = IsNear ? NearPositions : FarPositions;
        for (int i = 0; i < _wanderers.Length; i++)
        {
            double walk = 1.85 + i * 0.19;
            double idle = 2.25 + i * 0.36;
            double phase = (_elapsed + i * 1.29) % (2 * (walk + idle));
            bool returning = phase >= walk + idle;
            double legTime = returning ? phase - walk - idle : phase;
            float progress = (float)Mathf.Clamp(legTime / walk, 0, 1);
            _wanderers[i].Position = positions[i] + Travel[i] * (returning ? 1f - progress : progress);
            var body = _bodies[i];
            body.FlipH = (Travel[i].X < 0) != returning;
            float stride = Mathf.Sin(progress * Mathf.Tau * 3f);
            body.Position = new Vector2(0f, -1.8f * Mathf.Abs(stride));
            body.Rotation = 0.07f * stride;
        }
    }

    private void OnAvatarPressed()
    {
        if (UIManager.Instance is not { } ui || ui.IsSceneClickBlocked() || IsInstanceValid(_overlay)) return;
        _camera.PanToStreet(Callable.From(OpenWarning));
    }

    private void OpenWarning()
    {
        if (!IsVisibleInTree() || UIManager.Instance is not { } ui || ui.IsSceneClickBlocked() || IsInstanceValid(_overlay)) return;
        _overlay = GD.Load<PackedScene>("res://UI/ZombieGatheringWarning.tscn").Instantiate<Control>();
        var frame = _overlay.GetNode<Control>("Frame");
        frame.GetNode<Label>("Countdown").Text = IsNear ? "大概还有1天" : "大概还有2天";
        frame.GetNode<ProgressBar>("Gathering").Value = IsNear ? 2 : 1;
        var close = frame.GetNode<Button>("CloseBtn");
        var confirm = frame.GetNode<Button>("Confirm");
        close.Pressed += CloseWarning;
        confirm.Pressed += CloseWarning;
        ui.AddChild(_overlay);
        _popupEffect.Play(frame);
    }
    private static StyleBoxFlat Box(Color fill, Color border, int radius)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        box.SetBorderWidthAll(3);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    private void CloseWarning()
    {
        if (!IsInstanceValid(_overlay)) return;
        _overlay.Hide();
        _overlay.QueueFree();
        _overlay = null;
    }
}

