using Godot;
using MyProject;
using System;

public partial class SafeHouseRest : Control
{
    private Texture2D door, hero, legs;
    private float elapsed;

    internal void Play(Action finished)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Nearest;
        door = GD.Load<Texture2D>("res://Assets/Images/UI/Explore/Strategy/safehouse-front.png");
        hero = GD.Load<Texture2D>("res://Assets/Animations/Characters/Hero/Resting/hero-resting.png");
        legs = GD.Load<Texture2D>("res://Assets/Animations/Characters/Hero/Guitar/hero-seated-base.png");

        Modulate = Colors.Transparent;
        var tween = CreateTween().SetIgnoreTimeScale(true);
        tween.TweenProperty(this, "modulate", Colors.White, 0.24);
        // 由原有 GetItem 通知按实际增量播放生命和探索体力提示。
        tween.TweenInterval(2);
        tween.TweenCallback(Callable.From(PlayerManager.Instance.RestInSafeHouse));
        tween.TweenInterval(1.5);
        tween.TweenProperty(this, "modulate:a", 0f, 0.32);
        tween.TweenCallback(Callable.From(() =>
        {
            Hide();
            QueueFree();
            finished();
        }));
    }

    public override void _Input(InputEvent input)
    {
        if (Visible) GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        elapsed += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("080f1ded"));
        float unit = Mathf.Min(Size.X / 360, Size.Y / 480);
        var center = Size / 2;
        var scale = Vector2.One * unit;
        DrawSetTransform(center, 0, scale);
        for (int i = 14; i > 0; i--)
            DrawCircle(Vector2.Zero, i * 14, new Color("5576990b"));
        DrawSetTransform(center + Vector2.Down * 124 * unit, 0, scale * new Vector2(1, 0.22f));
        DrawCircle(Vector2.Zero, 152, new Color("101820"));
        DrawCircle(new Vector2(-34, 24), 96, new Color("080c13"));
        DrawSetTransform(center, 0, scale);
        // 保持原门框的显示尺寸，贴图分辨率不影响布局。
        var doorSize = new Vector2(171.649f, 278);
        DrawTextureRect(door, new Rect2(new Vector2(8 - doorSize.X / 2, 112 - doorSize.Y), doorSize), false);

        // 凳脚、横撑和木板，坐标原点为凳面中央。
        var seat = center + new Vector2(-44, 85) * unit;
        DrawSetTransform(seat, 0, scale);
        foreach (int x in new[] { -65, 54 })
        {
            DrawRect(new Rect2(x, 0, 12, 53), new Color("100e15"));
            DrawRect(new Rect2(x + 2, 1, 8, 49), new Color("67412f"));
            DrawRect(new Rect2(x + 2, 8, 2, 40), new Color("a07148"));
        }
        DrawRect(new Rect2(-55, 29, 110, 8), new Color("402c25"));
        DrawRect(new Rect2(-55, 29, 110, 2), new Color("906342"));
        DrawRect(new Rect2(-76, -6, 152, 17), new Color("110e15"));
        DrawRect(new Rect2(-74, -4, 148, 13), new Color("8d5234"));
        DrawRect(new Rect2(-74, -4, 148, 6), new Color("d59b5e"));
        DrawRect(new Rect2(-73, 1, 146, 2), new Color("f1bd77"));
        DrawRect(new Rect2(-41, -4, 82, 10), new Color("462e24"));

        // 两张坐姿素材共用膝盖位置，呼吸时手和腿留在凳面上。
        DrawTextureRectRegion(legs, new Rect2(-42, -4, 84, 58), new Rect2(14, 111, 65, 57));
        float breath = Mathf.Sin(elapsed * 3.4f);
        float settle = Mathf.SmoothStep(0.12f, 0.82f, elapsed);
        var bodyScale = scale * new Vector2(1, 1.04f - 0.045f * settle + 0.015f * breath);
        DrawSetTransform(seat, 0, bodyScale);
        DrawTextureRectRegion(hero, new Rect2(-46, -110, 92, 110), new Rect2(0, 0, 92, 110));
        if (elapsed > 0.2f)
        {
            foreach (int x in new[] { -11, 4 })
            {
                DrawRect(new Rect2(x, -69, 8, 8), new Color("ffc28e"));
                DrawRect(new Rect2(x, -65, 8, 1), new Color("422924"));
                DrawRect(new Rect2(x + 1, -64, 6, 1), new Color("291b1c"));
            }
        }
        DrawSetTransform(seat, 0, scale);
        for (int i = 0; i < 3; i++)
        {
            float phase = (elapsed - 0.4f - i * 0.54f) / 1.62f;
            if (phase < 0) continue;
            phase %= 1;
            var pos = new Vector2(-36 - 32 * phase, -94 - 54 * phase);
            DrawString(ThemeDB.FallbackFont, pos, "Z", fontSize: 10 + (int)(phase * 10),
                modulate: new Color(0.85f, 0.98f, 1, Mathf.Sin(phase * Mathf.Pi)));
        }
    }
}
