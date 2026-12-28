using Godot;
using Godot.Collections;

public partial class ExploreMap : Control
{
    private const double UnfoldSeconds = 0.60;
    private const double DuskTransitionSeconds = 2.20;
    private const double DuskTransitionDelay = 0.28;
    private const double NightTransitionSeconds = 1.80;

    [Export] public Buildings[] buildings;
    [Export] public TextureButton backBtn;

    private Control _stage;
    private Panel _paperShadow;
    private TextureRect _paper;
    private ShaderMaterial _paperMaterial;
    private AudioStreamPlayer _openSound;
    private Time _clock;
    private TextureRect _clockWeatherIcon;
    private Texture2D _sunIcon;
    private MapWeatherEffects _weatherEffects;
    private BackBufferCopy _lightingCopy;
    private ColorRect _lightingOverlay;
    private ShaderMaterial _lightingMaterial;
    private BackBufferCopy _rainLightingCopy;
    private ColorRect _rainLightingOverlay;
    private ShaderMaterial _rainLightingMaterial;
    private ColorRect _rainOverlay;
    private AudioStreamPlayer _rainAmbience;
    private AudioStreamPlayer _thunder;
    private Timer _thunderDelay;
    private bool _insideBuilding;

    private Tween _lightingTween;
    private float _duskAmount;
    private float _nightAmount;
    private int _periodWhenEnteredBuilding = -1;
    private int _pendingSunnyTransitionPeriod = -1;
    private int _pendingClockFromPeriod = -1;
    private int _pendingClockToPeriod = -1;

    public override void _Ready()
    {
        _stage = GetNode<Control>("Stage");
        _paperShadow = _stage.GetNode<Panel>("PaperShadow");
        _paper = _stage.GetNode<TextureRect>("mapBG");
        _paperMaterial = (ShaderMaterial)_paper.Material;
        _openSound = GetNode<AudioStreamPlayer>("OpenSound");
        _clock = _stage.GetNodeOrNull<Time>("Clock");
        _clockWeatherIcon = _stage.GetNode<TextureRect>("Clock/Weather");
        _sunIcon = _clockWeatherIcon.Texture;
        _weatherEffects = _stage.GetNode<MapWeatherEffects>("WeatherEffects");
        _lightingCopy = _stage.GetNode<BackBufferCopy>("MapLightingCopy");
        _lightingOverlay = _stage.GetNode<ColorRect>("LightingOverlay");
        _lightingMaterial = (ShaderMaterial)_lightingOverlay.Material;
        _rainLightingCopy = _stage.GetNode<BackBufferCopy>("RainLightingCopy");
        _rainLightingOverlay = _stage.GetNode<ColorRect>("RainLightingOverlay");
        _rainLightingMaterial = (ShaderMaterial)_rainLightingOverlay.Material;
        _rainOverlay = _stage.GetNode<ColorRect>("RainOverlay");
        _rainAmbience = GetNode<AudioStreamPlayer>("RainAmbience");
        _thunder = GetNode<AudioStreamPlayer>("MapThunder");
        _thunderDelay = GetNode<Timer>("MapThunderDelay");
        if (_rainAmbience.Stream is AudioStreamMP3 rain) rain.Loop = true;
        _thunderDelay.Timeout += () => _thunder.Play();
        _thunder.Finished += () => _thunderDelay.Start(10.0);

        if (GameManager.Instance is not { } game)
            return;

        ButtonPressScale.AttachWithClick(backBtn);
        backBtn.Pressed += ConfirmReturnToBase;
        InitialMap(new Array<int> { 5, 4, 3, 2, 1 });
        VisibilityChanged += OnVisibilityChanged;
        game.TimeChanged += OnTimeChanged;
        game.WeatherChanged += OnWeatherChanged;
        RefreshWeather();
        ApplyLightingImmediate();
    }

    public override void _ExitTree()
    {
        KillLightingTween();
        if (GameManager.Instance is { } game)
        {
            game.TimeChanged -= OnTimeChanged;
            game.WeatherChanged -= OnWeatherChanged;
        }
        _rainAmbience.Stop();
        _rainAmbience.Stream = null;
        _thunder.Stop();
        _thunder.Stream = null;
    }

