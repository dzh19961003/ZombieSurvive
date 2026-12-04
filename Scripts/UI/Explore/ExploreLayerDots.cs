using System;
using Godot;

public partial class ExploreLayerDots : Control
{
    [Export] public float Spacing { get; set; } = 94;
    [Export] public bool ShowConnector { get; set; } = true;

    private static readonly Color Outline = new("#031522");
    private static readonly Color Steel = new("#79b9de");
    private static readonly Color LockedSteel = new("#526e82");
    private static readonly Color Gold = new("#ffbb3f");
    private static readonly Color GoldHighlight = new("#ffdf86");

    private int currentLayer;
    private int unlockedLayer;
    public event Action<int> LayerSelected;

    public override void _Ready()
    {
        Resized += LayoutTargets;
    }

    public void SetLayer(int total, int current, int unlocked)
    {
        currentLayer = total > 0 ? Mathf.Clamp(current, 1, total) : 0;
        unlockedLayer = Mathf.Clamp(unlocked, 0, total);

        if (GetChildCount() != total)
        {
            foreach (Node child in GetChildren())
            {
                RemoveChild(child);
                child.QueueFree();
            }

            for (int layer = 1; layer <= total; layer++)
            {
                int selectedLayer = layer;
                var target = new Button
                {
                    Name = $"Layer{layer}",
                    TooltipText = $"第{layer}层",
                    MouseDefaultCursorShape = CursorShape.PointingHand,
                    SelfModulate = Colors.Transparent
                };
                target.Pressed += () => LayerSelected?.Invoke(selectedLayer);
                target.MouseEntered += QueueRedraw;
                target.MouseExited += QueueRedraw;
                target.FocusEntered += QueueRedraw;
                target.FocusExited += QueueRedraw;
                AddChild(target);
            }
        }

        LayoutTargets();
    }

    private float Step => Mathf.Min(Spacing, Size.X / Mathf.Max(1, GetChildCount()));

    private Vector2 CenterAt(int index) =>
        Size / 2 + new Vector2((index - (GetChildCount() - 1) / 2f) * Step, 0);

    private void LayoutTargets()
    {
        var hitSize = new Vector2(Mathf.Max(0, Step - 4), Size.Y);
        for (int i = 0; i < GetChildCount(); i++)
        {
            var target = GetChild<Button>(i);
            target.Size = hitSize;
            target.Position = CenterAt(i) - hitSize / 2;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        int count = GetChildCount();
        if (count == 0 || Step <= 0) return;

        if (ShowConnector && count > 1)
            DrawLine(CenterAt(0), CenterAt(count - 1), LockedSteel, 5);

        for (int i = 0; i < count; i++)
        {
            bool active = i + 1 == currentLayer;
            bool locked = i + 1 > unlockedLayer;
            var target = GetChild<Button>(i);
            var edge = locked ? LockedSteel : Steel;
            if (target.IsHovered() || target.HasFocus())
                edge = edge.Lightened(0.30f);

            Vector2 center = CenterAt(i);
            float radius = Mathf.Min(active ? 38 : 32, Step * (active ? 0.43f : 0.35f));
            DrawCircle(center, radius + 3, Outline);
            DrawCircle(center, radius, edge);
            DrawCircle(center, radius * 0.81f, Outline);
            if (active)
            {
                DrawCircle(center, radius * 0.63f, Gold);
                DrawArc(center, radius * 0.53f, -2.85f, -1.15f, 12, GoldHighlight, 3);
            }
            else if (locked)
            {
                DrawLock(center, radius / 32, edge.Lightened(0.30f));
            }
        }
    }

    private void DrawLock(Vector2 center, float scale, Color color)
    {
        DrawArc(center + new Vector2(0, -3) * scale, 8 * scale, Mathf.Pi, Mathf.Tau, 12, color, 4 * scale, true);
        DrawRect(new Rect2(center + new Vector2(-12, -4) * scale, new Vector2(24, 18) * scale), color);
        DrawRect(new Rect2(center + new Vector2(-2, 2) * scale, new Vector2(4, 7) * scale), Outline);
    }
}
