using Godot;
using Attribute = PlayerManager.TrainStatType;

public partial class AttributeUpgradeNotice : CanvasLayer
{
    private const double FadeIn = 0.20;
    private const double SweepDuration = 0.48;
    private const double Hold = 0.95;
    private const double FadeOut = 0.22;
    private readonly record struct Appearance(string Title, int EffectId, Color Accent, Color Highlight);

    private Control _overlay;
    private Control _card;
    private Control _badge;
    private Label _gain;
    private Label _before;
    private Label _after;
    private Label _attribute;
    private Label _heading;
    private TextureRect _icon;
    private ShaderMaterial _sweep;
    private StyleBoxFlat _badgeStyle;

    public override void _Ready()
    {
        _overlay = GetNode<Control>("Overlay");
        _overlay.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        _card = _overlay.GetNode<Control>("Card");
        _badge = _card.GetNode<Control>("Badge");
        _gain = _badge.GetNode<Label>("Gain");
        _before = _card.GetNode<Label>("Before");
        _after = _card.GetNode<Label>("After");
        _attribute = _card.GetNode<Label>("Attribute");
        _heading = _card.GetNode<Label>("Heading");
        _icon = _card.GetNode<TextureRect>("Icon");
        _sweep = (ShaderMaterial)_card.GetNode<ColorRect>("Sweep").Material;
        _badgeStyle = (StyleBoxFlat)((Panel)_badge).GetThemeStylebox("panel");
    }

    internal Tween Play(Attribute attribute, int before, int after)
    {
        SetAppearance(attribute, before, after);
        _overlay.Modulate = new Color(1, 1, 1, 0);
        GainNoticeBadge.Prepare(_badge);
        SetSweepProgress(0);
        _overlay.Show();

        var animation = CreateTween().SetIgnoreTimeScale(true);
        animation.TweenProperty(_overlay, "modulate:a", 1.0f, FadeIn)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.TweenMethod(Callable.From<float>(SetSweepProgress), 0.0f, 1.0f, SweepDuration);
        GainNoticeBadge.AppendLanding(animation.Parallel(), _badge);
        animation.TweenInterval(Hold);
        animation.TweenProperty(_overlay, "modulate:a", 0.0f, FadeOut);
        animation.TweenCallback(Callable.From(_overlay.Hide));
        return animation;
    }

    private void SetAppearance(Attribute attribute, int before, int after)
    {
        var art = attribute switch
        {
            Attribute.Strength => new Appearance("强健", 10003, new Color("#efa94a"), new Color("#ffda95")),
            Attribute.Agility => new Appearance("速度", 10004, new Color("#48b3d8"), new Color("#9ce6fd")),
            _ => new Appearance("智力", 10005, new Color("#b995ee"), new Color("#e0c9ff")),
        };

        _attribute.Text = art.Title;
        _icon.Texture = UIManager.Instance?.GetItemIcon(art.EffectId);
        _heading.AddThemeColorOverride("font_color", art.Highlight);
        _gain.AddThemeColorOverride("font_color", art.Highlight);
        _card.GetNode<Polygon2D>("Edge").Color = art.Accent.Darkened(0.54f);
        _card.GetNode<Polygon2D>("IconPanel").Color = art.Accent.Darkened(0.84f);
        _card.GetNode<Polygon2D>("IconEdge").Color = art.Accent.Darkened(0.37f);
        _card.GetNode<Polygon2D>("IconMark").Color = art.Highlight;
        _card.GetNode<TextureRect>("IconGlow").Modulate = art.Accent;
        _card.GetNode<Polygon2D>("Arrow").Color = art.Accent;
        _card.GetNode<Polygon2D>("Bars").Color = art.Highlight;
        _badgeStyle.BgColor = art.Accent.Darkened(0.73f);
        _badgeStyle.BorderColor = art.Accent.Darkened(0.32f);
        _sweep.SetShaderParameter("highlight", art.Highlight);

        FitNumber(_before, before.ToString(), 43);
        FitNumber(_after, after.ToString(), 64);
        FitNumber(_gain, $"+{(long)after - before}", 41);
    }

    private static void FitNumber(Label label, string value, int size)
    {
        var font = label.GetThemeFont("font");
        while (size > 12 && font.GetStringSize(value, fontSize: size).X > label.Size.X - 4)
            size--;
        label.AddThemeFontSizeOverride("font_size", size);
        label.Text = value;
    }

    private void SetSweepProgress(float progress) => _sweep.SetShaderParameter("progress", progress);
}
