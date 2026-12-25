using Godot;
using MyProject;
using System;
using Attribute = PlayerManager.TrainStatType;

public partial class AttributeExpNotice : CanvasLayer
{
    private const double FadeIn = 0.16;
    private const double PostBadgeBeat = 0.08;
    private const double MinBarDuration = 0.32;
    private const double MaxBarDuration = 0.56;
    private const double WrapPulseDuration = 0.10;
    private const double Hold = 0.88;
    private const double FadeOut = 0.18;

    private readonly record struct Appearance(string Title, int EffectId, Color Accent, Color Highlight);

    private Control _overlay;
    private Control _card;
    private Control _badge;
    private Label _gain;
    private Label _expCurrent;
    private Label _expTotal;
    private Label _attribute;
    private Label _heading;
    private TextureRect _icon;
    private ProgressBar _expBar;
    private StyleBoxFlat _badgeStyle;
    private StyleBoxFlat _barBgStyle;
    private StyleBoxFlat _barFillStyle;

    public override void _Ready()
    {
        _overlay = GetNode<Control>("Overlay");
        _overlay.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        _card = _overlay.GetNode<Control>("Card");
        _badge = _card.GetNode<Control>("Badge");
        _gain = _badge.GetNode<Label>("Gain");
        _expCurrent = _card.GetNode<Label>("ExpRow/ExpCurrent");
        _expTotal = _card.GetNode<Label>("ExpRow/ExpTotal");
        _attribute = _card.GetNode<Label>("Attribute");
        _heading = _card.GetNode<Label>("Heading");
        _icon = _card.GetNode<TextureRect>("Icon");
        _expBar = _card.GetNode<ProgressBar>("ExpBar");
        _badgeStyle = (StyleBoxFlat)((Panel)_badge).GetThemeStylebox("panel");
        _barBgStyle = (StyleBoxFlat)_expBar.GetThemeStylebox("background");
        _barFillStyle = (StyleBoxFlat)_expBar.GetThemeStylebox("fill");
    }

    internal Tween Play(Attribute attribute, int before, int after, int gained, int levelUps)
    {
        int maxExp = PlayerManager.ExpMax;
        SetAppearance(attribute, gained, maxExp);
        _overlay.Modulate = new Color(1f, 1f, 1f, 0f);
        _expBar.Modulate = Colors.White;
        _expBar.MaxValue = maxExp;
        SetExpDisplay(Mathf.Clamp(before, 0, maxExp));
        GainNoticeBadge.Prepare(_badge);
        _overlay.Show();

        var animation = CreateTween().SetIgnoreTimeScale(true);
        animation.TweenProperty(_overlay, "modulate:a", 1.0f, FadeIn)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);

        // 先让 +X 数字框落位，再增长下方经验进度条与数值。
        GainNoticeBadge.AppendLanding(animation, _badge);
        animation.TweenInterval(PostBadgeBeat);

        if (levelUps <= 0)
        {
            float target = Mathf.Clamp(after, 0, maxExp);
            double duration = ComputeBarDuration(Mathf.Abs(target - before), maxExp);
            animation.TweenMethod(Callable.From<float>(SetExpDisplay), (float)Mathf.Clamp(before, 0, maxExp), target, duration)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }
        else
        {
            float start = Mathf.Clamp(before, 0, maxExp);
            double firstDuration = ComputeBarDuration(maxExp - start, maxExp, 0.24, 0.36);
            animation.TweenMethod(Callable.From<float>(SetExpDisplay), start, (float)maxExp, firstDuration)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            AppendFullFlash(animation);

            for (int loop = 1; loop < levelUps; loop++)
            {
                animation.TweenCallback(Callable.From(() => SetExpDisplay(0f)));
                animation.TweenMethod(Callable.From<float>(SetExpDisplay), 0f, (float)maxExp, 0.22)
                    .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
                AppendFullFlash(animation);
            }

            if (after > 0)
            {
                float finalVal = Mathf.Clamp(after, 0, maxExp);
                double tailDuration = ComputeBarDuration(finalVal, maxExp, 0.22, 0.36);
                animation.TweenCallback(Callable.From(() => SetExpDisplay(0f)));
                animation.TweenMethod(Callable.From<float>(SetExpDisplay), 0f, finalVal, tailDuration)
                    .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            }
        }

