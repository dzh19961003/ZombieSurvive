using Godot;
using Godot.Collections;

public partial class ExploreMap : Control
{
    private const double UnfoldSeconds = 0.60;

    [Export] public Buildings[] buildings;
    [Export] public TextureButton backBtn;

    private Control _stage;
    private Panel _paperShadow;
    private TextureRect _paper;
    private ShaderMaterial _paperMaterial;
    private AudioStreamPlayer _openSound;
    private ColorRect _rainOverlay;
    private AudioStreamPlayer _rainAmbience;
    private AudioStreamPlayer _thunder;
    private Timer _thunderDelay;
    private bool _insideBuilding;

    public override void _Ready()
    {
        _stage = GetNode<Control>("Stage");
        _paperShadow = _stage.GetNode<Panel>("PaperShadow");
        _paper = _stage.GetNode<TextureRect>("mapBG");
        _paperMaterial = (ShaderMaterial)_paper.Material;
        _openSound = GetNode<AudioStreamPlayer>("OpenSound");
        _rainOverlay = _stage.GetNode<ColorRect>("RainOverlay");
        _rainAmbience = GetNode<AudioStreamPlayer>("RainAmbience");
        _thunder = GetNode<AudioStreamPlayer>("MapThunder");
        _thunderDelay = GetNode<Timer>("MapThunderDelay");
        if (_rainAmbience.Stream is AudioStreamMP3 rain) rain.Loop = true;
        _thunderDelay.Timeout += () => _thunder.Play();
        _thunder.Finished += () => _thunderDelay.Start(10.0);

        if (GameManager.Instance is not { } game)
            return;

        backBtn.Pressed += ConfirmReturnToBase;
        InitialMap(new Array<int> { 5, 4, 3, 2, 1 });
        VisibilityChanged += RefreshWeather;
        game.TimeChanged += OnTimeChanged;
        game.WeatherChanged += RefreshWeather;
        RefreshWeather();
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance is { } game)
        {
            game.TimeChanged -= OnTimeChanged;
            game.WeatherChanged -= RefreshWeather;
        }
        _rainAmbience.Stop();
        _rainAmbience.Stream = null;
        _thunder.Stop();
        _thunder.Stream = null;
    }

    internal void SetInsideBuilding(bool inside)
    {
        _insideBuilding = inside;
        RefreshWeather();
    }

    private void OnTimeChanged(int period, int day) => RefreshWeather();

    private void RefreshWeather()
    {
        var game = GameManager.Instance;
        bool rainy = IsVisibleInTree() && !_insideBuilding && game?.IsRaining == true;
        bool storm = rainy && game.IsThunderstorm;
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

    internal void PrepareEntrance()
    {
        _paper.PivotOffset = _paper.Size * 0.5f;
        _paperShadow.PivotOffset = _paperShadow.Size * 0.5f;
        SetPaperProgress(0f);
        _paperShadow.Modulate = new Color(1f, 1f, 1f, 0f);
        _stage.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;
        SetBuildingOpacity(0f);
    }

    internal void PlayEntrance()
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
        var rooftop = GetTree().GetFirstNodeInGroup("base_facility_anchors");
        tips.OnConfirm = rooftop.GetNode<Door>("Door").ReturnToBase;
    }
}
