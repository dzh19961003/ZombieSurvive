using Godot;

public partial class ExploreLayerDots : Control
{
    [Export] public float Spacing { get; set; } = 78;
    [Export] public bool ShowConnector { get; set; } = true;

    private static readonly Color Outline = new("#031522");
    private static readonly Color Steel = new("#79b9de");
    private static readonly Color Gold = new("#ffbb3f");
    private static readonly Color GoldHighlight = new("#ffdf86");
    private int totalLayers;
    private int currentLayer;

    public void SetLayer(int total, int current)
    {
        totalLayers = total;
        currentLayer = total > 0 ? Mathf.Clamp(current, 1, total) : 0;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (totalLayers < 1)
            return;

        Vector2 center = Size / 2;
        int farthest = Mathf.Max(currentLayer - 1, totalLayers - currentLayer);
        float step = Mathf.Min(Spacing, Mathf.Max(1, center.X - 38) / Mathf.Max(1, farthest));
        if (ShowConnector && totalLayers > 1)
            DrawLine(center + new Vector2((1 - currentLayer) * step, 0),
                center + new Vector2((totalLayers - currentLayer) * step, 0), Steel, 5);

        float radius = Mathf.Min(ShowConnector ? 20 : 13, step * 0.27f);
        for (int layer = 1; layer <= totalLayers; layer++)
        {
            if (layer == currentLayer)
                continue;
            var position = center + new Vector2((layer - currentLayer) * step, 0);
            DrawCircle(position, radius + 2, Outline);
            DrawCircle(position, radius, Steel);
            DrawCircle(position, radius * 0.78f, Outline);
        }

        if (ShowConnector)
        {
            float activeRadius = Mathf.Min(33, step * 0.43f);
            DrawCircle(center, activeRadius + 3, Outline);
            DrawCircle(center, activeRadius, Steel);
            DrawCircle(center, activeRadius * 0.73f, Outline);
            DrawCircle(center, activeRadius * 0.55f, Gold);
            DrawArc(center, activeRadius * 0.47f, -2.85f, -1.15f, 12, GoldHighlight, 3);
        }
        else
        {
            DrawCircle(center, radius * 1.2f + 2, Outline);
            DrawCircle(center, radius * 1.2f, Gold);
        }
    }
}
