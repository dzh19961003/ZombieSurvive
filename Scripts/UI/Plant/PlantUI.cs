using Godot;

public partial class PlantUI : Control
{
    private const int MaxPlantLevel = 4;

    [Export] public Button closeBtn;
    [Export] public BaseButton upgrade;
    [Export] public BaseButton plant;
    [Export] public Control upgradePanel;
    [Export] public Control plantPanel;

    private StyleBoxTexture _tabActiveStyle;
    private StyleBoxTexture _tabInactiveStyle;
    private StyleBoxTexture _barFillCyan;
    private StyleBoxTexture _barFillAmber;

    private Label _levelBadgeLabel;
    private ColorRect _summaryDiamond;
    private Label _summaryCaption;
    private Label _summaryValue;
    private ProgressBar _summaryProgress;
    private Control _ripeDot;

    private bool _isPlantTabActive;
    private bool _initializedDefaultTab;

    private static readonly Color ActiveTabTextColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color InactiveTabTextColor = new(0.475f, 0.675f, 0.788f, 1f);
    private static readonly Color CyanValueColor = new(0.494f, 0.890f, 0.949f, 1f);
    private static readonly Color AmberValueColor = new(1f, 0.690f, 0.341f, 1f);

    public override void _Ready()
    {
        _levelBadgeLabel = GetNode<Label>("Frame/LevelBadge/Row/Label");
        _summaryDiamond = GetNode<ColorRect>("Frame/SummaryBar/Diamond");
        _summaryCaption = GetNode<Label>("Frame/SummaryBar/Caption");
        _summaryValue = GetNode<Label>("Frame/SummaryBar/Value");
        _summaryProgress = GetNode<ProgressBar>("Frame/SummaryBar/Progress");
        _ripeDot = GetNode<Control>("Frame/Plant/RipeDot");

        var tabSelTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/building/warehouse/tabSelectedl.png");
        var tabUnselTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/inset.png");
        var barTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/bar.png");

        _tabActiveStyle = MakeNineStyle(tabSelTex, 18);
        _tabInactiveStyle = MakeNineStyle(tabUnselTex, 22);

        _barFillCyan = MakeNineStyle(barTex, 8);
        _barFillCyan.ModulateColor = new Color(0.38f, 0.83f, 0.91f, 1f);

        _barFillAmber = MakeNineStyle(barTex, 8);
        _barFillAmber.ModulateColor = new Color(1f, 0.682f, 0.337f, 1f);

        if (closeBtn != null) closeBtn.Pressed += OnCloseButtonPressed;
        if (upgrade != null) upgrade.Pressed += OnUpgradePressed;
        if (plant != null) plant.Pressed += OnPlantPressed;

        VisibilityChanged += OnVisibilityChanged;
        CallDeferred(nameof(DeferredInit));
    }

    public override void _ExitTree()
    {
        if (PlayerManager.Instance is { } player)
            player.GetItem -= OnPlayerDataChanged;
        VisibilityChanged -= OnVisibilityChanged;
    }

    private void DeferredInit()
    {
        if (PlayerManager.Instance is { } player)
            player.GetItem += OnPlayerDataChanged;

        SelectInitialTab();
        RefreshHeader();
    }

    private void SelectInitialTab()
    {
        bool unlocked = IsPlantUsable();
        if (!_initializedDefaultTab)
        {
            _initializedDefaultTab = true;
            if (unlocked) SwitchToPlant();
            else SwitchToUpgrade();
            return;
        }

        if (!unlocked && _isPlantTabActive)
            SwitchToUpgrade();
        else if (_isPlantTabActive)
            SwitchToPlant();
        else
            SwitchToUpgrade();
    }

