using Godot;
using System;
using HeroActivity = GameManager.HeroActivity;

public partial class FurnitureActivityPopup : CanvasLayer
{
    private const double Duration = 2.0;
    private const string HeroDirectory = "res://Assets/Animations/Characters/Hero/";
    private const string BaseDirectory = "res://Assets/Images/Base/";
    private const string PreviewDirectory = "res://Assets/Images/UI/building/";
    private Control _overlay;
    private Control _content;
    private Node2D _stage;
    private ProgressBar _meter;
    private Action _completed;
    private Action _revealPickups;
    private Action<float> _animate;
    private Tween _timeline;

    internal enum WorkbenchAction { Make, Cook, Decompose }
    internal enum UpgradeTarget { Workstation, Plant, Train, Tent }

    public override void _Ready()
    {
        _overlay = GetNode<Control>("Overlay");
        _content = _overlay.GetNode<Control>("Content");
        _stage = _content.GetNode<Node2D>("Stage");
        _meter = _content.GetNode<ProgressBar>("Meter");
        _stage.Draw += DrawGround;
        _overlay.Resized += FitContent;
        FitContent();
    }

    private void FitContent()
    {
        _content.Scale = Vector2.One * Mathf.Min(_overlay.Size.X / 1080f, _overlay.Size.Y / 1120f);
    }

    private void DrawGround()
    {
        for (int i = 20; i > 0; i--)
            _stage.DrawCircle(Vector2.Zero, i * 10, new Color("6486a308"));
        _stage.DrawSetTransform(new Vector2(0, 92), 0, new Vector2(1, 0.21f));
        _stage.DrawCircle(Vector2.Zero, 163, new Color("11202e"));
        _stage.DrawCircle(Vector2.Zero, 131, new Color("09111c"));
    }

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();

