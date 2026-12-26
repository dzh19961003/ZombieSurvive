using Godot;
using System;
using System.Collections.Generic;

public partial class ItemPickupFeed : CanvasLayer
{
    private const string AnchorGroup = "item_pickup_anchor";
    private const int VisibleRows = 4;
    private const int StatusVisibleRows = 2;
    private const float CardWidth = 288f;
    private const float CardHeight = 68f;
    private const float RowSpacing = CardHeight + 10f;
    // 与探索事件的 Stage/ItemPickupAnchor 相对画面中心的位置一致。
    private static readonly Vector2 DefaultAnchorOffset = new(-508, 84);
    private const ulong StaggerMilliseconds = 300;
    private const double ShiftDuration = 0.14;
    private const double FadeIn = 0.16;
    private const double Hold = 1.55;
    private const double StatusDriftDuration = 0.85;
    private const double FadeOut = 0.3;

    private readonly Queue<Action<ItemPickupCard>> _pending = new();
    private readonly List<Node2D> _slots = new(VisibleRows);
    private Node2D _stack;
    private ulong _nextStart;

    [Export] private PackedScene _cardScene;

    internal float PlaybackSpeed { private get; set; } = 1f;
    internal bool IsStatusFeed { private get; set; }
    internal bool HasPendingNotices => _pending.Count > 0 || _slots.Count > 0;

    public override void _Ready()
    {
        var overlay = GetNode<Control>("Overlay");
        overlay.MouseBehaviorRecursive = Control.MouseBehaviorRecursiveEnum.Disabled;
        _stack = overlay.GetNode<Node2D>("Stack");
        SetProcess(false);
    }

    internal void Enqueue(MyProject.Item item, int count) => Enqueue(card => card.SetItem(item, count));

    internal void Enqueue(ExplorationNoticeKind kind, double delta) => Enqueue(card => card.SetStatus(kind, delta));

    private void Enqueue(Action<ItemPickupCard> populate)
    {
        _pending.Enqueue(populate);
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        _stack.Position = GetStackAnchor();
        ulong now = Godot.Time.GetTicksMsec();
        int maxVisible = IsStatusFeed ? StatusVisibleRows : VisibleRows;
        if (_slots.Count < maxVisible && now >= _nextStart && _pending.TryDequeue(out var populate))
        {
            _nextStart = now + (ulong)(StaggerMilliseconds / PlaybackSpeed);
            Play(populate);
        }
    }

    private Vector2 GetStackAnchor()
    {
        Rect2 viewport = GetViewport().GetVisibleRect();
        var anchor = viewport.GetCenter() + DefaultAnchorOffset;
        var anchors = GetTree().GetNodesInGroup(AnchorGroup);
        for (int i = anchors.Count - 1; i >= 0; i--)
        {
            if (anchors[i] is Marker2D marker && marker.IsVisibleInTree())
            {
                anchor = marker.GlobalPosition;
                break;
            }
        }

        if (IsStatusFeed)
            anchor.X = 2 * viewport.GetCenter().X - anchor.X - CardWidth;
        return anchor;
    }

    private void Play(Action<ItemPickupCard> populate)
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
        populate(card);

        var tween = card.CreateTween().SetIgnoreTimeScale(true).SetSpeedScale(PlaybackSpeed);
        if (previousRows > 0)
            tween.TweenInterval(ShiftDuration);
        tween.TweenProperty(card, "modulate:a", 1.0f, FadeIn);
        tween.Parallel().TweenProperty(card, "position:y", -CardHeight, FadeIn)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        if (IsStatusFeed)
            tween.TweenProperty(card, "position:y", -CardHeight - 32, StatusDriftDuration);
        else
            tween.TweenInterval(Hold);
        tween.TweenProperty(card, "modulate:a", 0.0f, FadeOut);
        tween.Parallel().TweenProperty(card, "position:y", -CardHeight - (IsStatusFeed ? 48 : 12), FadeOut);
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
