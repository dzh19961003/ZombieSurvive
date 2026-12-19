using Godot;

public partial class RadioDialOverlay : Control
{
    [Export] public Vector2 DialCenter { get; set; } = new(608f, 253.5f);
    [Export] public float LeftTickAngleDeg { get; set; } = -48f;
    [Export] public float RightTickAngleDeg { get; set; } = 48f;
    public int ActiveTickIndex { get; set; }

    private static readonly Color ArcTrackColor = new(0.05f, 0.14f, 0.20f, 0.72f);
    private static readonly Color MinorTickColor = new(0.42f, 0.58f, 0.68f, 0.55f);
    private static readonly Color InactiveMajorColor = new(0.56f, 0.74f, 0.85f, 0.85f);
    private static readonly Color ActiveAmberColor = new(1f, 0.71f, 0.34f, 1f);
    private static readonly Color ActiveGlowColor = new(1f, 0.68f, 0.26f, 0.28f);
    private static readonly Color InactiveDotBg = new(0.07f, 0.16f, 0.23f, 0.95f);

    public override void _Draw()
    {
        float startRad = Mathf.DegToRad(LeftTickAngleDeg - 14f - 90f);
        float endRad = Mathf.DegToRad(RightTickAngleDeg + 14f - 90f);

        // Subtle engraved scale arc above the metal bezel (bezel outer radius ~84px)
        DrawArc(DialCenter, 92f, startRad, endRad, 40, ArcTrackColor, 4f, true);

        // Minor graduation ticks every 12 degrees between LeftTick and RightTick
        for (int deg = -36; deg <= 36; deg += 12)
        {
            if (deg == 0) continue;
            Vector2 dir = AngleToDir(deg);
            DrawLine(DialCenter + dir * 87f, DialCenter + dir * 96f, MinorTickColor, 2.0f, true);
        }

        DrawMajorTick(LeftTickAngleDeg, ActiveTickIndex == 0);
        DrawMajorTick(0f, ActiveTickIndex == 1);
        DrawMajorTick(RightTickAngleDeg, ActiveTickIndex == 2);
    }

    private void DrawMajorTick(float angleDeg, bool active)
    {
        Vector2 dir = AngleToDir(angleDeg);
        Vector2 pInner = DialCenter + dir * 84f;
        Vector2 pOuter = DialCenter + dir * 105f;
        Vector2 dotPos = DialCenter + dir * 114f;

        if (active)
        {
            DrawLine(pInner, pOuter, ActiveGlowColor, 9f, true);
            DrawLine(pInner, pOuter, ActiveAmberColor, 4.2f, true);
            DrawCircle(dotPos, 10f, ActiveGlowColor);
            DrawCircle(dotPos, 5.5f, ActiveAmberColor);
        }
        else
        {
            DrawLine(pInner, pOuter, InactiveMajorColor, 3.2f, true);
            DrawCircle(dotPos, 5.5f, InactiveDotBg);
            DrawArc(dotPos, 5.5f, 0f, Mathf.Tau, 16, InactiveMajorColor, 1.8f, true);
        }
    }

    private static Vector2 AngleToDir(float angleDeg)
    {
        float rad = Mathf.DegToRad(angleDeg);
        return new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
    }
}
