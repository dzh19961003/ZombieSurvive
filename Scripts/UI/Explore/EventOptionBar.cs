using Godot;
using System;

public partial class EventOptionBar : Control
{
    [Export] private Control content;
    [Export] private Label textLabel;
    [Export] private Control requirement;
    [Export] private TextureRect needIcon;
    [Export] private Label needNum;
    [Export] private TextureRect arrow;
    [Export] private Button button;

    private const double ExpandSeconds = 0.11;
    private const double SettleSeconds = 0.08;
    private bool revealing;

    public override void _Ready()
    {
        content.Resized += CenterPivot;
        CenterPivot();
    }

    private void CenterPivot() => content.PivotOffset = content.Size * 0.5f;

    public void Setup(string text, bool enough, Texture2D demandTex, int num, Action onClick)
    {
        textLabel.Text = text;
        SetDemand(enough, demandTex, num);
        button.Pressed += () => { if (!revealing && !button.Disabled) onClick(); };
    }

    internal void SetDemand(bool enough, Texture2D demandTex, int num)
    {
        bool hasDemand = demandTex != null || num > 0;
        textLabel.OffsetRight = hasDemand ? 780 : 868;
        textLabel.AddThemeColorOverride("font_color", new Color(enough ? "#fcf7e6" : "#91a8b6"));
        requirement.Visible = hasDemand;
        arrow.Visible = !hasDemand;
        needIcon.Texture = demandTex;
        needIcon.Modulate = enough ? Colors.White : new Color(0.8f, 0.8f, 0.8f);
        needNum.Text = num.ToString();
        needNum.AddThemeColorOverride("font_color", new Color(enough ? "#83e5c6" : "#ff8986"));
        button.Disabled = !enough;
    }

    internal void Reveal(int index)
    {
        revealing = true;
        content.Scale = Vector2.Zero;
        content.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;
        content.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Disabled;

        var animation = CreateTween().SetIgnoreTimeScale(true);
        if (index > 0) animation.TweenInterval(index * (ExpandSeconds + SettleSeconds));
        animation.TweenProperty(content, "scale", Vector2.One * 1.1f, ExpandSeconds)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(content, "scale", Vector2.One, SettleSeconds)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        animation.TweenCallback(Callable.From(() =>
        {
            revealing = false;
            content.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Inherited;
            content.FocusBehaviorRecursive = FocusBehaviorRecursiveEnum.Inherited;
        }));
    }
}
