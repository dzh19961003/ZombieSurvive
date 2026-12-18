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
    private readonly List<Sprite2D> _rainShadows = new();
    private Train _train;
    private Workstation _workstation;
    private Tent _tent;
    private Plant _plant;
    private RooftopAmbience _rooftopAmbience;
    private Sprite2D _clothes;
    private Transform2D _clothesTransform;
    private AnimationPlayer _clothesWind;
    private Node2D _heroActivities;
    private readonly Dictionary<HeroActivity, Node2D> _heroAnimations = new();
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
        _plant = GetNodeOrNull<Plant>("Plant");
        _rooftopAmbience = GetNodeOrNull<RooftopAmbience>("RooftopAmbience");
        CreateRainShadows();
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
        RefreshEnvironment();
    }

    private void RefreshEnvironment()
    {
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
        var game = GameManager.Instance;
        bool exploring = game?.ExplorationBattle != null;
        bool daytime = game?.CurrentTimePeriod < GameManager.MaxTimePeriod;
        bool audible = IsVisibleInTree() && _startMenu?.Visible != true
            && !exploring && (daytime || game?.IsRaining == true);
        bool playGuitar = audible && daytime && _guitarToday && !_departing;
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
        foreach (var shadow in _rainShadows)
            shadow.Visible = isRaining;
        _rooftopAmbience?.SetEnvironmentMode(isNight, isRaining);
    }

    private void CreateRainShadows()
    {
        var texture = new GradientTexture2D
        {
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
            Gradient = new Gradient
            {
                Offsets = new[] { 0f, 0.52f, 0.82f, 1f },
                Colors = new[]
                {
                    new Color(0f, 0f, 0f, 0.70f),
                    new Color(0f, 0f, 0f, 0.48f),
                    new Color(0f, 0f, 0f, 0.17f),
                    Colors.Transparent
                }
            }
        };

        // 中心和尺寸以贴图画布为基准，设施升级后跟随贴图重新计算。
        AddRainShadow("Warehouse/Warehouse", texture, new(0.41f, 0.92f), new(0.86f, 0.21f));
        AddRainShadow("Warehouse/Warehouse", texture, new(0.84f, 0.89f), new(0.30f, 0.19f), secondary: true);
        AddRainShadow("Door/Door", texture, new(0.50f, 0.88f), new(0.84f, 0.13f));
        AddRainShadow("Radio/Table", texture, new(0.46f, 0.89f), new(0.80f, 0.26f));
        AddRainShadow("Tent/Tent", texture, new(0.50f, 0.88f), new(1.01f, 0.23f));
        AddRainShadow("Train/Train", texture, new(0.51f, 0.87f), new(0.98f, 0.22f));
        AddRainShadow("Workstation/Workstation", texture, new(0.50f, 0.85f), new(0.99f, 0.23f));
        AddRainShadow("Workstation/Workstation", texture, new(0.45f, 0.94f), new(0.36f, 0.14f), secondary: true);
        AddRainShadow("Plant/Plant", texture, new(0.47f, 0.87f), new(1.04f, 0.27f));
        AddRainShadow("Plant/Plant2", texture, new(0.47f, 0.87f), new(1.04f, 0.27f));
    }

    private void AddRainShadow(string path, Texture2D texture, Vector2 center, Vector2 size, bool secondary = false)
    {
        var furniture = GetNode<Sprite2D>(path);
        var shadow = new Sprite2D
        {
            Name = secondary ? "RainShadowSecondary" : "RainShadow",
            Texture = texture,
            TextureFilter = TextureFilterEnum.Linear,
            SelfModulate = new Color(1f, 1f, 1f, secondary ? 0.83f : 1f),
            ShowBehindParent = true,
            Visible = false
        };
        furniture.AddChild(shadow);
        _rainShadows.Add(shadow);

        void FitToFurniture()
        {
            var rect = furniture.GetRect();
            shadow.Position = rect.Position + rect.Size * center;
            shadow.Scale = rect.Size * size / texture.GetSize();
        }

        furniture.TextureChanged += FitToFurniture;
        FitToFurniture();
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
