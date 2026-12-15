using Godot;

public partial class HungerGainNotice : CanvasLayer
{
    private const double SlotFadeIn = 0.32;
    private static readonly Color NewSlotColor = new(1.10f, 1.59f, 0.90f);

    [Export] private Texture2D _filledSlotTexture;

    private Control _overlay;
    private Panel _badge;
    private Label _gain;
    private TextureRect[] _fills;

    public override void _Ready()
    {
        _overlay = GetNode<Control>("Overlay");
        var card = _overlay.GetNode<Control>("Card");
        _badge = card.GetNode<Panel>("Badge");
        _gain = _badge.GetNode<Label>("Gain");
        var slots = card.GetNode<HBoxContainer>("Slots");
        _fills = new TextureRect[slots.GetChildCount()];
        for (int i = 0; i < _fills.Length; i++)
        {
            var fill = new TextureRect
            {
                Name = "Fill",
                Texture = _filledSlotTexture,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            slots.GetChild<TextureRect>(i).AddChild(fill);
            fill.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            _fills[i] = fill;
        }
    }

    internal Tween Play(int before, int after)
    {
        _overlay.Modulate = new Color(1f, 1f, 1f, 0f);
        _gain.Text = $"+{after - before}";
        GainNoticeBadge.Prepare(_badge);
        for (int i = 0; i < _fills.Length; i++)
        {
            var fill = _fills[i];
            fill.Visible = i < after;
            fill.Modulate = i < before ? Colors.White : new Color(NewSlotColor, 0f);
        }
        _overlay.Show();

        var animation = CreateTween().SetIgnoreTimeScale(true);
        animation.TweenProperty(_overlay, "modulate:a", 1.0f, 0.14);
        // 先亮起增加的格子，数字随后落位。
        animation.TweenProperty(_fills[before], "modulate:a", 1.0f, SlotFadeIn);
        for (int i = before + 1; i < after; i++)
            animation.Parallel().TweenProperty(_fills[i], "modulate:a", 1.0f, SlotFadeIn);
        GainNoticeBadge.AppendLanding(animation, _badge);
        animation.TweenInterval(1.0);
        animation.TweenProperty(_overlay, "modulate:a", 0.0f, 0.18);
        animation.TweenCallback(Callable.From(_overlay.Hide));
        return animation;
    }
}
