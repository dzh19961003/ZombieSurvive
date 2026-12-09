using Godot;
using System;
using System.Diagnostics;
using HeroActivity = GameManager.HeroActivity;

public partial class FurnitureActivityPopup : CanvasLayer
{
    private const double Duration = 2.0;
    private const float MeterWidth = 558.0f;
    private const string PreviewDirectory = "res://Assets/Images/UI/building/";
    private const string HeroDirectory = "res://Assets/Animations/Characters/Hero/";
    private TextureRect _fill;
    private long _startedAt;
    private Action _completed;

    private sealed record Display(
        string Building, Vector2 EquipmentPosition, float EquipmentScale,
        string AnimationScene, string SpriteName, Vector2 HeroPosition, int FirstFrame);

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();

    internal void Play(HeroActivity activity, string title, Action completed)
    {
        var display = activity switch
        {
            HeroActivity.Workbench => new Display("workstation", new(294, 158), 0.9953f,
                "Workbench/hero_workbench", "Pose", new(356, 267), 1),
            HeroActivity.Watering => new Display("plant", new(274, 176), 0.90f,
                "Watering/hero_watering", "Pose", new(479, 251), 1),
            HeroActivity.Running => new Display("train", new(298, 163), 1.02f,
                "Treadmill/hero_treadmill", "Runner", Vector2.Zero, 0),
            HeroActivity.Dumbbell => new Display("train", new(298, 163), 1.02f,
                "Dumbbell/hero_dumbbell", "Pose", new(369, 279), 1),
            HeroActivity.Reading => new Display("train", new(298, 163), 1.02f,
                "Reading/hero_reading", "ReadingSprite", new(468, 275), 1),
            _ => throw new ArgumentOutOfRangeException(nameof(activity)),
        };

        GetNode<Label>("Overlay/Frame/Heading").Text = title;
        var stage = GetNode<Control>("Overlay/Frame/Stage");
        stage.AddChild(new Sprite2D
        {
            Name = "Train", // The treadmill animation follows this sibling's belt anchor.
            Texture = GD.Load<Texture2D>($"{PreviewDirectory}{display.Building}/preview_level_2.png"),
            Position = display.EquipmentPosition,
            Scale = Vector2.One * display.EquipmentScale,
        });

        var hero = GD.Load<PackedScene>($"{HeroDirectory}{display.AnimationScene}.tscn").Instantiate<Node2D>();
        hero.Position = display.HeroPosition;
        hero.Scale = Vector2.One * (activity == HeroActivity.Workbench ? 1.2f : 1.0f);
        stage.AddChild(hero);
        hero.Show();
        var sprite = hero.GetNode<AnimatedSprite2D>(display.SpriteName);
        PlayActionFrames(sprite, display.FirstFrame);

        _fill = GetNode<TextureRect>("Overlay/Frame/Meter/Fill");
        _completed = completed;
        _startedAt = Stopwatch.GetTimestamp();
    }

    public override void _Process(double delta)
    {
        if (_fill == null) return;

        double elapsed = Stopwatch.GetElapsedTime(_startedAt).TotalSeconds;
        float progress = (float)Math.Min(elapsed / Duration, 1.0);
        _fill.Size = new Vector2(MeterWidth * progress, _fill.Size.Y);
        if (progress < 1.0f) return;

        var completed = _completed;
        Cancel();
        completed?.Invoke();
    }

    private static void PlayActionFrames(AnimatedSprite2D sprite, int firstFrame)
    {
        var animation = sprite.Animation;
        var frames = sprite.SpriteFrames;
        double actionLength = 0;
        for (int frame = firstFrame; frame < frames.GetFrameCount(animation); frame++)
            actionLength += frames.GetFrameDuration(animation, frame);

        // Skip the idle lead-in and match the animation to the progress bar duration.
        sprite.SpeedScale = (float)(actionLength / frames.GetAnimationSpeed(animation) / Duration);
        sprite.Play(animation);
        sprite.SetFrameAndProgress(firstFrame, 0);
    }

    internal void Cancel()
    {
        _completed = null;
        Hide();
        SetProcess(false);
        SetProcessInput(false);
        QueueFree();
    }
}
