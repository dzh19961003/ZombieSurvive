using Godot;

public partial class StatusGainNotice : CanvasLayer
{
    private const double FadeIn = 0.12;
    private const double Hold = 0.76;
    private const double FadeOut = 0.12;
    private static readonly Color PositiveAccent = new("#9cdb9b");
    private static readonly Color NegativeAccent = new("#f49f9a");

    private Control _overlay;
    private Control _card;
    private Polygon2D _edge;
    private Polygon2D _iconPanel;
    private Polygon2D _iconFace;
    private ColorRect _horizontal;
    private ColorRect _vertical;
    private Label _heading;
    private Label _statusName;
    private Label _remaining;
    private Label _days;
    private Label _dayUnit;
    private StyleBoxFlat _durationStyle;

    public override void _Ready()
    {
        _overlay = GetNode<Control>("Overlay");
        _card = _overlay.GetNode<Control>("Card");
        _edge = _card.GetNode<Polygon2D>("Edge");
        _iconPanel = _card.GetNode<Polygon2D>("IconPanel");
        _iconFace = _card.GetNode<Polygon2D>("IconFace");
        _horizontal = _card.GetNode<ColorRect>("SymbolHorizontal");
        _vertical = _card.GetNode<ColorRect>("SymbolVertical");
        _heading = _card.GetNode<Label>("Heading");
        _statusName = _card.GetNode<Label>("StatusName");
        var duration = _card.GetNode<Panel>("Duration");
        _durationStyle = (StyleBoxFlat)duration.GetThemeStylebox("panel");
        _remaining = duration.GetNode<Label>("Remaining");
        _days = duration.GetNode<Label>("Days");
        _dayUnit = duration.GetNode<Label>("DayUnit");
    }

    internal Tween Play(string statusName, bool positive, int days)
    {
        var accent = positive ? PositiveAccent : NegativeAccent;
        _edge.Color = accent.Darkened(0.33f);
        _iconPanel.Color = accent.Darkened(0.45f);
        _iconFace.Color = accent.Darkened(0.82f);
        _horizontal.Color = accent;
        _vertical.Color = accent;
        _vertical.Visible = positive;
        _durationStyle.BgColor = accent.Darkened(0.81f);
        _durationStyle.BorderColor = accent.Darkened(0.51f);

        _heading.AddThemeColorOverride("font_color", accent);
        _remaining.AddThemeColorOverride("font_color", accent);
        _days.AddThemeColorOverride("font_color", accent.Lightened(0.48f));
        _dayUnit.AddThemeColorOverride("font_color", accent.Lightened(0.25f));
        SetFittedText(_statusName, statusName, 47);
        SetFittedText(_days, days.ToString(), 53);
        _card.AccessibilityName = $"获得{(positive ? "正面" : "负面")}状态，{statusName}，剩余 {days} 天";

        _overlay.Modulate = new Color(1f, 1f, 1f, 0f);
        _overlay.Show();
        var animation = CreateTween().SetIgnoreTimeScale(true);
        animation.TweenProperty(_overlay, "modulate:a", 1f, FadeIn);
        animation.TweenInterval(Hold);
        animation.TweenProperty(_overlay, "modulate:a", 0f, FadeOut);
        animation.TweenCallback(Callable.From(_overlay.Hide));
        return animation;
    }

    private static void SetFittedText(Label label, string text, int fontSize)
    {
        var font = label.GetThemeFont("font");
        while (fontSize > 24 && font.GetStringSize(text, fontSize: fontSize).X > label.Size.X)
            fontSize--;
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.Text = text;
    }
}
