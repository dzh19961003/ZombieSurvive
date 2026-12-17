using Godot;
using MyProject;

public partial class TentUpgradeUI : Control
{
    [Export] private ShaderMaterial _disabledActionMaterial;

    private int currentLevel;
    private PlayerManager _player;
    private TextureRect _tentTexture;
    private Label _level;
    private Label _nextLevel;
    private TextureRect _levelArrow;
    private Button _upgrade;
    private Control _requirements;
    private readonly (Label Current, Label Next, TextureRect Arrow)[] _stats = new (Label, Label, TextureRect)[3];
    private readonly (Control Card, TextureRect Icon, Label Name, Label Count)[] _cards = new (Control, TextureRect, Label, Label)[3];

    public override void _Ready()
    {
        _tentTexture = GetNode<TextureRect>("%TentTexture");
        _level = GetNode<Label>("%LvCur");
        _nextLevel = GetNode<Label>("%LvNext");
        _levelArrow = GetNode<TextureRect>("%LevelArrow");
        _requirements = GetNode<Control>("%Requirements");
        _upgrade = GetNode<Button>("%UpgradeBtn");
        _upgrade.Pressed += OnUpgradePressed;
        GetNode<Button>("%CloseBtn").Pressed += () => UIManager.Instance.HideUI(Paths.TentUI);

        for (int i = 0; i < _stats.Length; i++)
        {
            int row = i + 1;
            _stats[i] = (GetNode<Label>($"%Current{row}"), GetNode<Label>($"%Next{row}"),
                GetNode<TextureRect>($"%Arrow{row}"));
            var card = _requirements.GetNode<Control>($"Cards/Req{row}");
            _cards[i] = (card, card.GetNode<TextureRect>("Icon"), card.GetNode<Label>("Name"), card.GetNode<Label>("Count"));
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

        _level.Text = $"Lv.{currentLevel}";
        _nextLevel.Visible = _levelArrow.Visible = target != null;
        if (target != null) _nextLevel.Text = $"Lv.{target.Level}";
        _tentTexture.Texture = string.IsNullOrEmpty(current?.Icon) ? null
            : WarehouseItem.GetFittedIcon(GD.Load<Texture2D>($"res://Assets/Images/Base/{current.Icon}.png"));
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
        row.Current.Text = current.HasValue ? $"{current}{unit}" : "—";
        row.Arrow.Visible = target.HasValue;
        row.Next.Text = target.HasValue ? $"{target}{unit}" : "最高级";
    }

    private void RefreshRequirements(RoofTent target)
    {
        _requirements.Visible = target != null;
        _upgrade.Disabled = target == null;
        _upgrade.Material = target == null ? _disabledActionMaterial : null;
        _upgrade.Text = target == null ? "最高级" : "升级帐篷";

        for (int i = 0; i < _cards.Length; i++)
        {
            var card = _cards[i];
            int itemId = i < (target?.ItemID?.Count ?? 0) ? target.ItemID[i] : 0;
            int need = i < (target?.ItemNum?.Count ?? 0) ? target.ItemNum[i] : 0;
            card.Card.Visible = itemId > 0 && need > 0;
            if (!card.Card.Visible) continue;

            int have = GetItemHave(itemId);
            card.Icon.Texture = UIManager.GetMaterialIcon(itemId);
            card.Name.Text = GetItemName(itemId);
            card.Count.Text = $"{have} / {need}";
            card.Count.AddThemeColorOverride("font_color", have < need ? Color.FromHtml("#ffaba0") : Color.FromHtml("#b5d2e9"));
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationVisibilityChanged && _player != null && IsVisibleInTree())
            RefreshDisplay();
    }

    private string GetItemName(int itemID)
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

    private int GetItemHave(int itemID)
    {
        if (PlayerManager.Instance == null) return 0;

        if (itemID < 10000) return PlayerManager.Instance.GetItemCount(itemID);

        switch (itemID)
        {
            case 10001: return (int)PlayerManager.Instance.Hp;
            case 10002: return (int)PlayerManager.Instance.MaxHp;
            case 10003: return PlayerManager.Instance.Strength;
            case 10004: return PlayerManager.Instance.Agility;
            case 10005: return PlayerManager.Instance.Intelligence;
            case 10015: return PlayerManager.Instance.BaseStamina;
            case 10016: return PlayerManager.Instance.ExploreStamina;
            default: return 0;
        }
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

        // 校验所有材料是否充足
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

        // 扣材料（物品 + 属性类）
        if (cfg.ItemID != null && cfg.ItemNum != null)
        {
            for (int i = 0; i < cfg.ItemID.Count; i++)
            {
                int itemID = cfg.ItemID[i];
                int need = i < cfg.ItemNum.Count ? cfg.ItemNum[i] : 0;
                if (itemID == 0 || need == 0) continue;

                if (itemID < 10000)
                {
                    PlayerManager.Instance.RemoveItem(itemID, need);
                }
                else
                {
                    // 属性类（10000+）：通过 AddItem 扣减
                    PlayerManager.Instance.AddItem(itemID, -need);
                }
            }
        }

        PlayerManager.Instance.SetTentLevel(cfg.Level);

        RefreshDisplay();
    }
}
