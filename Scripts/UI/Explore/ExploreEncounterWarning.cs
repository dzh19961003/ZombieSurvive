using System;
using Godot;
using MyProject;

public partial class ExploreEncounterWarning : Control
{
    internal const string ScenePath = "res://UI/Explore/ExploreEncounterWarning.tscn";

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();

    internal void Play(Enemy enemy, Texture2D backdrop, Action completed)
    {
        var background = GetNode<TextureRect>("Backdrop");
        if (backdrop != null) background.Texture = backdrop;
        var portrait = GetNode<TextureRect>("Portrait");
        portrait.Texture = BattleEnemyArt.Pose(enemy, "_attack") ?? BattleEnemyArt.Pose(enemy)
            ?? GD.Load<Texture2D>(BattleEnemyArt.Directory + "battle_main_zombie_placeholder.png");
        // 兼容旧全身图，保留头顶位置，把多余的高度放到横幅下方。
        float height = portrait.Size.X * portrait.Texture.GetHeight() / portrait.Texture.GetWidth();
        portrait.Size = new Vector2(portrait.Size.X, height);

        var info = GetNode<Control>("Info");
        info.GetNode<Label>("EnemyName").Text = BattleEnemyArt.DisplayName(enemy);
        var skulls = info.GetNode<HBoxContainer>("Skulls");
        int level = BattleEnemyArt.ThreatLevel(enemy);
        info.GetNode<Control>("Threat").Visible = level > 0;
        for (int i = 0; i < level; i++)
            skulls.AddChild(BattleEnemyArt.CreateSkull());

        var band = GetNode<TextureRect>("Band");
        var impact = (ShaderMaterial)GetNode<ColorRect>("Impact").Material;
        var curtain = GetNode<ColorRect>("Curtain");

        // 下沿始终压在信息区后面，前扑时不会露出膝盖处的裁口。
        portrait.PivotOffset = new Vector2(portrait.Size.X * 0.5f, GetNode<Control>("Footer").Position.Y - portrait.Position.Y);
        background.PivotOffset = background.Size * 0.5f;
        portrait.Scale = Vector2.One * 0.76f;
        portrait.Modulate = new Color(0.35f, 0.36f, 0.42f, 0);
        var bandEnd = band.Position;
        band.Position += new Vector2(band.Size.X, -band.Size.Y / 3f);
        info.Modulate = new Color(1, 1, 1, 0);
        var animation = CreateTween().SetIgnoreTimeScale(true).SetParallel();
        animation.TweenProperty(background, "scale", Vector2.One * 1.09f, 1.5);
        animation.TweenProperty(portrait, "modulate", Colors.White, 0.18);
        animation.TweenProperty(portrait, "scale", Vector2.One * 1.035f, 0.29)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(portrait, "scale", Vector2.One, 0.15)
            .From(Vector2.One * 1.035f).SetDelay(0.29).SetTrans(Tween.TransitionType.Sine);
        animation.TweenProperty(portrait, "scale", Vector2.One * 1.032f, 1.06)
            .From(Vector2.One).SetDelay(0.44);
        animation.TweenProperty(band, "position", bandEnd, 0.25).SetDelay(0.10)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(info, "modulate:a", 1f, 0.16).SetDelay(0.31);
        animation.TweenProperty(impact, "shader_parameter/elapsed", 1.5f, 1.5);
        animation.TweenProperty(curtain, "color:a", 1f, 0.14).SetDelay(1.36);
        animation.Chain().TweenCallback(Callable.From(() =>
        {
            QueueFree();
            completed();
        }));
    }
}
