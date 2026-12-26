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
    private Action _revealPickups;
    private HeroRepairAnimation _repairHero;
    private HarvestAnimation _harvest;

    internal enum WorkbenchAction { Make, Cook, Decompose }
    internal enum UpgradeTarget { Workstation, Plant, Train, Tent }

    private sealed record Display(
        string Building, Vector2 EquipmentPosition, float EquipmentScale,
        string AnimationScene, string SpriteName, Vector2 HeroPosition, int FirstFrame);

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();


    internal void PlayWorkbench(WorkbenchAction action, Action revealPickups)
    {
        var (title, sound) = action switch
        {
            WorkbenchAction.Make => ("制作中", "MakeSound"),
            WorkbenchAction.Cook => ("做饭中", "CookSound"),
            WorkbenchAction.Decompose => ("拆解中", "DecomposeSound"),
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        Play(HeroActivity.Workbench, title, completed: null, revealPickups: revealPickups);
        GetNode<AudioStreamPlayer>(sound).Play();
    }

    internal void Play(HeroActivity activity, string title, Action completed, Action revealPickups = null)
    {
        bool readingInRain = activity == HeroActivity.Reading && GameManager.Instance?.IsRainyDaytime == true;
        var tentPosition = new Vector2(298, 160);
        const float tentScale = 0.60f;
        var display = activity switch
        {
            HeroActivity.Workbench => new Display("workstation", new(294, 156), 1.02f,
                "Workbench/hero_workbench", "Pose", new(356, 267), 1),
            HeroActivity.Watering => new Display("plant", new(274, 176), 0.90f,
                "Watering/hero_watering", "Pose", new(479, 251), 1),
            HeroActivity.Running => new Display("train", new(298, 163), 1.02f,
                "Treadmill/hero_treadmill", "Runner", Vector2.Zero, 0),
            HeroActivity.Dumbbell => new Display("train", new(298, 163), 1.02f,
                "Dumbbell/hero_dumbbell", "Pose", new(369, 279), 1),
            HeroActivity.Reading when readingInRain => new Display("tent", tentPosition, tentScale,
                "Reading/hero_reading", "ReadingSprite", tentPosition + Tent.RainSeatOffset * tentScale, 1),
            HeroActivity.Reading => new Display("train", new(298, 163), 1.02f,
                "Reading/hero_reading", "ReadingSprite", new(468, 275), 1),
            _ => throw new ArgumentOutOfRangeException(nameof(activity)),
        };

        var stage = GetNode<Control>("Overlay/Frame/Stage");
        int level = activity switch
        {
            HeroActivity.Workbench => 3,
            HeroActivity.Reading when readingInRain => Tent.TextureLevel,
            _ => 2,
        };
        AddEquipment(stage, display.Building, level,
            display.EquipmentPosition, display.EquipmentScale, readingInRain);

        var hero = GD.Load<PackedScene>($"{HeroDirectory}{display.AnimationScene}.tscn").Instantiate<Node2D>();
        hero.Position = display.HeroPosition;
        hero.Scale = Vector2.One * (readingInRain ? tentScale : activity == HeroActivity.Workbench ? 1.2f : 1.0f);
        stage.AddChild(hero);
        hero.Show();
        var sprite = hero.GetNode<AnimatedSprite2D>(display.SpriteName);
        PlayActionFrames(sprite, display.FirstFrame);

        _revealPickups = revealPickups;
        Begin(title, completed);
        var sound = activity switch
        {
            HeroActivity.Watering => "WateringSound",
            HeroActivity.Dumbbell => "DumbbellSound",
            HeroActivity.Running => "RunningSound",
            HeroActivity.Reading => "ReadingSound",
            _ => null,
        };
        if (sound != null)
            GetNode<AudioStreamPlayer>(sound).Play();
    }

    internal void PlayHarvest(Texture2D plant, Texture2D produce, int count)
    {
        _harvest = new HarvestAnimation();
        GetNode<Control>("Overlay/Frame/Stage").AddChild(_harvest);
        _harvest.Setup(plant, produce, count);
        Begin("收获中", completed: null);
        GetNode<AudioStreamPlayer>("HarvestSound").Play();
    }

    internal void PlayUpgrade(UpgradeTarget target, Action completed, bool isRepair)
    {
        var (building, equipmentPosition, equipmentScale, heroPosition) = target switch
        {
            UpgradeTarget.Workstation => ("workstation", new Vector2(272, 204), 0.65f, new Vector2(414, 271)),
            UpgradeTarget.Plant => ("plant", new Vector2(258, 244), 0.72f, new Vector2(420, 271)),
            UpgradeTarget.Tent => ("tent", new Vector2(265, 158), 0.6f, new Vector2(432, 261)),
            UpgradeTarget.Train => ("train", new Vector2(266, 191), 0.68f, new Vector2(415, 271)),
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };
        var stage = GetNode<Control>("Overlay/Frame/Stage");
        AddEquipment(stage, building, 1, equipmentPosition, equipmentScale);
        _repairHero = GD.Load<PackedScene>($"{HeroDirectory}Repair/hero_repair.tscn")
            .Instantiate<HeroRepairAnimation>();
        _repairHero.Position = heroPosition;
        if (target == UpgradeTarget.Tent)
            _repairHero.Scale = Vector2.One * 0.82f;
        stage.AddChild(_repairHero);
        Begin(isRepair ? "修复中..." : "升级中...", completed);
        GetNode<AudioStreamPlayer>("ConstructionSound").Play();
    }

    private static void AddEquipment(Control stage, string building, int level, Vector2 position, float scale,
        bool rainyTent = false)
    {
        string path = building switch
        {
            "workstation" when level == 3 => "res://Assets/Images/Base/Rain/workspace_3.png",
            "tent" => $"res://Assets/Images/Base/{(rainyTent ? "Rain/" : "")}tent_{level}.png",
            _ => $"{PreviewDirectory}{building}/preview_level_{level}.png",
        };
        stage.AddChild(new Sprite2D
        {
            Name = "Train", // The treadmill character follows this sibling's belt anchor.
            Texture = GD.Load<Texture2D>(path),
            Position = position,
            Scale = Vector2.One * scale,
        });
    }

    private void Begin(string title, Action completed)
    {
        GetNode<Label>("Overlay/Frame/Heading").Text = title;
        _fill = GetNode<TextureRect>("Overlay/Frame/Meter/Fill");
        _completed = completed;
        _startedAt = Stopwatch.GetTimestamp();
    }

    public override void _Process(double delta)
    {
        if (_fill == null) return;

        double elapsed = Stopwatch.GetElapsedTime(_startedAt).TotalSeconds;
        float progress = (float)Math.Min(elapsed / Duration, 1.0);
        _repairHero?.SetProgress(progress);
        _harvest?.SetProgress(progress);
        _fill.Size = new Vector2(MeterWidth * progress, _fill.Size.Y);
        if (progress >= 0.5f)
            RevealPickups();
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
        // The items were already credited before the animation started.
        RevealPickups();
        _completed = null;
        Hide();
        SetProcess(false);
        SetProcessInput(false);
        QueueFree();
    }

    private void RevealPickups()
    {
        var reveal = _revealPickups;
        _revealPickups = null;
        reveal?.Invoke();
    }
}
