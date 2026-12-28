using Godot;

namespace MyProject;

// 原点是双脚间的地面。按 144 × 384 原画的裤缝、膝盖和靴口分段。
public partial class ZombieIntruder : Node2D
{
    private readonly Texture2D _sprite = GD.Load<Texture2D>("res://Assets/Animations/Characters/Zombie/zombie-front.png");
    private float _step;

    internal void Advance(float progress)
    {
        _step = Mathf.Round(progress * 4 * 6) / 6;
        float emerge = Mathf.SmoothStep(0, 0.35f, progress);
        Position = new Vector2(6 - 13 * progress, -10 + 99 * progress);
        Scale = Vector2.One * Mathf.Lerp(0.33f, 0.43f, progress);
        Modulate = new Color(0.19f, 0.18f, 0.22f, 0).Lerp(Colors.White, emerge);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float phase = Mathf.Pi * _step;
        float swing = Mathf.Sin(phase);
        float stride = Mathf.Cos(phase) * Mathf.SmoothStep(0, 0.7f, _step)
            * (1 - Mathf.SmoothStep(3.2f, 4, _step));
        Vector2 hip = new(8 * swing, -133 - 7 * Mathf.Abs(swing));
        DrawSetTransform(Vector2.Zero, 0, new Vector2(1, 0.25f));
        DrawCircle(Vector2.Zero, 61, new Color(0.04f, 0.03f, 0.04f, 0.32f));
        DrawLeg(hip, false, -stride, Mathf.Max(0, swing));
        DrawLeg(hip, true, stride, Mathf.Max(0, -swing));

        // 失衡时肩膀带着头和伸出的手向负重脚一侧倾斜。
        DrawSetTransform(hip, 0.065f * swing - 0.035f * stride);
        DrawTextureRectRegion(_sprite, new Rect2(-72, -242, 144, 246), new Rect2(0, 0, 144, 246));
        DrawTextureRectRegion(_sprite, new Rect2(42, 4, 30, 10), new Rect2(114, 246, 30, 10));
    }

    private void DrawLeg(Vector2 hip, bool right, float reach, float lift)
    {
        float x = right ? 72 : 0;
        float foot = 29 * reach - 18 * lift;
        float ankle = foot - 59 + 7 * lift;
        float knee = Mathf.Lerp(hip.Y, ankle, 0.5f) - 9 * lift;
        float kneeX = hip.X * 0.6f + (right ? 1 : -1) * 4 * lift;
        DrawSetTransform(Vector2.Zero);
        float width = right ? 42 : 72; // 避开垂下的手指
        DrawTextureRectRegion(_sprite, new Rect2(x - 72 + hip.X, hip.Y - 6, width, knee - hip.Y + 9),
            new Rect2(x, 236, width, 47));
        DrawTextureRectRegion(_sprite, new Rect2(x - 72 + kneeX, knee, 72, ankle - knee + 2),
            new Rect2(x, 280, 72, 39));
        DrawTextureRectRegion(_sprite, new Rect2(x - 72 + kneeX, ankle, 72, foot - ankle + 6),
            new Rect2(x, 317, 72, 67));
    }
}
