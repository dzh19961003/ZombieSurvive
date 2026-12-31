using Godot;
using MyProject;
using System;

// 以背包原图的像素坐标绘制，包盖和包身在搭扣上方分开。
public partial class LuckyBagReveal : Control
{
    private Texture2D bag, icon;
    private Color light;
    private float time;
    private const float FlightStart = 0.86f;
    private const float FlightDuration = 0.56f;

    internal void Play(int id, Action finished)
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        bag = GD.Load<Texture2D>("res://Assets/Images/UI/Explore/Strategy/Cards/backpack.png");
        icon = UIManager.GetMaterialIcon(id);
        light = ConfigManager.Instance.itemDic[id].Rarity == 4 ? new("ffbc32") : new("b46aff");
        var unzip = new AudioStreamPlayer
        {
            Stream = GD.Load<AudioStream>("res://Assets/sound/backpack_unzip.wav"),
            Bus = "Effects"
        };
        AddChild(unzip);
        var tween = CreateTween().SetIgnoreTimeScale(true);
        const float duration = FlightStart + FlightDuration + 1f;
        tween.TweenMethod(Callable.From<float>(t => { time = t; QueueRedraw(); }), 0f, duration, duration);
        tween.Parallel().TweenCallback(Callable.From(() => unzip.Play())).SetDelay(0.26);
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

    public override void _Draw()
    {
        float enter = Mathf.SmoothStep(0, 0.32f, time);
        float open = Mathf.SmoothStep(0.32f, 0.75f, time);
        float flare = Mathf.SmoothStep(0.49f, 0.83f, time);
        float fly = Mathf.Clamp((time - FlightStart) / FlightDuration, 0, 1);
        float rise = 1 - Mathf.Pow(1 - fly, 3);
        float fade = Mathf.SmoothStep(0, 0.85f, fly);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.025f, 0.018f, 0.06f, 0.76f * enter));

        var center = Size / 2;
        float unit = Mathf.Min(Size.X / 540, Size.Y / 720);
        var scale = Vector2.One * unit * (0.45f + 0.55f * enter + 0.09f * Mathf.Sin(enter * Mathf.Pi));
        var origin = center + Vector2.Down * unit * (35 * (1 - enter) + 24 * fade);
        var tint = new Color(1, 1, 1, enter * (1 - fade));
        var size = bag.GetSize();
        float seam = size.Y * 0.52f;
        var hinge = new Vector2(-size.X * 0.29f, 0);
        var lid = new Rect2(0, 0, size.X, seam);
        DrawSetTransform(origin + hinge * scale, -open * 0.65f, scale * new Vector2(1, 1 - open * 0.32f));
        DrawTextureRectRegion(bag, new Rect2(new Vector2(-size.X / 2, -seam) - hinge, lid.Size), lid, tint);
        DrawSetTransform(origin, 0, scale);
        if (open > 0)
        {
            DrawSetTransform(origin, 0, scale * new Vector2(1, 0.26f * open));
            DrawCircle(Vector2.Zero, 75, new Color(light, open * tint.A), antialiased: true);
            DrawSetTransform(origin, 0, scale);
        }
        var body = new Rect2(0, seam, size.X, size.Y - seam);
        DrawTextureRectRegion(bag, new Rect2(new Vector2(-size.X / 2, 0), body.Size), body, tint);
        if (flare <= 0) return;

        var focus = center + Vector2.Up * (85 * rise * unit);
        DrawSetTransform(focus, 0, Vector2.One * unit);
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.Tau / 16 + time * 0.28f;
            var ray = Vector2.Up.Rotated(angle) * (i % 2 == 0 ? 185 : 128) * flare;
            DrawPolygon(new[] { Vector2.Zero, ray.Rotated(-0.09f), ray.Rotated(0.09f) },
                new[] { new Color(light, 0.65f * flare), new Color(light, 0), new Color(light, 0) });
        }
        for (int i = 24; i > 0; i--)
            DrawCircle(Vector2.Zero, i * 5 * flare, new Color(light, 0.065f * flare));
        DrawCircle(Vector2.Zero, 36 * flare, new Color(1, 0.96f, 0.86f, flare * (1 - rise)), antialiased: true);
        for (int i = 0; i < 14; i++)
        {
            float phase = (time * 0.64f + i * 0.37f) % 1;
            var p = Vector2.Up.Rotated(i * 2.4f) * (58 + phase * 110) * flare;
            float radius = 5 * Mathf.Sin(Mathf.Pi * phase);
            var color = new Color(light.Lightened(0.55f), flare);
            DrawLine(p + Vector2.Up * radius, p + Vector2.Down * radius, color, 1.5f, true);
            DrawLine(p + Vector2.Left * radius, p + Vector2.Right * radius, color, 1.5f, true);
        }
        if (icon == null || fly <= 0) return;
        var dimensions = icon.GetSize();
        dimensions *= 108 * (1 + 0.5f * Mathf.SmoothStep(0, 1, fly)) / Mathf.Max(dimensions.X, dimensions.Y);
        DrawTextureRect(icon, new Rect2(-dimensions / 2, dimensions), false,
            new Color(1, 1, 1, Mathf.SmoothStep(0, 0.65f, fly)));
    }
}