        animation.TweenInterval(Hold);
        animation.TweenProperty(_overlay, "modulate:a", 0.0f, FadeOut);
        animation.TweenCallback(Callable.From(_overlay.Hide));
        return animation;
    }

    private void AppendFullFlash(Tween animation)
    {
        animation.TweenProperty(_expBar, "modulate", new Color(1.45f, 1.45f, 1.45f, 1f), WrapPulseDuration * 0.5)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(_expBar, "modulate", Colors.White, WrapPulseDuration * 0.5)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    }

    private static double ComputeBarDuration(float delta, int maxExp, double minDur = MinBarDuration, double maxDur = MaxBarDuration)
    {
        float ratio = maxExp > 0 ? Mathf.Clamp(delta / maxExp, 0f, 1f) : 0f;
        return Mathf.Lerp((float)minDur, (float)maxDur, ratio);
    }

    private void SetExpDisplay(float value)
    {
        _expBar.Value = value;
        _expCurrent.Text = Mathf.RoundToInt(value).ToString();
    }

    private void SetAppearance(Attribute attribute, int gained, int maxExp)
    {
        var art = attribute switch
        {
            Attribute.Strength => new Appearance("强健", 10006, new Color("#efa94a"), new Color("#ffda95")),
            Attribute.Agility => new Appearance("速度", 10007, new Color("#48b3d8"), new Color("#9ce6fd")),
            _ => new Appearance("智力", 10008, new Color("#b995ee"), new Color("#e0c9ff")),
        };

        _attribute.Text = art.Title;
        _expTotal.Text = $"/ {maxExp}";
        _icon.Texture = ResolveEffectIcon(art.EffectId);
        _heading.AddThemeColorOverride("font_color", art.Highlight);
        _gain.AddThemeColorOverride("font_color", art.Highlight);
        _card.GetNode<Polygon2D>("Edge").Color = art.Accent.Darkened(0.54f);
        _card.GetNode<Polygon2D>("IconPanel").Color = art.Accent.Darkened(0.84f);
        _card.GetNode<Polygon2D>("IconEdge").Color = art.Accent.Darkened(0.37f);
        _card.GetNode<Polygon2D>("IconMark").Color = art.Highlight;
        _card.GetNode<TextureRect>("IconGlow").Modulate = art.Accent;
        _card.GetNode<Polygon2D>("Bars").Color = art.Highlight;
        _badgeStyle.BgColor = art.Accent.Darkened(0.73f);
        _badgeStyle.BorderColor = art.Accent.Darkened(0.32f);
        _barBgStyle.BorderColor = art.Accent.Darkened(0.52f);
        _barFillStyle.BgColor = art.Accent.Lightened(0.05f);

        FitNumber(_gain, $"+{gained}", 36);
    }

    private static Texture2D ResolveEffectIcon(int effectId)
    {
        if (UIManager.Instance != null)
            return UIManager.Instance.GetItemIcon(effectId);

        var effects = ConfigManager.Instance?.effectTypeDic
            ?? MyProject.Tools.JsonLoader.LoadToDic<EffectType>("effect_type");
        return UIManager.GetEffectIcon(effectId, effects);
    }

    private static void FitNumber(Label label, string value, int size)
    {
        var font = label.GetThemeFont("font");
        float maxWidth = Math.Max(40f, label.Size.X - 6f);
        while (size > 14 && font.GetStringSize(value, fontSize: size).X > maxWidth)
            size--;
        label.AddThemeFontSizeOverride("font_size", size);
        label.Text = value;
    }
}
