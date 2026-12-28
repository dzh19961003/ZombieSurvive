using Godot;

public partial class TrainUI : Control
{
    private const int MaxTrainLevel = 5;

    [Export] public Button closeBtn;
    [Export] public BaseButton upgrade;
    [Export] public BaseButton exercise;
    [Export] public Control upgradePanel;
    [Export] public Control exercisePanel;

    private StyleBoxTexture _tabActiveStyle;
    private StyleBoxTexture _tabInactiveStyle;
    private StyleBoxTexture _barFillCyan;
    private StyleBoxTexture _barFillAmber;

    private Label _levelBadgeLabel;
    private ColorRect _summaryDiamond;
    private Label _summaryCaption;
    private Label _summaryValue;
    private ProgressBar _summaryProgress;
    private Button _experienceHelp;
    private Control _experienceOverlay;
    private Label _experienceTotals;
    private Label _experienceSources;

    private bool _isExerciseTabActive;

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

        _experienceHelp = GetNode<Button>("Frame/ExperienceHelp");
        _experienceOverlay = GetNode<Control>("ExperienceOverlay");
        var experienceRows = _experienceOverlay.GetNode<Control>("Center/Card/Padding/Rows");
        _experienceTotals = experienceRows.GetNode<Label>("Totals");
        _experienceSources = experienceRows.GetNode<Label>("Sources");
        _experienceHelp.Pressed += ShowExperienceHelp;
        _experienceOverlay.GuiInput += OnExperienceOverlayInput;
        Hidden += _experienceOverlay.Hide;

        var tabSelTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/building/warehouse/tabSelectedl.png");
        var tabUnselTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/inset.png");
        var barTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/bar.png");

        _tabActiveStyle = MakeNineStyle(tabSelTex, 18);
        _tabInactiveStyle = MakeNineStyle(tabUnselTex, 22);

        _barFillCyan = MakeNineStyle(barTex, 8);
        _barFillCyan.ModulateColor = new Color(0.38f, 0.83f, 0.91f, 1f);

        _barFillAmber = MakeNineStyle(barTex, 8);
        _barFillAmber.ModulateColor = new Color(1f, 0.682f, 0.337f, 1f);

        ButtonPressScale.AttachButtonsWithClick(closeBtn, upgrade, exercise, _experienceHelp);
        if (closeBtn != null) closeBtn.Pressed += OnCloseButtonPressed;
        if (upgrade != null) upgrade.Pressed += OnUpgradePressed;
        if (exercise != null) exercise.Pressed += OnExercisePressed;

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

