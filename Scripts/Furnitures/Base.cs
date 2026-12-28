using Godot;
using MyProject;
using System.Collections.Generic;
using System.Linq;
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
    private RooftopSpeechBubble _speechBubble;
    private Timer _speechAutoTimer;
    private TaskManager _taskManager;
    private int _unlockHintCursor;
    private int _upgradeHintCursor;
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
    private bool? _debugGuitar;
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

        if (GD.Load<PackedScene>(Paths.RooftopSpeechBubble)?.Instantiate<RooftopSpeechBubble>() is { } bubble)
        {
            _speechBubble = bubble;
            AddChild(_speechBubble);
        }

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
        if (_radio != null) _radio.ChannelSelected += RefreshMusicPlayback;
        GameManager.Instance.HeroActivityChanged += OnHeroActivityChanged;
        ShowHeroAnimation(GameManager.Instance.CurrentHeroActivity);

        _speechAutoTimer = new Timer
        {
            Name = "SpeechAutoTimer",
            WaitTime = Consts.RooftopBubbleAutoTriggerIntervalSeconds,
            OneShot = false
        };
        AddChild(_speechAutoTimer);
        _speechAutoTimer.Timeout += OnSpeechAutoCheck;
        _speechAutoTimer.Start();

        _taskManager = TaskManager.Instance;
        if (_taskManager != null)
        {
            _taskManager.RadioTutorialChanged += RefreshRadioTutorialSpeech;
            RefreshRadioTutorialSpeech();
        }
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_taskManager))
            _taskManager.RadioTutorialChanged -= RefreshRadioTutorialSpeech;
        if (IsInstanceValid(_radio)) _radio.ChannelSelected -= RefreshMusicPlayback;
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
            GameManager.Instance.HeroActivityChanged -= OnHeroActivityChanged;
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
        if (departing)
        {
            _debugGuitar = null;
            _speechBubble?.HideImmediately();
        }
        RefreshMusicPlayback();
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
            RefreshRadioTutorialSpeech();
        }
        else
        {
            _speechBubble?.HideImmediately();
        }
    }

    public void ShowHeroSpeech(string text)
    {
        if (_speechBubble == null || _activeHeroAnimation == null || !_activeHeroAnimation.IsVisibleInTree())
            return;
        _speechBubble.SpeakAbove(_activeHeroAnimation, text);
    }

    private void OnSpeechAutoCheck()
    {
        if (!CanAutoSpeak() || _speechBubble.IsActive) return;

        if (_taskManager?.ActiveRadioDialogue != null)
        {
            RefreshRadioTutorialSpeech();
            return;
        }

        string line = EvaluateAutoDialogue();
        if (!string.IsNullOrEmpty(line))
            _speechBubble.SpeakAbove(_activeHeroAnimation, line);
    }

    private bool CanAutoSpeak() =>
        _speechBubble != null && _activeHeroAnimation?.IsVisibleInTree() == true
        && IsVisibleInTree() && !_departing && _startMenu?.Visible != true
        && GameManager.Instance is { ExplorationBattle: null }
        && UIManager.Instance?.IsSceneClickBlocked() != true;

    private void RefreshRadioTutorialSpeech()
    {
        if (_taskManager?.ActiveRadioDialogue is { } line)
        {
            if (CanAutoSpeak()) _speechBubble.SpeakAbove(_activeHeroAnimation, line, repeat: true);
        }
        else if (_speechBubble?.IsRepeating == true)
        {
            _speechBubble.HideImmediately();
        }
    }

    private string EvaluateAutoDialogue()
    {
        var player = PlayerManager.Instance;
        var config = ConfigManager.Instance;
        if (player == null || config == null) return null;

        foreach (var rule in Consts.RooftopAutoDialogues.OrderBy(r => r.Priority))
        {
            switch (rule.Id)
            {
                case Consts.RooftopDialogueIdHungry:
                    if (player.Hunger == 1)
                        return rule.TextTemplate;
                    break;

                case Consts.RooftopDialogueIdFurnitureUnlock:
                {
                    var unlockable = GetUnlockableFurnitureNames(player, config);
                    if (unlockable.Count > 0)
                    {
                        string target = unlockable[_unlockHintCursor++ % unlockable.Count];
                        return string.Format(rule.TextTemplate, target);
                    }
                    break;
                }

                case Consts.RooftopDialogueIdFurnitureUpgrade:
                {
                    var upgradeable = GetUpgradeableFurnitureNames(player, config);
                    if (upgradeable.Count > 0)
                    {
                        string target = upgradeable[_upgradeHintCursor++ % upgradeable.Count];
                        return string.Format(rule.TextTemplate, target);
                    }
                    break;
                }
            }
        }

        return null;
    }

    private static List<string> GetUnlockableFurnitureNames(PlayerManager player, ConfigManager config)
    {
        var names = new List<string>();

        if (PlantManager.Instance is { PlantLevel: 1, PlantUnlocked: false }
            && config.roofPlantsDic != null && config.roofPlantsDic.TryGetValue(1, out var plantCfg)
            && MeetsRequirements(player, plantCfg.ItemID, plantCfg.ItemNum))
            names.Add("种植区");

        if (player.TrainLevel == 1 && !player.TrainUnlocked
            && config.roofTrainDic != null && config.roofTrainDic.TryGetValue(1, out var trainCfg)
            && MeetsRequirements(player, trainCfg.ItemID, trainCfg.ItemNum))
            names.Add("自律区");

        if (player.WorkStationLevel == 1 && !player.WorkstationUnlocked
            && config.roofWorkstationDic != null && config.roofWorkstationDic.TryGetValue(1, out var wsCfg)
            && MeetsRequirements(player, wsCfg.ItemID, wsCfg.ItemNum))
            names.Add("工作台");

        return names;
    }

    private static List<string> GetUpgradeableFurnitureNames(PlayerManager player, ConfigManager config)
    {
        var names = new List<string>();

        if (PlantManager.Instance is { PlantUnlocked: true } pm
            && config.roofPlantsDic != null && config.roofPlantsDic.TryGetValue(pm.PlantLevel + 1, out var plantCfg)
            && MeetsRequirements(player, plantCfg.ItemID, plantCfg.ItemNum))
            names.Add("种植区");

        if (player.TrainUnlocked
            && config.roofTrainDic != null && config.roofTrainDic.TryGetValue(player.TrainLevel + 1, out var trainCfg)
            && MeetsRequirements(player, trainCfg.ItemID, trainCfg.ItemNum))
            names.Add("自律区");

        if (player.WorkstationUnlocked
            && config.roofWorkstationDic != null && config.roofWorkstationDic.TryGetValue(player.WorkStationLevel + 1, out var wsCfg)
            && MeetsRequirements(player, wsCfg.ItemID, wsCfg.ItemNum))
            names.Add("工作台");

        var nextTent = config.roofTentList?.Find(t => t.Level == player.TentLevel + 1);
        if (nextTent != null && MeetsRequirements(player, nextTent.ItemID, nextTent.ItemNum))
            names.Add("帐篷");

        return names;
    }

    private static bool MeetsRequirements(PlayerManager player, List<int> itemIds, List<int> itemNums)
    {
        if (itemIds == null || itemNums == null || itemIds.Count == 0) return false;
        for (int i = 0; i < itemIds.Count; i++)
        {
            int id = itemIds[i];
            int need = i < itemNums.Count ? itemNums[i] : 0;
            if (id == 0 || need <= 0) continue;

            int have = id < 10000
                ? player.GetItemCount(id)
                : id switch
                {
                    10001 => (int)player.Hp,
                    10002 => (int)player.MaxHp,
                    10003 => player.Strength,
                    10004 => player.Agility,
                    10005 => player.Intelligence,
                    10015 => player.BaseStamina,
                    10016 => player.ExploreStamina,
                    _ => 0
                };
            if (have < need) return false;
        }
        return true;
    }

    private void OnTimeChanged(int period, int day)
    {
        // 跨天和读档后，等起床结算完成再由 GameManager 判定当天是否弹琴。
        if (period == 0 || period == GameManager.MaxTimePeriod || GameManager.Instance.ExplorationBattle != null)
            _debugGuitar = null;
        RefreshEnvironment();
        if (GameManager.Instance.IsMorningHeroActivityPending)
            CallDeferred(nameof(RefreshMusicPlayback));
    }

    private void RefreshEnvironment()
    {
        UpdateRooftopAudio();
        RefreshHeroAnimation();
        CallDeferred(nameof(RefreshAllTextures));
    }

    private void OnHeroActivityChanged(HeroActivity activity)
    {
        _debugGuitar = null;
        ShowHeroAnimation(activity);
        RefreshMusicPlayback();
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
            _debugGuitar = !_morningGuitar.Playing;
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
        RefreshMusicPlayback();
        var game = GameManager.Instance;
        bool exploring = game?.ExplorationBattle != null;
        bool daytime = game?.CurrentTimePeriod < GameManager.MaxTimePeriod;
        bool audible = IsVisibleInTree() && _startMenu?.Visible != true
            && !exploring && (daytime || game?.IsRaining == true);
        if (!IsVisibleInTree() || _startMenu?.Visible == true || exploring)
            _speechBubble?.HideImmediately();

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
        float targetVolume = (desiredStream == _rainAmbienceStream) ? 0.65f : 0.1f;
        _ambienceFade.TweenProperty(_dayAmbience, "volume_linear", audible ? targetVolume : 0.001f, 1.2);
        if (!audible) _ambienceFade.TweenCallback(Callable.From(_dayAmbience.Stop));
    }

    private void RefreshMusicPlayback()
    {
        var game = GameManager.Instance;
        bool daytime = IsVisibleInTree() && _startMenu?.Visible != true
            && game is { CurrentTimePeriod: < GameManager.MaxTimePeriod, IsMorningHeroActivityPending: false };
        bool atBase = daytime && !_departing && game.ExplorationBattle == null;
        bool allowDayMusic = daytime && !game.RadioOverridesDayMusic;
        bool playGuitar = atBase && allowDayMusic && !game.IsRaining
            && (_debugGuitar ?? game.CurrentHeroActivity == HeroActivity.Guitar);

        if (!playGuitar && _previewTheme == null && _morningGuitar.Playing) _morningGuitar.Stop();
        UIManager.Instance?.SetDayMusicAllowed(allowDayMusic, playGuitar);
        _radio?.SetMusicAllowed(atBase && !playGuitar);
        if (playGuitar && !_morningGuitar.Playing) _morningGuitar.Play();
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
