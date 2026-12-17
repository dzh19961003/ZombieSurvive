using Godot;
using MyProject;

public partial class TentUpgradeUI : Control
{
    [Export] private ShaderMaterial _disabledActionMaterial;

    private const int MaxTentLevel = 3;

    private static readonly Color ValueColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color InsufficientColor = new(1f, 0.478f, 0.412f, 1f);

    private StyleBoxFlat _wellNormalStyle;
    private StyleBoxFlat _wellLackingStyle;

    private int currentLevel;
    private PlayerManager _player;

    private Label _levelBadgeLabel;
    private Label _summaryValue;
    private ProgressBar _summaryProgress;

    private TextureRect _tentTexture;
    private Label _lvCaption;
    private Label _level;
    private Label _nextLevel;
    private Label _levelArrow;
    private Label _descLabel;

    private Control _reqHeading;
    private Control _reqRow;
    private Label _maxTip;
    private Button _upgrade;
    private Label _upgradeLabel;

    private readonly (Label Current, Label Next, Label Arrow, Control DeltaBox, Label Delta)[] _stats =
        new (Label, Label, Label, Control, Label)[3];
    private readonly (Control Card, Panel Well, TextureRect Icon, Label Name, Label Count)[] _cards =
        new (Control, Panel, TextureRect, Label, Label)[3];