        SelectDefaultTab();
    }

    private void SelectDefaultTab()
    {
        if (IsTrainUsable())
            SwitchToExercise();
        else
            SwitchToUpgrade();
    }

    private static bool IsTrainUsable() =>
        PlayerManager.Instance is { } pm && (pm.TrainUnlocked || pm.TrainLevel > 1);

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree()) return;
        SelectDefaultTab();
    }

    private void OnPlayerDataChanged() => CallDeferred(nameof(RefreshHeader));

    private void OnCloseButtonPressed()
    {
        UIManager.Instance?.HideUI(Paths.TrainUI);
    }

    private void OnUpgradePressed()
    {
        if (UIManager.Instance?.BlockNightUpgrade() == true) return;
        SwitchToUpgrade();
    }

    private void OnExercisePressed()
    {
        if (!IsTrainUsable())
        {
            UIManager.Instance?.ShowCommonTips2("得先修好才能使用");
            return;
        }
        SwitchToExercise();
    }

    private void SwitchToUpgrade()
    {
        _isExerciseTabActive = false;
        if (upgradePanel != null) upgradePanel.Visible = true;
        if (exercisePanel != null) exercisePanel.Visible = false;
        _experienceHelp.Hide();
        _experienceOverlay.Hide();

        ApplyTabStyle(upgrade, true);
        ApplyTabStyle(exercise, false);
        RefreshHeader();
    }

    private void SwitchToExercise()
    {
        _isExerciseTabActive = true;
        if (upgradePanel != null) upgradePanel.Visible = false;
        if (exercisePanel != null) exercisePanel.Visible = true;
        _experienceHelp.Show();

        ApplyTabStyle(upgrade, false);
        ApplyTabStyle(exercise, true);
        RefreshHeader();
    }

    public void RefreshHeader()
    {
        int trainLevel = PlayerManager.Instance?.TrainLevel ?? 2;
        bool unlocked = PlayerManager.Instance == null || IsTrainUsable();

        if (_levelBadgeLabel != null)
            _levelBadgeLabel.Text = unlocked ? $"Lv.{trainLevel}" : "待修复";

        if (_experienceOverlay.Visible && PlayerManager.Instance is { } player)
            RefreshExperienceHelp(player);

        if (_summaryCaption == null || _summaryValue == null || _summaryProgress == null)
            return;

        if (_isExerciseTabActive)
        {
            int maxPerItem = PlayerManager.Instance?.MaxTrainTimes ?? 2;
            int maxTotal = maxPerItem * 3;
            int usedTotal = PlayerManager.Instance != null
                ? PlayerManager.Instance.GetTrainTimes(0) + PlayerManager.Instance.GetTrainTimes(1) + PlayerManager.Instance.GetTrainTimes(2)
                : 0;

            _summaryDiamond.Color = CyanValueColor;
            _summaryCaption.Text = "今日锻炼";
            _summaryValue.Text = $"{usedTotal} / {maxTotal}";
            _summaryValue.AddThemeColorOverride("font_color", CyanValueColor);
            _summaryProgress.MaxValue = Mathf.Max(1, maxTotal);
            _summaryProgress.Value = Mathf.Clamp(usedTotal, 0, Mathf.Max(1, maxTotal));
            _summaryProgress.AddThemeStyleboxOverride("fill", _barFillCyan);
        }
        else
        {
            _summaryDiamond.Color = AmberValueColor;
            _summaryCaption.Text = "设施等级";
            _summaryValue.Text = unlocked ? $"Lv.{trainLevel} / {MaxTrainLevel}" : "待修复";
            _summaryValue.AddThemeColorOverride("font_color", AmberValueColor);
            _summaryProgress.MaxValue = MaxTrainLevel;
            _summaryProgress.Value = unlocked ? Mathf.Clamp(trainLevel, 0, MaxTrainLevel) : 0;
            _summaryProgress.AddThemeStyleboxOverride("fill", _barFillAmber);
        }
    }

    internal static string FormatBonusPercent(double percent) => $"{percent:+0.##;-0.##;+0}%";

    private void ShowExperienceHelp()
    {
        if (PlayerManager.Instance is not { } player) return;
        RefreshExperienceHelp(player);
        _experienceOverlay.Show();
    }

    private void RefreshExperienceHelp(PlayerManager player)
    {
        double shared = player.GetSharedTrainingBonusPercent(player.TrainLevel);
        double strength = player.GetAttributeExperienceBonusPercent(PlayerManager.TrainStatType.Strength);
        double agility = player.GetAttributeExperienceBonusPercent(PlayerManager.TrainStatType.Agility);
        double intelligence = player.GetAttributeExperienceBonusPercent(PlayerManager.TrainStatType.Intelligence);

        _experienceTotals.Text = $"强健加成效率：{FormatBonusPercent(shared + strength)}\n" +
                                 $"速度加成效率：{FormatBonusPercent(shared + agility)}\n" +
                                 $"智力加成效率：{FormatBonusPercent(shared + intelligence)}";
        _experienceSources.Text = $"总经验加成：{FormatBonusPercent(shared)}\n" +
                                  $"强健单独加成：{FormatBonusPercent(strength)}\n" +
                                  $"速度单独加成：{FormatBonusPercent(agility)}\n" +
                                  $"智力单独加成：{FormatBonusPercent(intelligence)}";
    }

    private void OnExperienceOverlayInput(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }
            or InputEventScreenTouch { Pressed: false })
        {
            _experienceOverlay.AcceptEvent();
            _experienceOverlay.Hide();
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
