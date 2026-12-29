using Godot;
using System.Threading.Tasks;

namespace MyProject;

public partial class BaseZombiePreview
{
    private static readonly Vector2 StreetFocus = new(584, 2416);
    private Vector2 _savedPosition;
    private Vector2 _savedZoom;
    private StairwellDeparture _door;
    private Node2D _effects;

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();

    internal void PrepareBreach()
    {
        if (_avatar == null) BuildPreview();
        _camera.CancelStreetPan();
        _savedPosition = _camera.GlobalPosition;
        _savedZoom = _camera.Zoom;
        _camera.Zoom = Vector2.One * 2.25f;
        _camera.GlobalPosition = StreetFocus;
        _door = GetNode<StairwellDeparture>("../Door/Door/Departure");
        GetParent<Base>().SetDeparting(true);
        UIManager.Instance.MainHud.Hide();
        CloseWarning();
        SetProcessInput(true);
        SetProcess(false);
        Show();
        _avatar.Hide();
        _effects = new Node2D { Name = "BreachEffects" };
        AddChild(_effects);
        MoveChild(_effects, 0);
        UpdateCrowd(0);
    }

    internal async Task PlayBreach()
    {
        var sequence = CreateTween().SetIgnoreTimeScale(true);
        // 从当前晴雨背景中取出楼下左半扇门，保留原图的门框和右侧玻璃。
        var bg = GetNode<Sprite2D>("../Bg");
        var entrance = new Polygon2D
        {
            Position = bg.Position + new Vector2(457, 1648) * bg.Scale,
            Scale = bg.Scale, Color = new Color("#0c0c10"),
            Polygon = [new(0, 0), new(44, 0), new(44, 42), new(0, 42)]
        };
        _effects.AddChild(entrance);
        var leaf = new Sprite2D
        {
            Texture = bg.Texture, Centered = false, RegionEnabled = true,
            RegionRect = new Rect2(457, 1648, 44, 42), RegionFilterClipEnabled = true
        };
        entrance.AddChild(leaf);
        sequence.TweenMethod(Callable.From<float>(UpdateCrowd), 0f, 1f, 2.35);
        sequence.Parallel().TweenCallback(Callable.From(() => Sound("breach_crowd", 1f)));
        sequence.Parallel().TweenProperty(leaf, "scale:x", 0.09f, 0.32).SetDelay(0.42)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        sequence.Parallel().TweenCallback(Callable.From(() => Sound("explore_door_open", 0.8f))).SetDelay(0.4);
        sequence.Parallel().TweenCallback(Callable.From(() => Sound("explore_room_footsteps", 1.1f))).SetDelay(0.65);

        var focus = _door.GlobalPosition + Vector2.Up * 48;
        sequence.TweenMethod(Callable.From<float>(t =>
        {
            _camera.GlobalPosition = StreetFocus.Lerp(focus, t);
            _camera.Zoom = Vector2.One * (2.25f + 0.3f * t - 0.66f * Mathf.Sin(Mathf.Pi * t));
        }), 0f, 1f, 1.52).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        sequence.TweenCallback(Callable.From(() =>
        {
            _door.SetBreachAngle(0);
            _door.Show();
        }));
        sequence.TweenInterval(0.22);
        Knock(sequence, focus, 0.55f, 0.65);
        Knock(sequence, focus, 0.8f, 0.51);
        Knock(sequence, focus, 1, 0.42);
        sequence.TweenCallback(Callable.From(() =>
        {
            Sound("battle_bone_break", 0.78f);
            Sound("explore_door_open", 1.4f);
            ScatterChips();
        }));
        sequence.TweenMethod(Callable.From<float>(_door.SetBreachAngle), 0f, 119f, 0.16)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        sequence.TweenMethod(Callable.From<float>(_door.SetBreachAngle), 119f, 96f, 0.21)
            .SetTrans(Tween.TransitionType.Sine);
        sequence.TweenMethod(Callable.From<float>(_door.SetBreachAngle), 96f, 103f, 0.15);

        var zombie = new ZombieIntruder { Name = "Intruder", TextureFilter = TextureFilterEnum.Nearest };
        _door.AddChild(zombie);
        zombie.Advance(0);
        sequence.TweenCallback(Callable.From(() => Sound("explore_room_footsteps", 0.82f)));
        sequence.TweenMethod(Callable.From<float>(zombie.Advance), 0f, 1f, 1.63);
        sequence.TweenInterval(0.24);
        await ToSignal(sequence, Tween.SignalName.Finished);
        SetProcessInput(false);
    }

