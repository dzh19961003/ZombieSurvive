using Godot;

public partial class WorkstationUI : Control
{
    private const int MaxWorkstationLevel = 5;

    [Export] public Button closeBtn;
    [Export] public BaseButton upgrade;
    [Export] public BaseButton make;
    [Export] public Control upgradePanel;
    [Export] public Control makePanel;

    private StyleBoxTexture _tabActiveStyle;
    private StyleBoxTexture _tabInactiveStyle;
    private StyleBoxTexture _barFillCyan;
    private StyleBoxTexture _barFillAmber;

    private Label _levelBadgeLabel;
    private ColorRect _summaryDiamond;
    private Label _summaryCaption;
    private Label _summaryValue;
    private ProgressBar _summaryProgress;

    private bool _isMakeTabActive;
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
        if (make != null) make.Pressed += OnMakePressed;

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
        bool unlocked = IsWorkstationUsable();
        if (!_initializedDefaultTab)
        {
            _initializedDefaultTab = true;
            if (unlocked) SwitchToMake();
            else SwitchToUpgrade();
            return;
        }

        if (!unlocked && _isMakeTabActive)
            SwitchToUpgrade();
        else if (_isMakeTabActive)
            SwitchToMake();
        else
            SwitchToUpgrade();
    }

    private static bool IsWorkstationUsable() =>
        PlayerManager.Instance is { } pm && (pm.WorkstationUnlocked || pm.WorkStationLevel > 1);

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) return;
        if (!IsWorkstationUsable() && _isMakeTabActive)
            SwitchToUpgrade();
        RefreshHeader();
    }

    private void OnPlayerDataChanged() => CallDeferred(nameof(RefreshHeader));

    private void OnCloseButtonPressed()
    {
        UIManager.Instance?.HideUI(Paths.WorkstationUI);
    }

    private void OnUpgradePressed()
    {
        if (UIManager.Instance?.BlockNightUpgrade() == true) return;
        SwitchToUpgrade();
    }

    private void OnMakePressed()
    {
        if (!IsWorkstationUsable())
        {
            UIManager.Instance?.ShowCommonTips2("得先修好才能使用");
            return;
        }
        SwitchToMake();
    }

    private void SwitchToUpgrade()
    {
        _isMakeTabActive = false;
        if (upgradePanel != null) upgradePanel.Visible = true;
        if (makePanel != null) makePanel.Visible = false;

        ApplyTabStyle(upgrade, true);
        ApplyTabStyle(make, false);
        RefreshHeader();
    }

    private void SwitchToMake()
    {
        _isMakeTabActive = true;
        if (upgradePanel != null) upgradePanel.Visible = false;
        if (makePanel != null) makePanel.Visible = true;

        ApplyTabStyle(upgrade, false);
        ApplyTabStyle(make, true);
        RefreshHeader();
    }

    public void RefreshHeader()
    {
        int stationLevel = PlayerManager.Instance?.WorkStationLevel ?? 2;
        int roleLevel = PlayerManager.Instance?.PlayerMakeLevel ?? 0;
        bool unlocked = PlayerManager.Instance == null || IsWorkstationUsable();

        if (_levelBadgeLabel != null)
            _levelBadgeLabel.Text = unlocked ? $"Lv.{stationLevel}" : "待修复";

        if (_summaryCaption == null || _summaryValue == null || _summaryProgress == null)
            return;

        if (_isMakeTabActive)
        {
            int totalLevel = roleLevel + stationLevel;
            int maxTotal = Mathf.Max(MaxWorkstationLevel, roleLevel + MaxWorkstationLevel);
            _summaryDiamond.Color = CyanValueColor;
            _summaryCaption.Text = roleLevel > 0 ? "总制作等级" : "制作等级";
            _summaryValue.Text = roleLevel > 0
                ? $"Lv.{totalLevel}（含角色 +{roleLevel}）"
                : $"Lv.{stationLevel} / {MaxWorkstationLevel}";
            _summaryValue.AddThemeColorOverride("font_color", CyanValueColor);
            _summaryProgress.MaxValue = maxTotal;
            _summaryProgress.Value = Mathf.Clamp(totalLevel, 0, maxTotal);
            _summaryProgress.AddThemeStyleboxOverride("fill", _barFillCyan);
        }
        else
        {
            _summaryDiamond.Color = AmberValueColor;
            _summaryCaption.Text = "设施等级";
            _summaryValue.Text = unlocked ? $"Lv.{stationLevel} / {MaxWorkstationLevel}" : "待修复";
            _summaryValue.AddThemeColorOverride("font_color", AmberValueColor);
            _summaryProgress.MaxValue = MaxWorkstationLevel;
            _summaryProgress.Value = unlocked ? Mathf.Clamp(stationLevel, 0, MaxWorkstationLevel) : 0;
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
