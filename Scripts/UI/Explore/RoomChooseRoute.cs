using Godot;
using System.Collections.Generic;

public partial class RoomChooseRoute : Control
{
    private const float ArrowTipY = 8;
    private const float ArrowBaseY = 246;
    private static readonly Color Outline = new("#031522");
    private static readonly Color Gold = new("#ffbb3f");
    private static readonly Color MapLine = new(0.24f, 0.48f, 0.63f, 0.23f);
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
        DrawFloorPlan();
        if (showArrows && roomCount > 0)
            DrawArrows();
    }

    private void DrawFloorPlan()
    {
        Vector2[] outline =
        {
            new(98, 102), new(98, 154), new(116, 154), new(116, 274),
            new(246, 274), new(246, 304), new(834, 304), new(834, 274),
            new(964, 274), new(964, 154), new(982, 154), new(982, 102),
            new(806, 102), new(806, 74), new(568, 74), new(568, 104),
            new(512, 104), new(512, 74), new(274, 74), new(274, 102), new(98, 102)
        };
        DrawPolyline(outline, MapLine, 4);
        for (int x = 165; x < 960; x += 82)
            DrawLine(new Vector2(x, 103), new Vector2(x, 272), MapLine.Darkened(0.15f), 2);
        DrawLine(new Vector2(116, 156), new Vector2(964, 156), MapLine, 2);
        DrawLine(new Vector2(116, 224), new Vector2(964, 224), MapLine, 2);
    }

    private void DrawArrows()
    {
        float center = Size.X / 2;
        var routes = new List<Vector2[]> { new[] { new Vector2(center, ArrowBaseY), new Vector2(center, 202) } };
        var arrowheads = new List<float>();
        for (int index = 0; index < roomCount; index++)
        {
            float offset = (index - (roomCount - 1) / 2f) * roomPitch;
            float x = center + offset;
            arrowheads.Add(x);
            if (offset == 0)
            {
                // Single card, or the straight center branch of an odd-sized row.
                routes.Add(new[] { new Vector2(center, 202), new Vector2(center, 32) });
                continue;
            }

            // Two cards have only the mirrored side branches; three also use the center branch.
            float direction = Mathf.Sign(offset);
            float shoulder = center + direction * Mathf.Min(68, Mathf.Abs(offset) * 0.40f);
            routes.Add(new[]
            {
                new Vector2(center, 202), new Vector2(shoulder, 139),
                new Vector2(x - direction * 30, 139), new Vector2(x, 112), new Vector2(x, 32)
            });
        }

        foreach (var route in routes)
            DrawPolyline(route, Outline, 20);
        foreach (var route in routes)
            DrawPolyline(route, Gold, 14);
        foreach (float x in arrowheads)
        {
            DrawColoredPolygon(new[] { new Vector2(x, ArrowTipY - 3), new Vector2(x - 26, 36), new Vector2(x + 26, 36) }, Outline);
            DrawColoredPolygon(new[] { new Vector2(x, ArrowTipY), new Vector2(x - 21, 34), new Vector2(x + 21, 34) }, Gold);
        }
    }

}