    private void UpdateCrowd(float time)
    {
        // 中间一只先顶门，左右两只在门前汇合，错开半个身位进入暗处。
        for (int i = 0; i < _wanderers.Length; i++)
        {
            float t = Mathf.Clamp((time - (i == 1 ? 0 : i == 0 ? 0.16f : 0.32f)) / 0.68f, 0, 1);
            float enter = Mathf.SmoothStep(0.55f, 1, t);
            float step = Mathf.Sin(t * Mathf.Tau * (i == 1 ? 3 : 5));
            var walker = _wanderers[i];
            var start = NearPositions[i] + new Vector2(0, i == 1 ? 28 : 46);
            walker.Position = start.Lerp(new Vector2(578 + (i - 1) * 10, 2433),
                Mathf.SmoothStep(0, 0.64f, t)).Lerp(new Vector2(580, 2371), enter);
            walker.Scale = Vector2.One * (1 - 0.28f * enter);
            walker.Modulate = Colors.White.Lerp(new Color(0.08f, 0.08f, 0.12f, 0), enter);
            _bodies[i].FlipH = i == 2;
            _bodies[i].Rotation = 0.09f * step + (i - 1) * 0.38f * (1 - enter);
            _bodies[i].Position = new Vector2(2 * step, -2 * Mathf.Abs(step));
        }
    }

    private void Knock(Tween sequence, Vector2 focus, float strength, double seconds)
    {
        sequence.TweenCallback(Callable.From(() => Sound("battle_hit_club", 1.05f - 0.32f * strength)));
        sequence.TweenMethod(Callable.From<float>(t =>
        {
            float recoil = strength * (1 - t) * (1 - t);
            float shake = Mathf.Sin(22 * t);
            float impact = Mathf.Sin(Mathf.Pi * Mathf.Min(1, t * 3));
            _door.SetBreachAngle(recoil * (34 * impact + 5 * Mathf.Abs(shake)));
            _camera.GlobalPosition = focus + new Vector2(4 * shake, 6 * Mathf.Cos(30 * t)) * recoil;
        }), 0f, 1f, (float)seconds);
    }

    private void ScatterChips()
    {
        // 门锁崩开时，碎屑从把手沿抛物线落到门槛前。
        for (int i = 0; i < 12; i++)
        {
            var chip = new Polygon2D
            {
                Polygon = [new(-2, -1), new(3, -2), new(1, 2)],
                Color = i % 2 == 0 ? new Color("#ad9372") : new Color("#5d5042"),
                Position = _effects.ToLocal(_door.GlobalPosition + new Vector2(32, -73))
            };
            _effects.AddChild(chip);
            var origin = chip.Position;
            var velocity = new Vector2((i * 79 % 211) - 112, -45 - i * 13);
            var flight = chip.CreateTween().SetIgnoreTimeScale(true);
            flight.TweenMethod(Callable.From<float>(t =>
            {
                chip.Position = origin + velocity * t + Vector2.Down * (460 * t * t);
                chip.Rotation = t * velocity.X * 0.23f;
            }), 0f, 0.7f, 0.7);
            flight.Parallel().TweenProperty(chip, "modulate:a", 0f, 0.22).SetDelay(0.48);
        }
    }

    private void Sound(string name, float pitch)
    {
        var audio = new AudioStreamPlayer
        {
            Bus = "Effects", Stream = GD.Load<AudioStream>($"res://Assets/sound/{name}.wav"),
            PitchScale = pitch, VolumeDb = -3
        };
        _effects.AddChild(audio);
        audio.Play();
    }

    internal void EndBreach()
    {
        SetProcessInput(false);
        Hide();
        _avatar.Show();
        foreach (var walker in _wanderers)
        {
            walker.Scale = Vector2.One;
            walker.Modulate = Colors.White;
        }
        _effects.QueueFree();
        _door.GetNodeOrNull<ZombieIntruder>("Intruder")?.QueueFree();
        _door.Hide();
        _door.SetProgress(0);
        _camera.Zoom = _savedZoom;
        _camera.GlobalPosition = _savedPosition;
        GetParent<Base>().SetDeparting(false);
        UIManager.Instance.MainHud.Show();
    }
}
