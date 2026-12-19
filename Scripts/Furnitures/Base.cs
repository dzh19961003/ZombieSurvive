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
        public string RainFile;
        public string NightRainFile;
    }

    private readonly List<TextureSwap> _staticSwaps = new();
    private Node2D _dayRainShadows;
    private Node2D _nightRainShadows;
    private Train _train;
    private Workstation _workstation;
    private Tent _tent;
    private Radio _radio;
    private Sprite2D _tentSprite;
    private Plant _plant;
    private RooftopAmbience _rooftopAmbience;
    private Sprite2D _clothes;
    private Transform2D _clothesTransform;
    private AnimationPlayer _clothesWind;
    private Node2D _heroActivities;
    private readonly Dictionary<HeroActivity, (Node2D Node, Vector2 Position)> _heroAnimations = new();
    private Node2D _activeHeroAnimation;
    private bool _departing;
    private AudioStreamPlayer _dayAmbience;
    private AudioStream _sunnyAmbienceStream;
    private AudioStreamMP3 _rainAmbienceStream;
    private AudioStreamPlayer _thunder;
    private Timer _thunderDelay;
    private Timer _lightningDelay;
    private const double LightningLeadSeconds = 1.0;
    private AudioStreamPlayer _morningGuitar;
    private AudioStreamPlayer _previewTheme;
    private bool _guitarToday;
    private Control _startMenu;
    private Tween _ambienceFade;
    private bool _dayAudible;

    private const string TexDir = "res://Assets/Images/Base/";
    private const string RainFurnitureDir = "Rain/";

    internal static string FurnitureTexturePrefix
    {
        get
        {
            var game = GameManager.Instance;
            string folder = game?.IsRaining == true ? RainFurnitureDir : "";
            string prefix = game?.CurrentTimePeriod == GameManager.MaxTimePeriod ? "night_" : "";
            return TexDir + folder + prefix;
        }
    }

    public override void _Ready()
    {
        // 只有提供雨天贴图的精灵才在下雨时替换白天贴图。
        RegisterStaticSwap("Bg", "bg_expanded.png", "night_bg_expanded.png",
            "rain_bg_expanded.png", "night_rain_bg_expanded.png");
        RegisterStaticSwap("Door/Door", "door.png", "night_door.png", "Rain/door.png", "Rain/night_door.png");
        RegisterStaticSwap("Warehouse/Warehouse", "warehouse.png", "night_warehouse.png", "Rain/warehouse.png", "Rain/night_warehouse.png");
        RegisterStaticSwap("Radio/Table", "radio_table.png", "night_radio_table.png", "Rain/radio_table.png", "Rain/night_radio_table.png");
        RegisterStaticSwap("Clothes", "clothes.png", "night_clothes.png", "Rain/clothes_2.png", "Rain/night_clothes_2.png");
        RegisterStaticSwap("Clothes2", "clothes_2.png", "night_clothes_2.png", "Rain/clothes_2.png", "Rain/night_clothes_2.png");
        _clothes = GetNode<Sprite2D>("Clothes");
        _clothesTransform = _clothes.Transform;
        _clothesWind = _clothes.GetNode<AnimationPlayer>("WindAnimation");
        _train = GetNodeOrNull<Train>("Train");
        _workstation = GetNodeOrNull<Workstation>("Workstation");
        _tent = GetNodeOrNull<Tent>("Tent");
        _radio = GetNodeOrNull<Radio>("Radio");
        _plant = GetNodeOrNull<Plant>("Plant");
        _rooftopAmbience = GetNodeOrNull<RooftopAmbience>("RooftopAmbience");
        _dayRainShadows = GetNode<Node2D>("RainShadows/Day");
        _nightRainShadows = GetNode<Node2D>("RainShadows/Night");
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
        _tentSprite = GetNode<Sprite2D>("Tent/Tent");
        _tentSprite.TextureChanged += RefreshHeroAnimation;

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
        _sunnyAmbienceStream = GD.Load<AudioStream>("res://Assets/sound/day_grove.mp3");
        _rainAmbienceStream = GD.Load<AudioStreamMP3>("res://Assets/sound/rain_ambience.mp3");
        if (_rainAmbienceStream != null)
            _rainAmbienceStream.Loop = true;

        _dayAmbience = new AudioStreamPlayer
        {
            Name = "DayAmbience",
            Bus = "Ambience",
            Stream = GameManager.Instance.IsRainyDay ? _rainAmbienceStream : _sunnyAmbienceStream,
            VolumeDb = -60f
        };
        AddChild(_dayAmbience);
        _thunder = new AudioStreamPlayer
        {
            Name = "Thunder",
            Bus = "Ambience",
            Stream = GD.Load<AudioStreamMP3>("res://Assets/sound/thunder.mp3")
        };
        AddChild(_thunder);
        _thunderDelay = new Timer { Name = "ThunderDelay", OneShot = true };
        AddChild(_thunderDelay);
        _thunderDelay.Timeout += () => _thunder.Play();
        _thunder.Finished += () => ScheduleThunder(10.0);
        _lightningDelay = new Timer { Name = "LightningDelay", OneShot = true };
        AddChild(_lightningDelay);
        _lightningDelay.Timeout += () => UIManager.Instance?.MainHud?.PlayLightningFlash();

        _startMenu = UIManager.Instance?.StartMenuPanel;
        if (_startMenu != null) _startMenu.VisibilityChanged += UpdateRooftopAudio;
        VisibilityChanged += UpdateRooftopAudio;
        UpdateRooftopAudio();
        GameManager.Instance.TimeChanged += OnTimeChanged;
        GameManager.Instance.WeatherChanged += RefreshEnvironment;
        GameManager.Instance.MorningGuitarStarted += StartMorningGuitar;
        if (_radio != null) _radio.MusicSelectedManually += OnRadioMusicSelected;
        GameManager.Instance.HeroActivityChanged += ShowHeroAnimation;
        ShowHeroAnimation(GameManager.Instance.CurrentHeroActivity);
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_radio)) _radio.MusicSelectedManually -= OnRadioMusicSelected;
        if (_dayAmbience != null)
        {
            VisibilityChanged -= UpdateRooftopAudio;
            if (IsInstanceValid(_startMenu)) _startMenu.VisibilityChanged -= UpdateRooftopAudio;
            EndMenuPreview();
            _morningGuitar.Stop();
            _ambienceFade?.Kill();
            _dayAmbience.Stop();
            _dayAmbience.Stream = null;
            StopThunder();
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.TimeChanged -= OnTimeChanged;
            GameManager.Instance.WeatherChanged -= RefreshEnvironment;
            GameManager.Instance.MorningGuitarStarted -= StartMorningGuitar;
            GameManager.Instance.HeroActivityChanged -= ShowHeroAnimation;
        }
    }

    private void RegisterHeroAnimation(HeroActivity activity, string path)
    {
        if (GetNodeOrNull<Node2D>(path) is not { } animation) return;
        animation.Hide();
        animation.ProcessMode = ProcessModeEnum.Disabled;
        _heroAnimations.Add(activity, (animation, animation.Position));
    }

    internal void SetDeparting(bool departing)
    {
        _departing = departing;
        RefreshRadioPlayback();
        if (departing)
        {
            _guitarToday = false;
            _morningGuitar.Stop();
        }
        RefreshHeroAnimation();
    }

    private void RefreshHeroAnimation()
    {
        if (GameManager.Instance is { } game)
            ShowHeroAnimation(game.CurrentHeroActivity);
    }

    private void ShowHeroAnimation(HeroActivity activity)
    {
        bool rainyDaytime = GameManager.Instance?.IsRainyDaytime == true;
        if (rainyDaytime && activity is (HeroActivity.Guitar or HeroActivity.Lookout))
            activity = GameManager.GetSeatedHeroActivity();

        // 跑步和夜读分别挂在跑步机和帐篷上，也要与出门动作互斥。
        _heroAnimations.TryGetValue(_departing ? HeroActivity.None : activity, out var animation);
        var nextAnimation = animation.Node;
        if (nextAnimation != null && activity is (HeroActivity.Sick or HeroActivity.Resting or HeroActivity.Reading))
        {
            if (rainyDaytime)
                nextAnimation.GlobalPosition = _tentSprite.ToGlobal(Tent.RainSeatOffset);
            else
                nextAnimation.Position = animation.Position;
        }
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
        RefreshEnvironment();
        if (GameManager.Instance.IsMorningHeroActivityPending)
            CallDeferred(nameof(RefreshRadioPlayback));
    }

    private void RefreshEnvironment()
    {
        UpdateRooftopAudio();
        RefreshHeroAnimation();
        CallDeferred(nameof(RefreshAllTextures));
    }

    private void StartMorningGuitar()
    {
        // 当天曲目独立于当前动作，浇水、制作等只切换角色动画。
        _guitarToday = true;
        UpdateRooftopAudio();
    }

    private void OnRadioMusicSelected()
    {
        if (!_guitarToday) return;
        _guitarToday = false;
        _morningGuitar.Stop();
        RefreshRadioPlayback();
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

    private void StopThunder()
    {
        _thunderDelay.Stop();
        _lightningDelay.Stop();
        _thunder.Stop();
        if (IsInstanceValid(UIManager.Instance))
            UIManager.Instance.MainHud?.StopLightningFlash();
    }

    private void ScheduleThunder(double delay)
    {
        _lightningDelay.Start(delay - LightningLeadSeconds);
        _thunderDelay.Start(delay);
    }

    private void UpdateRooftopAudio()
    {
        EndMenuPreview();
        RefreshRadioPlayback();
        var game = GameManager.Instance;
        bool exploring = game?.ExplorationBattle != null;
        bool daytime = game?.CurrentTimePeriod < GameManager.MaxTimePeriod;
        bool audible = IsVisibleInTree() && _startMenu?.Visible != true
            && !exploring && (daytime || game?.IsRaining == true);
        bool playGuitar = audible && daytime && game?.IsRaining == false && _guitarToday && !_departing;
        if (playGuitar && !_morningGuitar.Playing) _morningGuitar.Play();
        if (!playGuitar && _morningGuitar.Playing) _morningGuitar.Stop();

        // 上午、下午切换时保留正在播放的雷声和剩余等待时间。
        if (!audible || !game.IsThunderstorm)
            StopThunder();
        else if (!_thunder.Playing && _thunderDelay.IsStopped())
            ScheduleThunder(5.0);

        AudioStream desiredStream = (game?.IsRaining == true && _rainAmbienceStream != null)
            ? _rainAmbienceStream
            : _sunnyAmbienceStream;
        bool streamChanged = audible && _dayAmbience.Stream != desiredStream;

        if (audible == _dayAudible && !streamChanged) return;
        _dayAudible = audible;
        _ambienceFade?.Kill();
        if (exploring)
        {
            _dayAmbience.Stop();
            _dayAmbience.VolumeLinear = 0.001f;
            return;
        }
        // 睡觉会在同一帧经过夜晚和清晨，旧音轨可能还没淡出完；按当天晴雨切换对应环境音。
        if (audible)
        {
            if (_dayAmbience.Stream != desiredStream)
                _dayAmbience.Stream = desiredStream;
            _dayAmbience.Play(0f);
        }
        _ambienceFade = CreateTween();
        float targetVolume = (desiredStream == _rainAmbienceStream) ? 0.65f : 0.55f;
        _ambienceFade.TweenProperty(_dayAmbience, "volume_linear", audible ? targetVolume : 0.001f, 1.2);
        if (!audible) _ambienceFade.TweenCallback(Callable.From(_dayAmbience.Stop));
    }

    private void RefreshRadioPlayback()
    {
        bool allowed = !_departing && !_guitarToday && IsVisibleInTree() && _startMenu?.Visible != true
            && GameManager.Instance is
                { ExplorationBattle: null, CurrentTimePeriod: < GameManager.MaxTimePeriod, IsMorningHeroActivityPending: false };
        _radio?.SetMusicAllowed(allowed);
    }

    private void RefreshAllTextures()
    {
        var game = GameManager.Instance;
        bool isNight = game?.CurrentTimePeriod == GameManager.MaxTimePeriod;
        bool isRaining = game?.IsRaining == true;
        if (_heroActivities != null)
            _heroActivities.Modulate = isNight ? new Color(0.55f, 0.67f, 0.91f) : Colors.White;

        // 静态精灵直接切换贴图
        foreach (var swap in _staticSwaps)
        {
            if (swap.Sprite == null) continue;
            string file = isNight ? swap.NightFile : swap.DayFile;
            if (isRaining)
                file = (isNight ? swap.NightRainFile : swap.RainFile) ?? file;
            var tex = GD.Load<Texture2D>(TexDir + file);
            if (tex != null)
                swap.Sprite.Texture = tex;
        }

        // 空架和满架的立柱间距、底座高度不同，按原图局部坐标对齐，避免切换时挪位。
        if (isRaining)
        {
            _clothesWind.Stop();
            _clothes.Transform = _clothesTransform * new Transform2D(
                0f, new Vector2(0.9565f, 0.8805f), 0f, new Vector2(-13.9f, -3.1f));
        }
        else
        {
            _clothes.Transform = _clothesTransform;
            if (!_clothesWind.IsPlaying()) _clothesWind.Play("wind");
        }

        // 按当前等级和天气刷新设施贴图。
        _train?.RefreshTexture();
        _workstation?.RefreshTexture();
        _tent?.RefreshTexture();
        _plant?.RefreshTexture();
        _dayRainShadows.Visible = isRaining && !isNight;
        _nightRainShadows.Visible = isRaining && isNight;
        _rooftopAmbience?.SetEnvironmentMode(isNight, isRaining);
    }

    private void RegisterStaticSwap(string nodePath, string dayFile, string nightFile,
        string rainFile, string nightRainFile = null)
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
            NightFile = nightFile,
            RainFile = rainFile,
            NightRainFile = nightRainFile
        });
    }
}
