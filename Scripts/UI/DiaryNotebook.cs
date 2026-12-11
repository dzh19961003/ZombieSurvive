using Godot;

public partial class DiaryNotebook : Node2D
{
    [Export] private Texture2D openBook;
    [Export] private Texture2D frontCover;

    private static readonly Vector2 BookSize = new(1100, 1796);
    private static readonly Rect2 FrontCoverUv = new(20f / 1024, 19f / 1536, 986f / 1024, 1498f / 1536);
    private static readonly Rect2 InnerCoverUv = new(121f / 1086, 108f / 1448, 898f / 1086, 1266f / 1448);
    private static readonly Color CoverEdge = new("#543725");
    private const float SpineX = 121f / 1086;
    private const float CoverTop = 140f;
    private const float CoverHeight = 1520f;
    private const float CoverWidth = 888f;
    private const float PerspectiveStrength = 0.085f;
    private const int CoverStrips = 8;
    private float progress = 1f;

    internal Vector2 ClosedCenter => Position + new Vector2(
        BookSize.X * SpineX + CoverWidth / 2f, CoverTop + CoverHeight / 2f);

    public void SetOpeningProgress(float value)
    {
        progress = Mathf.Clamp(value, 0f, 1f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (progress >= 1f)
        {
            DrawTextureRect(openBook, new Rect2(Vector2.Zero, BookSize), false);
            return;
        }

        float spine = BookSize.X * SpineX;
        Vector2 artSize = openBook.GetSize();
        float artSpine = artSize.X * SpineX;
        DrawTextureRectRegion(openBook,
            new Rect2(spine, 0, BookSize.X - spine, BookSize.Y),
            new Rect2(artSpine, 0, artSize.X - artSpine, artSize.Y));

        float turn = Mathf.SmoothStep(0.025f, 0.92f, progress);
        float angle = turn * Mathf.Pi;
        float cos = Mathf.Cos(angle);
        float sin = Mathf.Sin(angle);
        float settled = Mathf.SmoothStep(0.82f, 0.96f, progress);

        if (settled > 0f)
        {
            DrawTextureRectRegion(openBook,
                new Rect2(0, 0, spine, BookSize.Y),
                new Rect2(0, 0, artSpine, artSize.Y));
        }

        if (settled < 1f)
            DrawTurningCover(spine, cos, sin, 1f - settled);
    }

    private void DrawTurningCover(float spine, float cos, float sin, float opacity)
    {
        bool facingFront = cos >= 0f;
        Texture2D material = facingFront ? frontCover : openBook;
        Rect2 uv = facingFront ? FrontCoverUv : InnerCoverUv;
        float light = 1f - (facingFront ? 0.25f : 0.28f) * sin;
        var tint = new Color(light, light, light, opacity);
        Color[] colors = [tint, tint, tint, tint];

        if (sin > 0.02f)
        {
            var edge = new Color(CoverEdge, opacity);
            DrawLine(CoverPoint(spine, cos, sin, 1f, -1f), CoverPoint(spine, cos, sin, 1f, 1f),
                edge, 7f * sin, true);
        }

        for (int i = 0; i < CoverStrips; i++)
        {
            float start = i / (float)CoverStrips;
            float end = (i + 1) / (float)CoverStrips;
            Vector2[] points =
            [
                CoverPoint(spine, cos, sin, start, -1f), CoverPoint(spine, cos, sin, end, -1f),
                CoverPoint(spine, cos, sin, end, 1f), CoverPoint(spine, cos, sin, start, 1f)
            ];
            float u0 = uv.Position.X + uv.Size.X * start;
            float u1 = uv.Position.X + uv.Size.X * end;
            Vector2[] uvs =
            [
                new(u0, uv.Position.Y), new(u1, uv.Position.Y),
                new(u1, uv.End.Y), new(u0, uv.End.Y)
            ];
            DrawPrimitive(points, colors, uvs, material);
        }
    }

    // The spine stays fixed. The outer edge moves toward the camera during the turn.
    private static Vector2 CoverPoint(float spine, float cos, float sin, float distance, float side)
    {
        float perspective = 1f / (1f - PerspectiveStrength * sin * distance);
        float halfHeight = CoverHeight / 2f;
        return new Vector2(
            spine + CoverWidth * distance * cos * perspective,
            CoverTop + halfHeight + halfHeight * side * perspective);
    }
}
