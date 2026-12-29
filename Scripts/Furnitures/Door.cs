using Godot;

public partial class Door : Area2D
{
    private Control _curtain;
    private AudioStreamPlayer _doorSound;
    private AudioStreamPlayer _footsteps;
    private AudioStream _openSound;
    private AudioStream _closeSound;

    public override void _Ready()
    {
        SetProcessInput(false);
        _openSound = GD.Load<AudioStream>("res://Assets/sound/explore_door_open.wav");
        _closeSound = GD.Load<AudioStream>("res://Assets/sound/explore_door_close.wav");
        _doorSound = new AudioStreamPlayer { Name = "DoorSound", Bus = "Effects", VolumeDb = -5f };
        AddChild(_doorSound);
        _footsteps = new AudioStreamPlayer
        {
            Name = "Footsteps",
            Stream = GD.Load<AudioStream>("res://Assets/sound/explore_room_footsteps.wav"),
            Bus = "Effects",
            PitchScale = 1.2f,
            VolumeDb = -4f
        };
        AddChild(_footsteps);
        InputEvent += OnMousePressed;
    }

    public override void _Input(InputEvent input) => GetViewport().SetInputAsHandled();

    private void OnMousePressed(Node viewport, InputEvent input, long shapeIdx)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            OpenDoor();
    }

    public void OpenDoor()
    {
        if (_curtain != null || UIManager.Instance.IsSceneClickBlocked()
            || TaskManager.Instance?.BlockFacilityUntilFirstMeal() == true) return;
        var game = GameManager.Instance;
        if (game.CurrentTimePeriod != GameManager.MaxTimePeriod)
        {
            var tips = (CommonTips)UIManager.Instance.ShowUI(Paths.ExploreDeparture);
            string current = game.CurrentTimePeriodName;
            string next = game.GetTimePeriodName(game.CurrentTimePeriod + 1);
            tips.SpawnTips("外出探索", $"现在出发，时间将从{current}推进到{next}。");
            tips.GetNode<Label>("%Before").Text = current;
            tips.GetNode<Label>("%After").Text = next;
            tips.OnConfirm = Depart;
            // 背包按钮：打开出门装物品界面（仓库+背包组合）
            tips.SetBagBtnVisible(true);
            tips.OnBag = () =>
            {
                UIManager.Instance.CreateUI("res://UI/Explore/Warehouse2UI.tscn");
            };
        }
        else
        {
            CommonTips tips = UIManager.Instance.ShowCommonTips("探索提示", "已经晚上了，外面非常危险，明天白天再探索吧");
            tips.EnableButtonFeedback();
            // 用 = 赋值（覆盖），不要用 += 累加，避免重复连接信号报错
            tips.OnConfirm = () =>
            {
                UIManager.Instance.HideUI("res://UI/CommonTips.tscn");
            };
        }
    }

    private void Depart() => PlayTransition(false);
    internal void ReturnToBase() => PlayTransition(true);

    private void PlayTransition(bool returning)
    {
        var ui = UIManager.Instance;
        if (_curtain != null || (!returning && ui.IsSceneClickBlocked())) return;

        // 透明阶段也要挡住设施点击、相机拖动和键盘确认。
        _curtain = ui.CreateUI(Paths.DepartureTransition);
        var title = returning ? null : TransitionCaption.Add(
            _curtain, "外出中", TransitionCaption.Icon.Departure, visible: false);
        if (title != null)
            title.Modulate = new Color(1, 1, 1, 0);
        SetProcessInput(true);
        var rooftop = GetParent<Base>();
        rooftop.SetDeparting(true);
        var animation = GetNode<StairwellDeparture>("Door/Departure");
        var camera = rooftop.GetNode<Camera2D>("Camera2D");
        var originalPosition = camera.GlobalPosition;
        var originalZoom = camera.Zoom;
        var center = camera.GetScreenCenterPosition();
        var focus = animation.GlobalPosition + Vector2.Up * 76;

        void PlayDoorSound(AudioStream sound)
        {
            _doorSound.Stream = sound;
            _doorSound.Play();
        }

        bool started = false;
        void Animate(float progress)
        {
            if (!started && progress >= 0.02f)
            {
                started = true;
                PlayDoorSound(returning ? _closeSound : _openSound);
                _footsteps.Play();
            }
            animation.SetProgress(progress, returning);
            float push = returning ? 1 : Mathf.SmoothStep(0, 0.64f, progress);
            camera.Zoom = originalZoom * (1 + 0.4f * push);
            camera.GlobalPosition = center.Lerp(focus, push);
        }

        void RestoreBase()
        {
            // 黑幕完全遮住楼顶后才复位镜头和关门。
            PlayDoorSound(returning ? _openSound : _closeSound);
            animation.Hide();
            camera.Zoom = originalZoom;
            camera.GlobalPosition = originalPosition;
            rooftop.SetDeparting(false);
        }

        ExploreMap map = null;
        void EnterMap()
        {
            RestoreBase();
            map = ui.ShowUI(Paths.ExploreMap) as ExploreMap;
            if (map == null) return;
            map.PrepareEntrance();
            ui.HideUI(Paths.MainUI);
            GameManager.Instance.BeginExplorationBattleSession();
            GameManager.Instance.AdvanceTime();
        }

        var sequence = CreateTween().SetIgnoreTimeScale(true);
        if (returning)
        {
            var game = GameManager.Instance;
            while (game.CurrentTimePeriod < GameManager.MaxTimePeriod)
                game.AdvanceTime();
            game.EndExplorationBattleSession();
            // 等基地延迟刷新完夜间贴图再揭开地图，避免闪过白天的门。
            sequence.TweenInterval(0.06);
            sequence.TweenCallback(Callable.From(() =>
            {
                Animate(0);
                animation.Show();
                ui.HideUI(Paths.ExploreMap);
                ui.ShowUI(Paths.MainUI);
            }));
            sequence.TweenInterval(0.16);
            sequence.TweenMethod(Callable.From<float>(Animate), 0f, 1f, 1.18);
            sequence.TweenInterval(0.25);
            sequence.TweenProperty(_curtain, "modulate:a", 1f, 0.18);
            sequence.TweenCallback(Callable.From(RestoreBase));
            sequence.TweenInterval(0.15);
            sequence.TweenProperty(_curtain, "modulate:a", 0f, 0.32);
            sequence.TweenCallback(Callable.From(FinishDeparture));
            sequence.TweenCallback(Callable.From(ui.ShowNightSummary));
            return;
        }

        Animate(0);
        animation.Show();
        sequence.TweenMethod(Callable.From<float>(Animate), 0f, 1f, 1.0);
        sequence.TweenProperty(_curtain, "modulate:a", 1f, 0.18);
        sequence.TweenCallback(Callable.From(title.Show));
        sequence.TweenProperty(title, "modulate:a", 1f, 0.12);
        sequence.TweenInterval(0.06);
        sequence.TweenCallback(Callable.From(EnterMap));
        sequence.TweenInterval(0.62);
        sequence.TweenProperty(title, "modulate:a", 0f, 0.12);
        sequence.TweenCallback(Callable.From(() => map?.PlayEntrance()));
        sequence.TweenProperty(_curtain, "modulate:a", 0f, 0.34);
        sequence.TweenCallback(Callable.From(FinishDeparture));
    }

    private void FinishDeparture()
    {
        SetProcessInput(false);
        if (IsInstanceValid(_curtain)) _curtain.QueueFree();
        _curtain = null;
    }

    public override void _ExitTree() => FinishDeparture();
}