    public void SetInsideBuilding(bool inside)
    {
        if (inside && !_insideBuilding && GameManager.Instance is { } game)
        {
            // 进入建筑前记录当前时段（此时尚未 AdvanceTime），用于出来时判断光照与时钟过渡
            _periodWhenEnteredBuilding = game.CurrentTimePeriod;
            _clock?.SetHoldAutoRefresh(true);
        }
        else if (!inside && _insideBuilding && GameManager.Instance is { } gm)
        {
            bool periodAdvanced = _periodWhenEnteredBuilding >= 0 && gm.CurrentTimePeriod > _periodWhenEnteredBuilding;
            if (periodAdvanced)
            {
                _pendingClockFromPeriod = _periodWhenEnteredBuilding;
                _pendingClockToPeriod = gm.CurrentTimePeriod;
            }
            else
            {
                _pendingClockFromPeriod = -1;
                _pendingClockToPeriod = -1;
                _clock?.SetHoldAutoRefresh(false);
            }

            // 第一次探索出来（上午 1 -> 黄昏 2）或第二次出来（黄昏 2 -> 夜晚 3），仅晴天触发线性光照过渡；雨天保持不变
            if (!gm.IsRaining && periodAdvanced)
                _pendingSunnyTransitionPeriod = gm.CurrentTimePeriod;
            else
                _pendingSunnyTransitionPeriod = -1;
        }

        _insideBuilding = inside;
        RefreshWeather();
        if (!_insideBuilding && _pendingSunnyTransitionPeriod < 0)
            ApplyLightingImmediate();
    }

    private void OnVisibilityChanged()
    {
        RefreshWeather();
        if (IsVisibleInTree() && !_insideBuilding && _pendingSunnyTransitionPeriod < 0)
            ApplyLightingImmediate();
    }

    private void OnTimeChanged(int period, int day)
    {
        RefreshWeather();
        // 在建筑内推进时间时不立即跳变地图光照，留待走出建筑展开地图时平滑过渡
        if (!_insideBuilding && _pendingSunnyTransitionPeriod < 0)
            ApplyLightingImmediate();
    }

    private void OnWeatherChanged()
    {
        _pendingSunnyTransitionPeriod = -1;
        RefreshWeather();
        ApplyLightingImmediate();
    }

    private void RefreshWeather()
    {
        var game = GameManager.Instance;
        var weather = game?.CurrentWeather ?? GameManager.Weather.Sunny;
        bool rainy = IsVisibleInTree() && !_insideBuilding && weather != GameManager.Weather.Sunny;
        bool storm = rainy && weather == GameManager.Weather.Thunderstorm;
        _weatherEffects.ShowWeather(rainy ? weather : GameManager.Weather.Sunny);
        _clockWeatherIcon.Texture = _weatherEffects.GetWeatherIcon(weather) ?? _sunIcon;
        _rainOverlay.Visible = rainy;
        ((ShaderMaterial)_rainOverlay.Material).SetShaderParameter("storm", storm ? 1f : 0f);
        if (rainy && !_rainAmbience.Playing) _rainAmbience.Play();
        if (!rainy && _rainAmbience.Playing) _rainAmbience.Stop();
        if (!storm)
        {
            _thunderDelay.Stop();
            _thunder.Stop();
        }
        else if (!_thunder.Playing && _thunderDelay.IsStopped())
        {
            _thunderDelay.Start(5.0);
        }
    }

    private void KillLightingTween()
    {
        if (_lightingTween != null && GodotObject.IsInstanceValid(_lightingTween))
            _lightingTween.Kill();
        _lightingTween = null;
    }

    private void SetLightingValues(float rain, float storm, float dusk, float night)
    {
        _duskAmount = dusk;
        _nightAmount = night;

        // 雨天只着色建筑下面的图层，黄昏和夜晚的过渡仍覆盖整张地图。
        _rainLightingMaterial.SetShaderParameter("rain_amount", rain);
        _rainLightingMaterial.SetShaderParameter("storm_amount", storm);
        _rainLightingCopy.Visible = _rainLightingOverlay.Visible = rain > 0.001f;
        _lightingMaterial.SetShaderParameter("dusk_amount", dusk);
        _lightingMaterial.SetShaderParameter("night_amount", night);
        _lightingCopy.Visible = _lightingOverlay.Visible = dusk > 0.001f || night > 0.001f;
    }

    private void ApplyLightingImmediate()
    {
        KillLightingTween();
        var game = GameManager.Instance;
        if (game == null)
        {
            SetLightingValues(0f, 0f, 0f, 0f);
            return;
        }

        if (game.IsRaining)
        {
            // 雨天全天保持阴沉冷色光照，不随下午切黄昏
            SetLightingValues(1f, game.IsThunderstorm ? 1f : 0f, 0f, 0f);
            return;
        }

        int period = game.CurrentTimePeriod;
        if (period == 2)
            SetLightingValues(0f, 0f, 1f, 0f);
        else if (period >= 3)
            SetLightingValues(0f, 0f, 0f, 1f);
        else
            SetLightingValues(0f, 0f, 0f, 0f);
    }

