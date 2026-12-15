using Godot;
using System.Collections.Generic;
using HeroActivity = GameManager.HeroActivity;

public partial class Base : Node2D
{
    private class TextureSwap
    {
        public Sprite2D Sprite;
        public string DayFile;
        public string NightFile;
    }

    private readonly List<TextureSwap> _staticSwaps = new();
    private Train _train;
    private Workstation _workstation;
    private Tent _tent;
    private Plant _plant;
    private Node2D _heroActivities;
    private readonly Dictionary<HeroActivity, Node2D> _heroAnimations = new();
    private Node2D _activeHeroAnimation;
    private bool _departing;
    private AudioStreamPlayer _dayAmbience;
    private AudioStreamPlayer _morningGuitar;
    private AudioStreamPlayer _previewTheme;
    private bool _guitarToday;
    private Control _startMenu;
    private Tween _ambienceFade;
    private bool _dayAudible;

    private const string TexDir = "res://Assets/Images/Base/";

    public override void _Ready()
    {
        // 注册需要昼夜切换的静态精灵（节点路径, 白天贴图, 夜间贴图）
        RegisterStaticSwap("Bg", "bg_expanded.png", "night_bg_expanded.png");
        RegisterStaticSwap("Door/Door", "door.png", "night_door.png");
        RegisterStaticSwap("Warehouse/Warehouse", "warehouse.png", "night_warehouse.png");
        RegisterStaticSwap("Radio/Table", "radio_table.png", "night_radio_table.png");
        RegisterStaticSwap("Clothes", "clothes.png", "night_clothes.png");
        RegisterStaticSwap("Clothes2", "clothes_2.png", "night_clothes_2.png");
        _train = GetNodeOrNull<Train>("Train");
        _workstation = GetNodeOrNull<Workstation>("Workstation");
        _tent = GetNodeOrNull<Tent>("Tent");
        _plant = GetNodeOrNull<Plant>("Plant");
        _heroActivities = GetNodeOrNull<Node2D>("HeroActivities");
        _morningGuitar = GetNode<AudioStreamPlayer>("MorningGuitar");
        RegisterHeroAnimation(HeroActivity.Sick, "HeroActivities/HeroSick");
        RegisterHeroAnimation(HeroActivity.Resting, "HeroActivities/HeroResting");
        RegisterHeroAnimation(HeroActivity.Lookout, "HeroActivities/HeroLookout");
        RegisterHeroAnimation(HeroActivity.Guitar, "HeroActivities/HeroGuitar");
        RegisterHeroAnimation(HeroActivity.Watering, "HeroActivities/HeroWatering");
        RegisterHeroAnimation(HeroActivity.Workbench, "HeroActivities/HeroWorkbench");
        RegisterHeroAnimation(HeroActivity.Reading, "HeroActivities/HeroReading");
        RegisterHeroAnimation(HeroActivity.Running, "Train/HeroTreadmill");
        RegisterHeroAnimation(HeroActivity.Dumbbell, "HeroActivities/HeroDumbbell");
        RegisterHeroAnimation(HeroActivity.NightReading, "Tent/HeroNightReading");

        CallDeferred(nameof(DeferredInit));
    }

    private void DeferredInit()
    {
        if (GameManager.Instance == null)
        {
            GD.PrintErr("[Base] GameManager 未就绪，无法初始化昼夜贴图");
            return;
        }
        RefreshAllTextures();
        _dayAmbience = new AudioStreamPlayer
        {
            Name = "DayAmbience",
            Bus = "Ambience",
            Stream = GD.Load<AudioStream>("res://Assets/sound/day_grove.mp3"),
            VolumeDb = -60f
        };
        AddChild(_dayAmbience);
        _startMenu = UIManager.Instance?.StartMenuPanel;
        if (_startMenu != null) _startMenu.VisibilityChanged += UpdateRooftopAudio;
        VisibilityChanged += UpdateRooftopAudio;
        UpdateRooftopAudio();
        GameManager.Instance.TimeChanged += OnTimeChanged;
        GameManager.Instance.MorningGuitarStarted += StartMorningGuitar;
        GameManager.Instance.HeroActivityChanged += ShowHeroAnimation;
        ShowHeroAnimation(GameManager.Instance.CurrentHeroActivity);
    }

    public override void _ExitTree()
    {
        if (_dayAmbience != null)
        {
            VisibilityChanged -= UpdateRooftopAudio;
            if (IsInstanceValid(_startMenu)) _startMenu.VisibilityChanged -= UpdateRooftopAudio;
            EndMenuPreview();
            _morningGuitar.Stop();
            _ambienceFade?.Kill();
            _dayAmbience.Stop();
            _dayAmbience.Stream = null;
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.TimeChanged -= OnTimeChanged;
            GameManager.Instance.MorningGuitarStarted -= StartMorningGuitar;
            GameManager.Instance.HeroActivityChanged -= ShowHeroAnimation;
        }
    }

    private void RegisterHeroAnimation(HeroActivity activity, string path)
    {
        if (GetNodeOrNull<Node2D>(path) is not { } animation) return;
        animation.Hide();
        animation.ProcessMode = ProcessModeEnum.Disabled;
        _heroAnimations.Add(activity, animation);
    }

