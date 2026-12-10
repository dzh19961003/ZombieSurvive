using Godot;
using System.Collections.Generic;
using Attribute = PlayerManager.TrainStatType;

public partial class AttributeUpgradeNotice : CanvasLayer
{
    private const double FadeIn = 0.20;
    private const double SweepDuration = 0.48;
    private const double Hold = 0.95;
    private const double FadeOut = 0.22;
    private const string IconDirectory = "res://Assets/Images/UI/New/";

    private readonly record struct Change(Attribute Attribute, int Before, int After);
    private readonly record struct Appearance(string Title, string Icon, Color Accent, Color Highlight);

    private readonly List<Change> _settlement = new(3);
    private readonly Queue<Change> _queue = new();
    private Tween _animation;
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

    internal void RecordChange(Attribute attribute, int before, int after)
    {
        // A settlement can call AddItem repeatedly before returning to the scene tree.
        if (_settlement.Count == 0)
            CallDeferred(nameof(EnqueueSettlement));

        int index = _settlement.FindIndex(change => change.Attribute == attribute);
        if (index >= 0)
            _settlement[index] = _settlement[index] with { After = after };
        else
            _settlement.Add(new Change(attribute, before, after));
    }

    private void EnqueueSettlement()
    {
        foreach (var change in _settlement)
        {
            if (change.After > change.Before)
                _queue.Enqueue(change);
        }
        _settlement.Clear();

        if (_animation == null)
            PlayNext();
    }

    private void PlayNext()
    {
        if (!_queue.TryDequeue(out var change))
        {
            _overlay.Hide();
            _animation = null;
            return;
        }

        SetAppearance(change);
        _overlay.Modulate = new Color(1, 1, 1, 0);
        _badge.Modulate = new Color(1, 1, 1, 0);
        _badge.PivotOffset = _badge.Size * 0.5f;
        _badge.Scale = Vector2.One * 1.2f;
        SetSweepProgress(0);
        _overlay.Show();

        _animation = CreateTween().SetIgnoreTimeScale(true);
        _animation.TweenProperty(_overlay, "modulate:a", 1.0f, FadeIn)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _animation.TweenMethod(Callable.From<float>(SetSweepProgress), 0.0f, 1.0f, SweepDuration);
        _animation.Parallel().TweenProperty(_badge, "scale", Vector2.One, 0.18)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _animation.Parallel().TweenProperty(_badge, "modulate:a", 1.0f, 0.09)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        _animation.TweenInterval(Hold);
        _animation.TweenProperty(_overlay, "modulate:a", 0.0f, FadeOut);
        _animation.TweenCallback(Callable.From(PlayNext));
    }

    private void SetAppearance(Change change)
    {
        var art = change.Attribute switch
        {
            Attribute.Strength => new Appearance("强健", "strength.png", new Color("#efa94a"), new Color("#ffda95")),
            Attribute.Agility => new Appearance("速度", "speed.png", new Color("#48b3d8"), new Color("#9ce6fd")),
            _ => new Appearance("智力", "brain.png", new Color("#b995ee"), new Color("#e0c9ff")),
        };

        _attribute.Text = art.Title;
        _icon.Texture = GD.Load<Texture2D>(IconDirectory + art.Icon);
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

        FitNumber(_before, change.Before.ToString(), 43);
        FitNumber(_after, change.After.ToString(), 64);
        FitNumber(_gain, $"+{(long)change.After - change.Before}", 41);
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