    public override void _Ready()
    {
        _wellNormalStyle = MakeWellStyle(new Color(0.012f, 0.071f, 0.118f, 0.82f), new Color("#2b678a"));
        _wellLackingStyle = MakeWellStyle(new Color(0.180f, 0.063f, 0.078f, 0.48f), new Color(1f, 0.478f, 0.412f, 0.78f));

        _levelBadgeLabel = GetNode<Label>("Frame/LevelBadge/Label");
        _summaryValue = GetNode<Label>("Frame/SummaryBar/Value");
        _summaryProgress = GetNode<ProgressBar>("Frame/SummaryBar/Progress");

        _tentTexture = GetNode<TextureRect>("%TentTexture");
        _lvCaption = GetNode<Label>("Frame/EffectsCard/LvCaption");
        _level = GetNode<Label>("%LvCur");
        _nextLevel = GetNode<Label>("%LvNext");
        _levelArrow = GetNode<Label>("%LevelArrow");
        _descLabel = GetNode<Label>("Frame/EffectsCard/DescLabel");

        _reqHeading = GetNode<Control>("Frame/ReqHeading");
        _reqRow = GetNode<Control>("Frame/ReqRow");
        _maxTip = GetNode<Label>("Frame/MaxTip");
        _upgrade = GetNode<Button>("%UpgradeBtn");
        _upgradeLabel = _upgrade.GetNode<Label>("Label");

        _upgrade.Pressed += OnUpgradePressed;
        GetNode<Button>("%CloseBtn").Pressed += () => UIManager.Instance?.HideUI(Paths.TentUI);

        for (int i = 0; i < _stats.Length; i++)
        {
            int row = i + 1;
            _stats[i] = (
                GetNode<Label>($"%Current{row}"),
                GetNode<Label>($"%Next{row}"),
                GetNode<Label>($"%Arrow{row}"),
                GetNode<Control>($"%DeltaBox{row}"),
                GetNode<Label>($"%Delta{row}")
            );

            var card = _reqRow.GetNode<Control>($"Req{row}");
            _cards[i] = (
                card,
                card.GetNode<Panel>("IconWell"),
                card.GetNode<TextureRect>("IconWell/Icon"),
                card.GetNode<Label>("Name"),
                card.GetNode<Label>("Count")
            );
        }

        CallDeferred(nameof(DeferredInit));
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_player)) _player.GetItem -= OnPlayerDataChanged;
    }

    private void DeferredInit()
    {
        _player = PlayerManager.Instance;
        if (_player == null || ConfigManager.Instance == null) return;

        _player.GetItem += OnPlayerDataChanged;
        RefreshDisplay();
    }

    private void OnPlayerDataChanged()
    {
        if (IsVisibleInTree()) CallDeferred(nameof(RefreshDisplay));
    }

    private RoofTent FindConfig() => FindConfigAt(currentLevel);
    private RoofTent FindNextConfig() => FindConfigAt(currentLevel + 1);
    private static RoofTent FindConfigAt(int level) =>
        ConfigManager.Instance?.roofTentList?.Find(tent => tent.Level == level);

    private void RefreshDisplay()
    {
        if (_player == null || ConfigManager.Instance == null) return;

        currentLevel = _player.TentLevel;
        RoofTent current = FindConfig();
        RoofTent target = FindNextConfig();
        bool hasNext = target != null;

        if (_levelBadgeLabel != null)
            _levelBadgeLabel.Text = $"Lv.{currentLevel}";
        if (_summaryValue != null)
            _summaryValue.Text = $"Lv.{currentLevel} / {MaxTentLevel}";
        if (_summaryProgress != null)
        {
            _summaryProgress.MaxValue = MaxTentLevel;
            _summaryProgress.Value = Mathf.Clamp(currentLevel, 0, MaxTentLevel);
        }

        _lvCaption.Text = hasNext ? "扩建等级" : "当前等级";
        _level.Text = $"Lv.{currentLevel}";
        _nextLevel.Visible = _levelArrow.Visible = hasNext;
        if (hasNext) _nextLevel.Text = $"Lv.{target.Level}";
        _descLabel.Text = hasNext
            ? "加固防风帆布帐篷，提升每日体力上限与睡眠回复。"
            : "帐篷已达最高等级，提供最佳体力上限与睡眠回复。";

        string iconName = hasNext ? target.Icon : current?.Icon;
        _tentTexture.Texture = string.IsNullOrEmpty(iconName) ? null
            : WarehouseItem.GetFittedIcon(GD.Load<Texture2D>($"res://Assets/Images/Base/{iconName}.png"));

        RefreshStats(current, target);
        RefreshRequirements(target);
    }

    private void RefreshStats(RoofTent current, RoofTent target)
    {
        SetStat(0, current?.RoofStamina, target?.RoofStamina);
        SetStat(1, current?.ExploreStamina, target?.ExploreStamina);
        SetStat(2, current?.HpRecover, target?.HpRecover, "%");
    }

    private void SetStat(int index, int? current, int? target, string unit = "")
    {
        var row = _stats[index];
        int curVal = current ?? 0;
        row.Current.Text = current.HasValue ? $"{curVal}{unit}" : "—";

        bool hasNext = target.HasValue;
        row.Arrow.Visible = hasNext;
        row.Next.Visible = hasNext;
        row.DeltaBox.Visible = hasNext;

        if (hasNext)
        {
            int nextVal = target.Value;
            row.Next.Text = $"{nextVal}{unit}";
            row.Delta.Text = $"+{Mathf.Max(0, nextVal - curVal)}{unit}";
        }
    }

    private void RefreshRequirements(RoofTent target)
    {
        bool hasNext = target != null;
        _reqHeading.Visible = hasNext;
        _reqRow.Visible = hasNext;
        _maxTip.Visible = !hasNext;

        _upgrade.Disabled = !hasNext;
        _upgrade.Material = hasNext ? null : _disabledActionMaterial;
        _upgradeLabel.Text = hasNext ? "升级帐篷 »" : "已满级";

        if (!hasNext) return;

        for (int i = 0; i < _cards.Length; i++)
        {
            var card = _cards[i];
            int itemId = i < (target.ItemID?.Count ?? 0) ? target.ItemID[i] : 0;
            int need = i < (target.ItemNum?.Count ?? 0) ? target.ItemNum[i] : 0;
            card.Card.Visible = itemId > 0 && need > 0;
            if (!card.Card.Visible) continue;

            int have = GetItemHave(itemId);
            bool lacking = have < need;
            card.Icon.Texture = UIManager.GetMaterialIcon(itemId);
            card.Name.Text = GetItemName(itemId);
            card.Count.Text = $"{have} / {need}";
            card.Count.AddThemeColorOverride("font_color", lacking ? InsufficientColor : ValueColor);
            card.Well.AddThemeStyleboxOverride("panel", lacking ? _wellLackingStyle : _wellNormalStyle);
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && _player != null && IsVisibleInTree())
            RefreshDisplay();
    }

    private static string GetItemName(int itemID)
    {
        if (itemID == 10015) return "建设体力";

        if (itemID < 10000)
        {
            var itemDic = ConfigManager.Instance?.itemDic;
            return itemDic != null && itemDic.ContainsKey(itemID) ? itemDic[itemID].Name : "";
        }

        var effectDic = ConfigManager.Instance?.effectTypeDic;
        return effectDic != null && effectDic.ContainsKey(itemID) ? effectDic[itemID].Type : "";
    }

    private static int GetItemHave(int itemID)
    {
        if (PlayerManager.Instance == null) return 0;
        if (itemID < 10000) return PlayerManager.Instance.GetItemCount(itemID);

        return itemID switch
        {
            10001 => (int)PlayerManager.Instance.Hp,
            10002 => (int)PlayerManager.Instance.MaxHp,
            10003 => PlayerManager.Instance.Strength,
            10004 => PlayerManager.Instance.Agility,
            10005 => PlayerManager.Instance.Intelligence,
            10015 => PlayerManager.Instance.BaseStamina,
            10016 => PlayerManager.Instance.ExploreStamina,
            _ => 0
        };
    }

    private void OnUpgradePressed() => ApplyUpgrade();

    private void ApplyUpgrade(int? expectedLevel = null)
    {
        if (UIManager.Instance?.BlockNightUpgrade() == true) return;
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;

        currentLevel = PlayerManager.Instance.TentLevel;
        if (expectedLevel.HasValue && expectedLevel != currentLevel) return;
        var cfg = FindNextConfig();
        if (cfg == null)
        {
            UIManager.Instance.ShowCommonTips2("帐篷已达最高等级，无法升级");
            return;
        }

        if (cfg.ItemID != null && cfg.ItemNum != null)
        {
            for (int i = 0; i < cfg.ItemID.Count; i++)
            {
                int itemID = cfg.ItemID[i];
                int need = i < cfg.ItemNum.Count ? cfg.ItemNum[i] : 0;
                if (GetItemHave(itemID) < need)
                {
                    UIManager.Instance.ShowCommonTips2("升级材料不足");
                    return;
                }
            }
        }

        if (!expectedLevel.HasValue)
        {
            int level = currentLevel;
            UIManager.Instance.ShowFurnitureUpgrade(FurnitureActivityPopup.UpgradeTarget.Tent, () =>
            {
                if (IsInstanceValid(this) && IsInsideTree()) ApplyUpgrade(level);
            });
            return;
        }

        if (cfg.ItemID != null && cfg.ItemNum != null)
        {
            for (int i = 0; i < cfg.ItemID.Count; i++)
            {
                int itemID = cfg.ItemID[i];
                int need = i < cfg.ItemNum.Count ? cfg.ItemNum[i] : 0;
                if (itemID == 0 || need == 0) continue;

                if (itemID < 10000)
                    PlayerManager.Instance.RemoveItem(itemID, need);
                else
                    PlayerManager.Instance.AddItem(itemID, -need);
            }
        }

        PlayerManager.Instance.SetTentLevel(cfg.Level);
        RefreshDisplay();
    }

    private static StyleBoxFlat MakeWellStyle(Color bg, Color border) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthLeft = 2,
        BorderWidthTop = 2,
        BorderWidthRight = 2,
        BorderWidthBottom = 2,
        CornerRadiusTopLeft = 12,
        CornerRadiusTopRight = 12,
        CornerRadiusBottomLeft = 12,
        CornerRadiusBottomRight = 12
    };
}
