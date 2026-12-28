using Godot;
using Weather = GameManager.Weather;

public partial class MapWeatherEffects : Control
{
    [Export] private Texture2D rainIcon;
    [Export] private Texture2D stormIcon;

    private Button _button;
    private ColorRect _sweep;
    private TextureRect _icon;
    private Label _chevron;
    private PanelContainer _details;
    private Label _title;
    private RichTextLabel _effects;
    private Tween _pulse;
    private Tween _sweepTween;
    private Weather _weather;

    internal Vector2 BadgeSize => _button.Size;
    internal float DetailsWidth => _details.Size.X;

    public override void _Ready()
    {
        _button = GetNode<Button>("Badge");
        _sweep = _button.GetNode<ColorRect>("Sweep");
        _icon = _button.GetNode<TextureRect>("Icon");
        _icon.PivotOffset = _icon.Size * 0.5f;
        _chevron = _button.GetNode<Label>("Chevron");
        _details = GetNode<PanelContainer>("Details");
        _title = _details.GetNode<Label>("Content/Title");
        _effects = _details.GetNode<RichTextLabel>("Content/Effects");
        _button.Toggled += SetDetailsOpen;
        VisibilityChanged += OnVisibilityChanged;
        SetProcessInput(false);
    }

    internal Texture2D GetWeatherIcon(Weather weather) => weather switch
    {
        Weather.Rain => rainIcon,
        Weather.Thunderstorm => stormIcon,
        _ => null
    };

    internal void ShowWeather(Weather weather)
    {
        if (_weather == weather) return;
        _weather = weather;
        _pulse?.Kill();
        _pulse = null;
        _icon.Scale = Vector2.One;
        Visible = weather != Weather.Sunny;
        if (!Visible)
        {
            SetDetailsOpen(false);
            return;
        }

        bool storm = weather == Weather.Thunderstorm;
        _icon.Texture = GetWeatherIcon(weather);
        _title.Text = storm ? "雷雨天" : "雨天";
        int statBonus = WeatherEffects.ZombieStatBonusPercent(weather);
        float carefulReduction = (1f - WeatherEffects.SearchNoiseMultiplier(weather, CardKind.Careful)) * 100f;
        string weatherSound = storm ? "雷声" : "下雨声";
        string quickEffect = WeatherEffects.SearchNoiseMultiplier(weather, CardKind.Quick) == 0f
            ? "，\n快速探索不发出噪音。" : "。";
        _effects.Text = $"光线昏暗，丧尸生命值、攻击力 [color=#FFD28F]+{statBonus}%[/color]\n\n" +
            $"{weatherSound}干扰了丧尸，\n仔细探索噪音减少 [color=#9FDEFF]{carefulReduction:0.#}%[/color]{quickEffect}";

        if (!_details.Visible)
        {
            _pulse = CreateTween().SetTrans(Tween.TransitionType.Sine);
            _pulse.TweenInterval(0.22);
            _pulse.TweenProperty(_icon, "scale", Vector2.One * 1.22f, 0.20);
            _pulse.TweenProperty(_icon, "scale", Vector2.One, 0.25);
            _pulse.TweenProperty(_icon, "scale", Vector2.One * 1.13f, 0.17);
            _pulse.TweenProperty(_icon, "scale", Vector2.One, 0.22);
        }
    }

    private void SetDetailsOpen(bool open)
    {
        _button.SetPressedNoSignal(open);
        _chevron.Text = open ? "▴" : "▾";
        _details.Visible = open;
        SetProcessInput(open);
        RefreshSweep();
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree() && _details.Visible)
            SetDetailsOpen(false);
        else
            RefreshSweep();
    }

    private void RefreshSweep()
    {
        bool active = IsVisibleInTree() && !_details.Visible;
        if (_sweep.Visible == active) return;

        _sweep.Visible = active;
        _sweepTween?.Kill();
        _sweepTween = null;
        if (!active) return;

        var material = (ShaderMaterial)_sweep.Material;
        material.SetShaderParameter("progress", 0f);
        _sweepTween = CreateTween().SetLoops();
        _sweepTween.TweenProperty(material, "shader_parameter/progress", 1f, 0.85).From(0f);
        _sweepTween.TweenInterval(1.65);
    }

    public override void _Input(InputEvent input)
    {
        if (input.IsActionPressed("ui_cancel"))
        {
            SetDetailsOpen(false);
            GetViewport().SetInputAsHandled();
            return;
        }

        Vector2? point = input switch
        {
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse => mouse.Position,
            InputEventScreenTouch { Pressed: true } touch => touch.Position,
            _ => null
        };
        if (point is { } position && !HitTest(_button, position) && !HitTest(_details, position))
            SetDetailsOpen(false);
    }

    private static bool HitTest(Control control, Vector2 point) =>
        new Rect2(Vector2.Zero, control.Size).HasPoint(control.GetGlobalTransformWithCanvas().AffineInverse() * point);
}