    internal void PlayWorkbench(WorkbenchAction action, Action revealPickups)
    {
        _revealPickups = revealPickups;
        switch (action)
        {
            case WorkbenchAction.Make:
                Equipment(BaseDirectory + "workspace_2.png", new(-39, -7), .73f);
                Hammer(new(96, 105), atWorkbench: true);
                Begin("制作中", "MakeSound");
                break;
            case WorkbenchAction.Cook:
                Equipment(BaseDirectory + "Rain/workspace_3.png", new(0, -10), .78f);
                WorkAtBench(new(35, 111));
                AddSteam();
                Begin("做饭中", "CookSound");
                break;
            case WorkbenchAction.Decompose:
                Equipment(BaseDirectory + "workspace_2.png", new(0, -10), .78f);
                WorkAtBench(new(-48, 110), mirrored: true);
                AddWrench();
                Begin("拆解中", "DecomposeSound");
                break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private void WorkAtBench(Vector2 feet, bool mirrored = false)
    {
        var sprite = Hero("Workbench/hero_workbench", "Pose", feet, 1.05f);
        var hero = sprite.GetParent<Node2D>();
        if (mirrored) hero.Scale *= new Vector2(-1, 1);
        _animate = t =>
        {
            float phase = (t * 3) % 1;
            sprite.Frame = phase switch { < .16f => 0, < .4f => 1, < .74f => 2, _ => 3 };
            hero.Rotation = (mirrored ? -1 : 1) * .035f * Mathf.Sin(Mathf.Pi * phase);
        };
    }

    private void AddWrench()
    {
        // 扳手钳口固定在台钳上，柄端随手腕往复。
        var wrench = new Node2D { Position = new Vector2(-99, -23) };
        _stage.AddChild(wrench);
        wrench.Draw += () =>
        {
            wrench.DrawLine(Vector2.Zero, new Vector2(31, 0), new Color("201d20"), 7);
            wrench.DrawLine(Vector2.Zero, new Vector2(31, 0), new Color("a7b2b9"), 4);
            wrench.DrawArc(Vector2.Zero, 6, -2.25f, 2.25f, 9, new Color("282731"), 7);
            wrench.DrawArc(Vector2.Zero, 6, -2.25f, 2.25f, 9, new Color("b6c3cb"), 4);
        };
        _animate += t => wrench.Rotation = .58f + .24f * Mathf.Cos(t * 6 * Mathf.Pi);
    }

    private void AddSteam()
    {
        var steam = new Node2D { Position = new Vector2(83, -61) };
        _stage.AddChild(steam);
        steam.Draw += () =>
        {
            for (int i = 0; i < 5; i++)
            {
                float age = ((float)_meter.Value * 2 + i * .2f) % 1;
                var point = new Vector2((i % 3 - 1) * 8 + 5 * Mathf.Sin(6 * age + i) - 25 * age, -76 * age);
                steam.DrawCircle(point, 3 + age * 9, new Color(1, .94f, .8f, .55f * Mathf.Sin(age * Mathf.Pi)));
            }
        };
        _animate += _ => steam.QueueRedraw();
    }

    internal void Play(HeroActivity activity, string title, Action completed)
    {
        switch (activity)
        {
            case HeroActivity.Watering:
                Equipment(PreviewDirectory + "plant/preview_level_2.png", new(-43, 36), .62f);
                var watering = Hero("Watering/hero_watering", "Pose", new(109, 112), 1.12f);
                _animate = t =>
                {
                    float pour = Mathf.Clamp((t - .16f) / .66f, 0, 1);
                    watering.SetFrameAndProgress(t switch { < .16f => 1, < .82f => 2, < .96f => 3, _ => 0 }, pour);
                };
                Begin(title, "WateringSound", completed);
                break;
            case HeroActivity.Running:
                Equipment(PreviewDirectory + "train/preview_level_2.png", new(0, -7), .86f);
                // 跑步机脚点由 hero_treadmill 根据同级 Train 的跑带位置计算。
                var runner = Hero("Treadmill/hero_treadmill", "Runner", Vector2.Zero, 1);
                _animate = t =>
                {
                    runner.Frame = (int)(t * 20) % 4;
                    runner.Position = new Vector2(-38, -181 - 3 * Mathf.Abs(Mathf.Sin(t * 10 * Mathf.Pi)));
                };
                Begin(title, "RunningSound", completed);
                break;
            case HeroActivity.Dumbbell:
                Equipment(PreviewDirectory + "train/preview_level_2.png", new(0, -14), .77f);
                var curl = Hero("Dumbbell/hero_dumbbell", "Pose", new(13, 113), 1.13f);
                _animate = t => curl.Frame = (t * 2 % 1) switch
                    { < .12f => 0, < .32f => 1, < .62f => 2, < .86f => 3, _ => 0 };
                Begin(title, "DumbbellSound", completed);
                break;
            case HeroActivity.Reading:
                bool rain = GameManager.Instance?.IsRainyDaytime == true;
                if (rain)
                    Equipment(BaseDirectory + $"Rain/tent_{Tent.TextureLevel}.png", new(0, -19), .49f);
                else
                    Equipment(PreviewDirectory + "train/preview_level_2.png", new(0, -20), .74f);
                var book = Hero("Reading/hero_reading", "ReadingSprite",
                    rain ? new(0, 87) : new(0, 100), rain ? .52f : .92f);
                _animate = t => book.Frame = t switch
                    { < .32f => 0, < .46f => 1, < .57f => 2, < .7f => 3, _ => 0 };
                Begin(title, "ReadingSound", completed);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(activity));
        }
    }

    internal void PlayHarvest(Texture2D plant, Texture2D produce, int count)
    {
        Equipment(PreviewDirectory + "plant/preview_level_1.png", new(-48, 58), .62f);
        var harvest = new HarvestAnimation { Position = new(-24, 48), Scale = Vector2.One * .65f };
        _stage.AddChild(harvest);
        harvest.Setup(plant, produce, count);
        var hero = RepairHero(new(86, 109));
        hero.EquipShovel(GD.Load<Texture2D>(PreviewDirectory + "plant/plant-shovel.png"));
        _animate = t =>
        {
            harvest.SetProgress(t);
            hero.Dig(t, harvest.DigDepth);
        };
        Begin("收获中", "HarvestSound");
    }

    internal void PlayUpgrade(UpgradeTarget target, Action completed, bool isRepair)
    {
        var (path, position, scale) = target switch
        {
            UpgradeTarget.Workstation => (PreviewDirectory + "workstation/preview_level_1.png", new Vector2(-45, 1), .68f),
            UpgradeTarget.Plant => (PreviewDirectory + "plant/preview_level_1.png", new Vector2(-48, 47), .64f),
            UpgradeTarget.Tent => (BaseDirectory + "tent_1.png", new Vector2(-37, -6), .47f),
            UpgradeTarget.Train => (PreviewDirectory + "train/preview_level_1.png", new Vector2(-43, -3), .68f),
            _ => throw new ArgumentOutOfRangeException(nameof(target)),
        };
        Equipment(path, position, scale);
        if (target == UpgradeTarget.Tent)
            Hammer(new(88, 99), atWorkbench: false, heroScale: .50f);
        else
            Hammer(new(100, 106), target == UpgradeTarget.Workstation);
        Begin(isRepair ? "修复中..." : "升级中...", "ConstructionSound", completed);
    }

    private void Hammer(Vector2 feet, bool atWorkbench, float heroScale = 1.1f)
    {
        var hero = RepairHero(feet, heroScale);
        hero.AtWorkbench = atWorkbench;
        _animate = hero.SetProgress;
    }

    private HeroRepairAnimation RepairHero(Vector2 feet, float scale = 1.1f)
    {
        var hero = GD.Load<PackedScene>(HeroDirectory + "Repair/hero_repair.tscn").Instantiate<HeroRepairAnimation>();
        hero.Position = feet;
        hero.Scale = Vector2.One * scale;
        _stage.AddChild(hero);
        return hero;
    }

    private void Equipment(string path, Vector2 position, float scale)
    {
        _stage.AddChild(new Sprite2D
        {
            Name = "Train", Texture = GD.Load<Texture2D>(path),
            Position = position, Scale = Vector2.One * scale,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear
        });
    }

    private AnimatedSprite2D Hero(string scene, string node, Vector2 feet, float scale)
    {
        var hero = GD.Load<PackedScene>($"{HeroDirectory}{scene}.tscn").Instantiate<Node2D>();
        hero.Position = feet;
        hero.Scale = Vector2.One * scale;
        _stage.AddChild(hero);
        hero.Show();
        var sprite = hero.GetNode<AnimatedSprite2D>(node);
        sprite.Pause();
        return sprite;
    }

    private void Begin(string title, string sound, Action completed = null)
    {
        _content.GetNode<Label>("Heading").Text = title;
        _completed = completed;
        GetNode<AudioStreamPlayer>(sound).Play();
        _timeline = CreateTween().SetIgnoreTimeScale(true);
        _timeline.TweenMethod(Callable.From<float>(Advance), 0f, 1f, Duration);
        _timeline.TweenCallback(Callable.From(() =>
        {
            var callback = _completed;
            Cancel();
            callback?.Invoke();
        }));
        Advance(0);
    }

    private void Advance(float t)
    {
        _overlay.Modulate = new Color(1, 1, 1, Mathf.SmoothStep(0, .075f, t) * (1 - Mathf.SmoothStep(.94f, 1, t)));
        _meter.Value = t;
        _animate(t);
        if (t >= .5f) RevealPickups();
    }

    internal void Cancel()
    {
        _timeline?.Kill();
        RevealPickups();
        _completed = null;
        Hide();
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