    private static bool IsPlantUsable() =>
        PlantManager.Instance is { } mgr && (mgr.PlantUnlocked || mgr.PlantLevel > 1);

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) return;
        if (!IsPlantUsable() && _isPlantTabActive)
            SwitchToUpgrade();
        RefreshHeader();
    }

    private void OnPlayerDataChanged() => CallDeferred(nameof(RefreshHeader));

    private void OnCloseButtonPressed()
    {
        UIManager.Instance?.HideUI(Paths.PlantUI);
    }

    private void OnUpgradePressed()
    {
        if (UIManager.Instance?.BlockNightUpgrade() == true) return;
        SwitchToUpgrade();
    }

    private void OnPlantPressed()
    {
        if (!IsPlantUsable())
        {
            UIManager.Instance?.ShowCommonTips2("得先修好才能使用");
            return;
        }
        SwitchToPlant();
    }

    private void SwitchToUpgrade()
    {
        _isPlantTabActive = false;
        if (upgradePanel != null) upgradePanel.Visible = true;
        if (plantPanel != null) plantPanel.Visible = false;

        ApplyTabStyle(upgrade, true);
        ApplyTabStyle(plant, false);
        RefreshHeader();
    }

    private void SwitchToPlant()
    {
        _isPlantTabActive = true;
        if (upgradePanel != null) upgradePanel.Visible = false;
        if (plantPanel != null) plantPanel.Visible = true;

        ApplyTabStyle(upgrade, false);
        ApplyTabStyle(plant, true);
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        int level = PlantManager.Instance?.PlantLevel ?? 3;
        bool unlocked = PlantManager.Instance == null || IsPlantUsable();
        int slotCount = PlantManager.Instance?.GetPlantSlotCount() ?? 4;
        int plantedCount = PlantManager.Instance?.GetPlantedCount() ?? 0;
        bool hasRipe = PlantManager.Instance != null && PlantManager.Instance.GetLatestRipeCropId() != -1;

        if (_levelBadgeLabel != null)
            _levelBadgeLabel.Text = unlocked ? $"Lv.{level}" : "待修复";

        if (_ripeDot != null)
            _ripeDot.Visible = unlocked && hasRipe;

        if (_summaryCaption == null || _summaryValue == null || _summaryProgress == null)
            return;

        if (_isPlantTabActive)
        {
            _summaryDiamond.Color = CyanValueColor;
            _summaryCaption.Text = "已种植";
            _summaryValue.Text = $"{plantedCount} / {slotCount}";
            _summaryValue.AddThemeColorOverride("font_color", CyanValueColor);
            _summaryProgress.MaxValue = Mathf.Max(1, slotCount);
            _summaryProgress.Value = Mathf.Clamp(plantedCount, 0, Mathf.Max(1, slotCount));
            _summaryProgress.AddThemeStyleboxOverride("fill", _barFillCyan);
        }
        else
        {
            _summaryDiamond.Color = AmberValueColor;
            _summaryCaption.Text = "设施等级";
            _summaryValue.Text = unlocked ? $"Lv.{level} / {MaxPlantLevel}" : "待修复";
            _summaryValue.AddThemeColorOverride("font_color", AmberValueColor);
            _summaryProgress.MaxValue = MaxPlantLevel;
            _summaryProgress.Value = unlocked ? Mathf.Clamp(level, 0, MaxPlantLevel) : 0;
            _summaryProgress.AddThemeStyleboxOverride("fill", _barFillAmber);
        }
    }

    private void ApplyTabStyle(BaseButton tab, bool active)
    {
        if (tab == null) return;
        var style = active ? _tabActiveStyle : _tabInactiveStyle;
        if (tab is Button btn)
        {
            btn.AddThemeStyleboxOverride("normal", style);
            btn.AddThemeStyleboxOverride("hover", style);
            btn.AddThemeStyleboxOverride("pressed", style);
            btn.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        }
        if (tab.GetNodeOrNull<Label>("Label") is { } label)
        {
            label.AddThemeColorOverride("font_color", active ? ActiveTabTextColor : InactiveTabTextColor);
            label.Position = new Vector2(0, active ? -2 : 0);
        }
    }

    private static StyleBoxTexture MakeNineStyle(Texture2D texture, int margin) => new()
    {
        Texture = texture,
        TextureMarginLeft = margin,
        TextureMarginTop = margin,
        TextureMarginRight = margin,
        TextureMarginBottom = margin
    };
}
