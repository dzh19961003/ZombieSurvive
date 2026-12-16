using System;
using Godot;

public partial class ExploreEncounterWarning : Control
{
    internal const string ScenePath = "res://UI/Explore/ExploreEncounterWarning.tscn";

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();

    internal void Play(Texture2D backdrop, Action completed)
    {
        var background = GetNode<TextureRect>("Backdrop");
        if (backdrop != null) background.Texture = backdrop;
        var band = GetNode<Control>("Band");
        var headline = band.GetNode<Label>("Headline");
        var portrait = GetNode<TextureRect>("Portrait");
        var enemyName = GetNode<Label>("EnemyName");
        var difficulty = GetNode<Control>("Difficulty");
        var curtain = GetNode<ColorRect>("Curtain");

        Vector2 bandEnd = band.Position;
        Vector2 portraitEnd = portrait.Position;
        band.Position += new Vector2(1600, -500);
        portrait.Position += new Vector2(0, 44);
        headline.Modulate = portrait.Modulate = enemyName.Modulate = difficulty.Modulate =
            new Color(1, 1, 1, 0);

        var animation = CreateTween().SetIgnoreTimeScale(true).SetParallel();
        animation.TweenProperty(band, "position", bandEnd, 0.36)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(headline, "modulate:a", 1f, 0.14).SetDelay(0.20);
        animation.TweenProperty(portrait, "modulate:a", 1f, 0.46).SetDelay(0.17);
        animation.TweenProperty(portrait, "position", portraitEnd, 0.46).SetDelay(0.17)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(enemyName, "modulate:a", 1f, 0.19).SetDelay(0.52);
        animation.TweenProperty(difficulty, "modulate:a", 1f, 0.18).SetDelay(0.64);
        animation.Chain().TweenInterval(0.54);
        animation.Chain().TweenProperty(curtain, "color:a", 1f, 0.16);
        animation.Chain().TweenCallback(Callable.From(() =>
        {
            QueueFree();
            completed();
        }));
    }
}