    internal void SetDeparting(bool departing)
    {
        _departing = departing;
        if (departing)
        {
            _guitarToday = false;
            _morningGuitar.Stop();
        }
        ShowHeroAnimation(GameManager.Instance.CurrentHeroActivity);
    }

    private void ShowHeroAnimation(HeroActivity activity)
    {
        // 跑步和夜读分别挂在跑步机和帐篷上，也要与出门动作互斥。
        _heroAnimations.TryGetValue(_departing ? HeroActivity.None : activity, out var nextAnimation);
        if (_activeHeroAnimation == nextAnimation) return;
        if (_activeHeroAnimation != null)
        {
            _activeHeroAnimation.Hide();
            _activeHeroAnimation.ProcessMode = ProcessModeEnum.Disabled;
        }

        _activeHeroAnimation = nextAnimation;
        if (_activeHeroAnimation != null)
        {
            _activeHeroAnimation.ProcessMode = ProcessModeEnum.Inherit;
            _activeHeroAnimation.Show();
        }
    }

    private void OnTimeChanged(int period, int day)
    {
        // 跨天和读档后，等起床结算完成再由 GameManager 判定当天是否弹琴。
        if (period == 0 || period == GameManager.MaxTimePeriod || GameManager.Instance.ExplorationBattle != null)
            _guitarToday = false;
        UpdateRooftopAudio();
        CallDeferred(nameof(RefreshAllTextures));
    }

    private void StartMorningGuitar()
    {
        // 当天曲目独立于当前动作，浇水、制作等只切换角色动画。
        _guitarToday = true;
        UpdateRooftopAudio();
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (!OS.IsDebugBuild() || input is not InputEventKey
            { Keycode: Key.F1, ShiftPressed: true, Pressed: true, Echo: false }) return;

        if (_startMenu?.Visible == true)
        {
            if (_previewTheme != null)
                EndMenuPreview();
            else
            {
                _previewTheme = _startMenu.GetNode<AudioStreamPlayer>("MenuTheme");
                _previewTheme.StreamPaused = true;
                _morningGuitar.Play();
            }
        }
        else if (_dayAudible && !_departing)
        {
            _guitarToday = !_guitarToday;
            UpdateRooftopAudio();
        }
        else return;

        GetViewport().SetInputAsHandled();
    }

    private void EndMenuPreview()
    {
        if (_previewTheme == null) return;
        _morningGuitar.Stop();
        if (IsInstanceValid(_previewTheme)) _previewTheme.StreamPaused = false;
        _previewTheme = null;
    }

    private void UpdateRooftopAudio()
    {
        EndMenuPreview();
        var game = GameManager.Instance;
        bool exploring = game?.ExplorationBattle != null;
        bool audible = IsVisibleInTree() && _startMenu?.Visible != true
            && !exploring && game?.CurrentTimePeriod < GameManager.MaxTimePeriod;
        bool playGuitar = audible && _guitarToday && !_departing;
        if (playGuitar && !_morningGuitar.Playing) _morningGuitar.Play();
        if (!playGuitar && _morningGuitar.Playing) _morningGuitar.Stop();

        if (audible == _dayAudible) return;
        _dayAudible = audible;
        _ambienceFade?.Kill();
        if (exploring)
        {
            _dayAmbience.Stop();
            _dayAmbience.VolumeLinear = 0.001f;
            return;
        }
        // 睡觉会在同一帧经过夜晚和清晨，旧音轨可能还没淡出完。
        if (audible) _dayAmbience.Play(0f);
        _ambienceFade = CreateTween();
        _ambienceFade.TweenProperty(_dayAmbience, "volume_linear", audible ? 0.55f : 0.001f, 1.2);
        if (!audible) _ambienceFade.TweenCallback(Callable.From(_dayAmbience.Stop));
    }

    private void RefreshAllTextures()
    {
        bool isNight = GameManager.Instance?.CurrentTimePeriod == 3;
        if (_heroActivities != null)
            _heroActivities.Modulate = isNight ? new Color(0.55f, 0.67f, 0.91f) : Colors.White;

        // 静态精灵直接切换贴图
        foreach (var swap in _staticSwaps)
        {
            if (swap.Sprite == null) continue;
            string file = isNight ? swap.NightFile : swap.DayFile;
            var tex = GD.Load<Texture2D>(TexDir + file);
            if (tex != null)
                swap.Sprite.Texture = tex;
        }

        // 动态建筑（有等级的）让它们自己刷新（内部会判断昼夜）
        _train?.RefreshTexture();
        _workstation?.RefreshTexture();
        _tent?.RefreshTexture();
        _plant?.RefreshTexture();
    }

    private void RegisterStaticSwap(string nodePath, string dayFile, string nightFile)
    {
        var sprite = GetNodeOrNull<Sprite2D>(nodePath);
        if (sprite == null)
        {
            GD.PrintErr($"[Base] 未找到节点: {nodePath}");
            return;
        }
        _staticSwaps.Add(new TextureSwap
        {
            Sprite = sprite,
            DayFile = dayFile,
            NightFile = nightFile
        });
    }
}
