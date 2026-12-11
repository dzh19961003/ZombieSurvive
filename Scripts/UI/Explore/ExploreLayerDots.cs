using System;
using Godot;

public partial class ExploreLayerDots : Control
{
    [Export] public float Spacing { get; set; } = 94;
    [Export] public bool ShowConnector { get; set; } = true;

    private static readonly Color Outline = new("#0a1b25");
    private static readonly Color Face = new("#102837");
    private static readonly Color Steel = new("#80a0b0");
    private static readonly Color LockedSteel = new("#597381");
    private static readonly Color CurrentEdge = new("#d2ad79");
    private static readonly Color Gold = new("#c9a473");
    private static readonly Color GoldShade = new("#6e563f");
    private static readonly Color GoldHighlight = new("#ebcd96");
    private static readonly Color LockFace = new("#849ba6");
    private static readonly Color LockKeyhole = new("#203b4a");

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
            DrawLine(CenterAt(0), CenterAt(count - 1), new Color("#476678"), 3, true);

        for (int i = 0; i < count; i++)
        {
            bool active = i + 1 == currentLayer;
            bool locked = i + 1 > unlockedLayer;
            var target = GetChild<Button>(i);
            var edge = active ? CurrentEdge : locked ? LockedSteel : Steel;
            if (target.IsHovered() || target.HasFocus())
                edge = edge.Lightened(0.30f);

            Vector2 center = CenterAt(i);
            float radius = Mathf.Min(28, Step * 0.35f);
            float scale = radius / 28;
            DrawDisc(center, radius + 3 * scale, new Color("#0a202d"), Outline, 5 * scale, 18);
            DrawDisc(center, radius, Face, edge, 2.5f * scale, 18);
            if (active)
            {
                DrawDisc(center, 15 * scale, Gold, GoldShade, 2 * scale, 14);
                DrawPolyline(new[] { center + new Vector2(-8, -5) * scale,
                    center + new Vector2(-5, -9) * scale, center + new Vector2(0, -10) * scale },
                    GoldHighlight, 1.6f * scale, true);
            }
            else if (locked)
            {
                DrawLock(center, scale);
            }
        }
    }

    private void DrawDisc(Vector2 center, float radius, Color face, Color edge, float width, int sides)
    {
        var vertices = new Vector2[sides + 1];
        for (int i = 0; i < sides; i++)
            vertices[i] = center + Vector2.FromAngle((i + 0.5f) * Mathf.Tau / sides) * radius;
        vertices[^1] = vertices[0];
        DrawColoredPolygon(vertices[..sides], face);
        DrawPolyline(vertices, edge, width, true);
    }

    private void DrawLock(Vector2 center, float scale)
    {
        Vector2[] body = { new(-8, -3), new(8, -3), new(10, -1), new(10, 10),
            new(8, 12), new(-8, 12), new(-10, 10), new(-10, -1) };
        Vector2[] shackle = { new(-6, -3), new(-6, -7), new(-3, -11),
            new(3, -11), new(6, -7), new(6, -3) };
        DrawColoredPolygon(Array.ConvertAll(body, point => center + point * scale), LockFace);
        DrawPolyline(Array.ConvertAll(shackle, point => center + point * scale), LockFace, 2.6f * scale, true);
        DrawRect(new Rect2(center + new Vector2(-1, 2) * scale, new Vector2(2, 6) * scale), LockKeyhole);
    }
}
