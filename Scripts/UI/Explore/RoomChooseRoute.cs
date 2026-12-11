using Godot;
using System.Collections.Generic;

public partial class RoomChooseRoute : Control
{
    [Export] private Texture2D floorPlan;

    private const float ArrowTipY = 10;
    private const float ArrowBaseY = 233;
    private const float JunctionY = 201;
    private const float ArrowStemY = 29;
    private static readonly Color Outline = new("#071925");
    private static readonly Color Gold = new("#b79668");
    private int roomCount;
    private float roomPitch;
    private bool showArrows;

    public void SetRooms(int count, float cardWidth, float gap)
    {
        roomCount = count;
        roomPitch = cardWidth + gap;
        QueueRedraw();
    }

    public void SetArrowsVisible(bool value)
    {
        showArrows = value;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawTextureRect(floorPlan, new Rect2(Vector2.Zero, Size), false);
        if (showArrows && roomCount > 0)
            DrawArrows();
    }

    private void DrawArrows()
    {
        float center = Size.X / 2;
        var junction = new Vector2(center, JunctionY);
        var routes = new List<Vector2[]> { new[] { new Vector2(center, ArrowBaseY), junction } };
        var arrowheads = new List<float>();
        for (int index = 0; index < roomCount; index++)
        {
            float offset = (index - (roomCount - 1) / 2f) * roomPitch;
            float x = center + offset;
            arrowheads.Add(x);
            if (offset == 0)
            {
                // Single card, or the straight center branch of an odd-sized row.
                routes.Add(new[] { junction, new Vector2(center, ArrowStemY) });
                continue;
            }

            // Two cards have only the mirrored side branches; three also use the center branch.
            float direction = Mathf.Sign(offset);
            float shoulder = center + direction * Mathf.Min(68, Mathf.Abs(offset) * 0.40f);
            routes.Add(new[]
            {
                junction, new Vector2(shoulder, 139),
                new Vector2(x - direction * 32, 139), new Vector2(x, 112), new Vector2(x, ArrowStemY)
            });
        }

        foreach (var route in routes)
            DrawPolyline(route, Outline, 12, true);
        foreach (var route in routes)
            DrawPolyline(route, Gold, 6, true);
        foreach (float x in arrowheads)
        {
            Vector2[] head = { new(x, ArrowTipY), new(x - 12, 30), new(x + 12, 30), new(x, ArrowTipY) };
            DrawColoredPolygon(head[..3], Gold);
            DrawPolyline(head, new Color("#192732"), 2, true);
        }
        DrawCircle(junction, 8, new Color("#0b2230"), antialiased: true);
        DrawCircle(junction, 6, Gold, antialiased: true);
    }

}