    private void PrepareLightingForEntrance()
    {
        KillLightingTween();
        var game = GameManager.Instance;
        if (game == null)
        {
            SetLightingValues(0f, 0f, 0f, 0f);
            return;
        }

        if (_pendingClockFromPeriod >= 0 && _pendingClockToPeriod > _pendingClockFromPeriod)
            _clock?.PreparePeriodTransition(_pendingClockFromPeriod, game.DayCount);
        else
            _clock?.SetHoldAutoRefresh(false);

        // 雨天保持阴沉光照不变
        if (game.IsRaining)
        {
            _pendingSunnyTransitionPeriod = -1;
            SetLightingValues(1f, game.IsThunderstorm ? 1f : 0f, 0f, 0f);
            return;
        }

        if (_pendingSunnyTransitionPeriod == 2)
        {
            // 首次探索出来：先以晴天正常光线展开地图，随后线性过渡到黄昏
            SetLightingValues(0f, 0f, 0f, 0f);
        }
        else if (_pendingSunnyTransitionPeriod >= 3)
        {
            // 第二次探索出来：从黄昏光线线性过渡到夜晚
            float startDusk = _periodWhenEnteredBuilding == 2 ? 1f : 0f;
            SetLightingValues(0f, 0f, startDusk, 0f);
        }
        else
        {
            ApplyLightingImmediate();
        }
    }

    private void PlayPendingLightingTransition()
    {
        var game = GameManager.Instance;
        int targetPeriod = _pendingSunnyTransitionPeriod;
        int clockToPeriod = _pendingClockToPeriod;
        _pendingSunnyTransitionPeriod = -1;
        _pendingClockFromPeriod = -1;
        _pendingClockToPeriod = -1;
        _periodWhenEnteredBuilding = -1;

        if (game != null && clockToPeriod >= 0)
            _clock?.PlayPeriodTransition(clockToPeriod, game.DayCount, DuskTransitionDelay);

        if (game == null || game.IsRaining || targetPeriod < 2)
            return;

        KillLightingTween();
        _lightingTween = CreateTween().SetIgnoreTimeScale(true);
        _lightingTween.SetTrans(Tween.TransitionType.Linear);

        if (targetPeriod == 2)
        {
            // 晴天正常光线 (0) -> 晴天下午黄昏光线 (1) 线性过渡
            _lightingTween.TweenInterval(DuskTransitionDelay);
            _lightingTween.TweenMethod(
                Callable.From<float>(t => SetLightingValues(0f, 0f, t, 0f)),
                0f, 1f, DuskTransitionSeconds);
        }
        else if (targetPeriod >= 3)
        {
            // 黄昏 -> 夜晚 线性过渡
            float startDusk = _duskAmount;
            _lightingTween.TweenInterval(DuskTransitionDelay);
            _lightingTween.TweenMethod(
                Callable.From<float>(t => SetLightingValues(0f, 0f, Mathf.Lerp(startDusk, 0f, t), t)),
                0f, 1f, NightTransitionSeconds);
        }
    }

    public void PrepareEntrance()
    {
        _paper.PivotOffset = _paper.Size * 0.5f;
        _paperShadow.PivotOffset = _paperShadow.Size * 0.5f;
        SetPaperProgress(0f);
        _paperShadow.Modulate = new Color(1f, 1f, 1f, 0f);
        _stage.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;
        SetBuildingOpacity(0f);
        PrepareLightingForEntrance();
    }

    public void PlayEntrance()
    {
        var entrance = CreateTween().SetIgnoreTimeScale(true);
        entrance.TweenInterval(0.12);
        entrance.TweenCallback(Callable.From(() => _openSound.Play()));
        entrance.TweenMethod(Callable.From<float>(SetPaperProgress), 0f, 1f, UnfoldSeconds);
        entrance.Parallel().TweenProperty(_paperShadow, "modulate:a", 1f, 0.10)
            .SetDelay(UnfoldSeconds - 0.10);
        entrance.TweenMethod(Callable.From<float>(SetBuildingOpacity), 0f, 1f, 0.10);
        entrance.TweenCallback(Callable.From(() =>
            _stage.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Inherited));

        PlayPendingLightingTransition();
    }

    private void SetPaperProgress(float progress)
    {
        _paperMaterial.SetShaderParameter("progress", progress);
        float scale = Mathf.Lerp(0.4f, 1f, Mathf.SmoothStep(0f, 1f, progress));
        _paper.Scale = Vector2.One * scale;
        _paperShadow.Scale = _paper.Scale;
    }

    private void SetBuildingOpacity(float opacity)
    {
        foreach (var building in buildings)
            building.Modulate = new Color(1f, 1f, 1f, opacity);
    }

    public void InitialMap(Array<int> buildingArry)
    {
        GameManager.Instance.exploreState = 1;
        GameManager.Instance.exploreLayer = 1;
        for (int i = 0; i < buildingArry.Count; i++)
            buildings[i].InitialBuilding(buildingArry[i]);
    }

    private void ConfirmReturnToBase()
    {
        var game = GameManager.Instance;
        var ui = UIManager.Instance;
        string message = game.CurrentTimePeriod == 3
            ? "已经晚上了，赶紧回基地吧"
            : "确定返回基地吗？（时间将切换到夜晚）";
        CommonTips tips = ui.ShowCommonTips("返回基地", message);
        tips.EnableButtonFeedback();
        var rooftop = GetTree().GetFirstNodeInGroup("base_facility_anchors");
        tips.OnConfirm = rooftop.GetNode<Door>("Door").ReturnToBase;
    }
}
