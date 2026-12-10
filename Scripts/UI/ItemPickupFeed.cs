using Godot;
using System.Collections.Generic;

public partial class ItemPickupFeed : CanvasLayer
{
    private const string AnchorGroup = "item_pickup_anchor";
    private const int VisibleRows = 4;
    private const float CardWidth = 288f;
    private const float CardHeight = 68f;
    private const float RowSpacing = CardHeight + 10f;
    private const float PopupGap = 24f;
    private const ulong StaggerMilliseconds = 300;
    private const double ShiftDuration = 0.14;
    private const double FadeIn = 0.16;
    private const double Hold = 1.55;
    private const double FadeOut = 0.3;

    private readonly record struct Pickup(MyProject.Item Item, int Count);

    private readonly Queue<Pickup> _pending = new();
    private readonly List<Node2D> _slots = new(VisibleRows);
    private Node2D _stack;
    private Vector2? _popupAnchorOffset;
    private ulong _nextStart;

    [Export] private PackedScene _cardScene;

    internal float PlaybackSpeed { private get; set; } = 1f;

    public override void _Ready()
    {
        var overlay = GetNode<Control>("Overlay");
        overlay.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        _stack = overlay.GetNode<Node2D>("Stack");
        SetProcess(false);
    }

    internal void Enqueue(MyProject.Item item, int count)
    {
        _pending.Enqueue(new Pickup(item, count));
        SetProcess(true);
    }

    internal void AlignAbovePopup(Rect2 popup)
    {
        var anchor = new Vector2(popup.GetCenter().X - CardWidth / 2, popup.Position.Y - PopupGap);
        _popupAnchorOffset = anchor - GetViewport().GetVisibleRect().GetCenter();
    }

    public override void _Process(double delta)
    {
        _stack.Position = GetStackAnchor();
        ulong now = Godot.Time.GetTicksMsec();
        if (_slots.Count < VisibleRows && now >= _nextStart && _pending.TryDequeue(out var pickup))
        {
            _nextStart = now + (ulong)(StaggerMilliseconds / PlaybackSpeed);
            Play(pickup);
        }
    }

    private Vector2 GetStackAnchor()
    {
        Rect2 viewport = GetViewport().GetVisibleRect();
        if (_popupAnchorOffset is Vector2 popupOffset)
            return viewport.GetCenter() + popupOffset;

        var anchors = GetTree().GetNodesInGroup(AnchorGroup);
        for (int i = anchors.Count - 1; i >= 0; i--)
        {
            if (anchors[i] is Marker2D marker && marker.IsVisibleInTree())
                return marker.GlobalPosition;
        }

        return new Vector2(32, viewport.End.Y - 28);
    }

    private void Play(Pickup pickup)
    {
        int previousRows = _slots.Count;
        for (int i = 0; i < previousRows; i++)
        {
            Node2D existing = _slots[i];
            existing.CreateTween().SetIgnoreTimeScale(true).SetSpeedScale(PlaybackSpeed)
                .TweenProperty(existing, "position:y", -(previousRows - i) * RowSpacing, ShiftDuration)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        }

        var slot = new Node2D();
        _stack.AddChild(slot);
        _slots.Add(slot);

        var card = _cardScene.Instantiate<ItemPickupCard>();
        card.Position = new Vector2(0, -CardHeight + 10);
        card.Modulate = new Color(1, 1, 1, 0);
        slot.AddChild(card);
        card.SetItem(pickup.Item, pickup.Count);

        var tween = card.CreateTween().SetIgnoreTimeScale(true).SetSpeedScale(PlaybackSpeed);
        if (previousRows > 0)
            tween.TweenInterval(ShiftDuration);
        tween.TweenProperty(card, "modulate:a", 1.0f, FadeIn);
        tween.Parallel().TweenProperty(card, "position:y", -CardHeight, FadeIn)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenInterval(Hold);
        tween.TweenProperty(card, "modulate:a", 0.0f, FadeOut);
        tween.Parallel().TweenProperty(card, "position:y", -CardHeight - 12, FadeOut);
        tween.TweenCallback(Callable.From(() => Remove(slot)));
    }

    private void Remove(Node2D slot)
    {
        _slots.Remove(slot);
        slot.QueueFree();
        if (_slots.Count == 0 && _pending.Count == 0)
            SetProcess(false);
    }
}
