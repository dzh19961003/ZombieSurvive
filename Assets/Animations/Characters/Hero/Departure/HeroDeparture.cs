using Godot;

public partial class HeroDeparture : Node2D
{
    // 工作台首帧提供背影，哑铃首帧提供自然垂下的手臂。
    [Export] public Texture2D Back { get; set; }
    [Export] public Texture2D Arm { get; set; }
    [Export] public Texture2D Pack { get; set; }

    private float _step;
    private bool _returning;

    internal void SetStride(float step, bool returning)
    {
        _returning = returning;
        // 保留像素动画的逐帧节奏，位移和渐隐仍连续插值。
        _step = Mathf.Round(step * 4) / 4;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float phase = _step * Mathf.Pi;
        float swing = Mathf.Sin(phase);
        float reach = Mathf.Cos(phase) * Mathf.SmoothStep(0, 0.5f, _step);
        var hip = new Vector2(Mathf.Round(-2 * swing), -67 - Mathf.Round(3 * Mathf.Abs(swing)));

        DrawSetTransform(Vector2.Zero, 0, new Vector2(1, 0.27f));
        DrawCircle(Vector2.Zero, 34, new Color(0.04f, 0.03f, 0.04f, 0.24f));
        DrawCircle(Vector2.Zero, 24, new Color(0.04f, 0.03f, 0.04f, 0.22f));

        DrawLeg(hip, -1, -reach, Mathf.Max(0, -swing));
        DrawLeg(hip, 1, reach, Mathf.Max(0, swing));
        var shoulders = hip + new Vector2(Mathf.Round(reach), -58);
        float bounce = Mathf.Round(2 * Mathf.Abs(swing));
        if (_returning)
        {
            DrawFront(shoulders, reach, bounce);
            return;
        }
        DrawSetTransform(hip);
        DrawTextureRectRegion(Back, new Rect2(-23, -7, 46, 9), new Rect2(14, 106, 46, 9));

        // 用未抬手的一侧拼出对称连帽衫，保留原画完整的发型与耳朵。
        for (int side = -1; side <= 1; side += 2)
        {
            DrawSetTransform(shoulders, 0, new Vector2(-side, 1));
            DrawTextureRectRegion(Back, new Rect2(-20, 0, 20, 53), new Rect2(17, 55, 20, 53));
            DrawArm(shoulders, side, -side * reach);
        }
        DrawSetTransform(shoulders);
        DrawTextureRectRegion(Back, new Rect2(-37, -55, 74, 55), new Rect2(0, 0, 74, 55));
        DrawStraps();
        DrawTextureRect(Pack, new Rect2(-24, 7 + bounce, 48, 49), false);
    }

    private void DrawFront(Vector2 shoulders, float reach, float bounce)
    {
        DrawSetTransform(shoulders);
        DrawTextureRect(Pack, new Rect2(-29, 5 + bounce, 58, 54), false);
        // 哑铃首帧的正面头部和衣身，手臂独立摆动。
        DrawTextureRectRegion(Arm, new Rect2(-17, 7, 34, 43), new Rect2(37, 62, 34, 43));
        DrawArm(shoulders, -1, reach);
        DrawArm(shoulders, 1, -reach);
        DrawSetTransform(shoulders);
        DrawStraps();
        DrawTextureRectRegion(Arm, new Rect2(-38, -55, 74, 62), new Rect2(16, 0, 74, 62));
    }

    private void DrawStraps()
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var top = new Vector2(15 * side, 6);
            var end = new Vector2(12 * side, 42);
            DrawLine(top, end, new Color("19170b"), 7);
            DrawLine(top, end, new Color("615f24"), 4);
            DrawRect(new Rect2(13 * side - 4, 26, 8, 7), new Color("231f11"));
            DrawRect(new Rect2(13 * side - 3, 27, 6, 5), new Color("deb466"));
            DrawRect(new Rect2(13 * side - 2, 29, 4, 2), new Color("534324"));
        }
    }

    private void DrawLeg(Vector2 hip, int side, float reach, float lift)
    {
        // 交替屈膝、提踵。鞋底向后翻时露出暗色的鞋纹。
        float heel = Mathf.Round(14 * reach - 14 * lift);
        float bootHeight = 32 - Mathf.Round(5 * lift);
        float knee = heel - bootHeight;
        if (_returning)
        {
            // 第三帧左腿没有被手或器材遮挡，镜像取另一条腿。
            DrawSetTransform(hip, 0, new Vector2(-side, 1));
            DrawTextureRectRegion(Arm, new Rect2(-26, -8, 26, knee - hip.Y + 9), new Rect2(208, 105, 26, 45));
            DrawTextureRectRegion(Arm, new Rect2(-26, knee - hip.Y, 26, bootHeight), new Rect2(208, 150, 26, 30));
            return;
        }
        DrawSetTransform(hip, 0, new Vector2(side, 1));
        DrawTextureRectRegion(Back, new Rect2(0, 0, 26, knee - hip.Y + 1), new Rect2(37, 113, 26, 35));
        DrawTextureRectRegion(Back, new Rect2(0, knee - hip.Y, 26, bootHeight), new Rect2(37, 148, 26, 32));
        if (lift < 0.5f) return;

        float sole = heel - hip.Y - Mathf.Round(10 * lift);
        DrawRect(new Rect2(3, sole, 17, heel - hip.Y - sole - 1), new Color("211912"));
        DrawRect(new Rect2(5, sole + 2, 13, 2), new Color("503829"));
        DrawRect(new Rect2(6, sole + 5, 11, 1), new Color("503829"));
    }

    private void DrawArm(Vector2 shoulders, int side, float reach)
    {
        var joint = shoulders + new Vector2(15 * side, 7);
        DrawSetTransform(joint, -side * (0.04f + 0.06f * reach), new Vector2(side, 0.94f + 0.13f * reach));
        // 顺着袖口和手指的像素轮廓取样，避开原图的裤兜。
        DrawStrip(68, 62, 84);
        DrawStrip(69, 84, 93);
        DrawStrip(70, 93, 101);
        DrawStrip(71, 101, 115);
        DrawStrip(73, 115, 121);

        void DrawStrip(int x, int top, int bottom)
        {
            var source = new Rect2(x, top, 86 - x, bottom - top);
            DrawTextureRectRegion(Arm, new Rect2(source.Position - new Vector2(68, 62), source.Size), source);
        }
    }
}
