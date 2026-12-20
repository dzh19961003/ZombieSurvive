using Godot;
using System.Collections.Generic;
using System.Linq;
using MyProject;

public partial class WSMakeUI : Control
{
    [Export] public BaseButton make;
    [Export] public BaseButton cook;
    [Export] public BaseButton disassemb;
    [Export] private ShaderMaterial _disabledActionMaterial;

    private const int StaminaPropID = 10015;
    private const int CookUnlockLevel = 3;
    private const int DecomposeUnlockLevel = 5;

    private static readonly Color ActiveTabTextColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color InactiveTabTextColor = new(0.475f, 0.675f, 0.788f, 1f);
    private static readonly Color LockedColor = new(0.486f, 0.620f, 0.722f, 1f);
    private static readonly Color ValueColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color InsufficientColor = new(1f, 0.478f, 0.412f, 1f);

    private enum TabType { Make = 0, Cook = 1, Decompose = 2 }
    private TabType currentTab = TabType.Make;

    private StyleBoxTexture _subTabActiveStyle;
    private StyleBoxTexture _subTabInactiveStyle;
    private Texture2D _staminaTex;

    private Label _headingLabel;
    private Button _showAll;
    private ScrollContainer _recipeScroll;
    private bool _refreshPending;
    private VBoxContainer _recipeList;
    private Button _rowTemplate;

    private Control _detailInfo;
    private Label _detailTip;
    private TextureRect _detailIcon;
    private Label _detailName;
    [Export] private WarehouseDetails _preview;
    private Label _detailSummary;
    private Label _detailStats;
    private Button _itemHelp;
    private Control _effort;
    private Control _effortDivider;
    private HBoxContainer _costs;
    private Label _staminaCount;
    private Button _actionBtn;
    private Label _actionLabel;

    private RoofWorkstationItem _selectedCfg;
    private readonly List<Button> _rows = new();
    private readonly List<RoofWorkstationItem> _rowCfgs = new();

    public override void _Ready()
    {
        var tabSelTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/building/warehouse/tabSelectedl.png");
        var tabUnselTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/inset.png");
        _subTabActiveStyle = MakeNineStyle(tabSelTex, 18);
        _subTabInactiveStyle = MakeNineStyle(tabUnselTex, 18);
        _staminaTex = UIManager.GetMaterialIcon(StaminaPropID);

        _headingLabel = GetNode<Label>("HeadingWrap/Heading");
        _detailInfo = GetNode<Control>("DetailCard/DetailInfo");
        _detailTip = GetNode<Label>("DetailCard/DetailTip");
        var identity = _detailInfo.GetNode<Control>("Overview/Identity");
        _detailIcon = identity.GetNode<TextureRect>("DetailIconBox/Icon");
        _detailName = identity.GetNode<Label>("Copy/Title/DetailName");
        _detailSummary = identity.GetNode<Label>("Copy/DetailSummary");
        _detailStats = _detailInfo.GetNode<Label>("Overview/DetailStats");
        _costs = _detailInfo.GetNode<HBoxContainer>("Costs");
        _itemHelp = identity.GetNode<Button>("DetailIconBox/ItemHelp");
        _itemHelp.Pressed += () =>
        {
            if (_selectedCfg != null) _preview.OpenPreview(_selectedCfg.ItemID);
        };
        _actionBtn = GetNode<Button>("DetailCard/ActionBtn");
        _actionLabel = _actionBtn.GetNode<Label>("Content/Label");
        _effort = _actionBtn.GetNode<Control>("Content/Effort");
        _effortDivider = _actionBtn.GetNode<Control>("Content/Divider");
        _effort.GetNode<TextureRect>("Stamina").Texture = _staminaTex;
        _staminaCount = _effort.GetNode<Label>("StaminaCount");

        _recipeList = GetNode<VBoxContainer>("ListShell/RecipeScroll/RecipeList");
        _rowTemplate = GetNode<Button>("ListShell/RecipeScroll/RecipeList/RowTemplate");
        _rowTemplate.Hide();

        if (make != null) make.Pressed += () => SwitchTab(TabType.Make);
        if (cook != null) cook.Pressed += () => SwitchTab(TabType.Cook);
        if (disassemb != null) disassemb.Pressed += () => SwitchTab(TabType.Decompose);
        if (_actionBtn != null) _actionBtn.Pressed += OnActionPressed;

        _recipeScroll = GetNode<ScrollContainer>("ListShell/RecipeScroll");
        _recipeScroll.GuiInput += OnScrollGuiInput;
        _showAll = GetNode<Button>("HeadingWrap/ShowAll");
        var empty = new StyleBoxEmpty();
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            _showAll.AddThemeStyleboxOverride(state, empty);
        _showAll.Draw += DrawShowAllCheck;
        _showAll.Toggled += _ => ResetList();

        VisibilityChanged += OnVisibilityChanged;
        CallDeferred(nameof(DeferredInit));
    }

    private void DrawShowAllCheck()
    {
        var origin = new Vector2(6, (_showAll.Size.Y - 36) / 2);
        var box = new Rect2(origin, new Vector2(36, 36));
        var cyan = new Color("#7ee3f2");
        _showAll.DrawRect(box, _showAll.ButtonPressed ? cyan : InactiveTabTextColor, false, 3);
        if (_showAll.ButtonPressed)
            _showAll.DrawPolyline(new[] { origin + new Vector2(6, 17), origin + new Vector2(15, 26),
                origin + new Vector2(30, 9) }, cyan, 5, true);
    }

    public override void _ExitTree()
    {
        if (PlayerManager.Instance != null)
            PlayerManager.Instance.GetItem -= OnPlayerDataChanged;
        VisibilityChanged -= OnVisibilityChanged;
    }

    private void DeferredInit()
    {
        if (ConfigManager.Instance == null)
        {
            GD.PrintErr("[WSMakeUI] ConfigManager 未就绪");
            return;
        }
        if (PlayerManager.Instance != null)
            PlayerManager.Instance.GetItem += OnPlayerDataChanged;

        RefreshTabLocks();
        if (!IsTabUnlocked(currentTab)) currentTab = TabType.Make;
        SwitchTab(currentTab);
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
        {
            _preview?.Hide();
            return;
        }
        if (_showAll == null) return;
        RefreshTabLocks();
        RefreshRows();
    }

    private void OnPlayerDataChanged()
    {
        if (_refreshPending || !IsVisibleInTree()) return;
        _refreshPending = true;
        CallDeferred(nameof(RefreshAfterInventoryChange));
    }

    private void RefreshAfterInventoryChange()
    {
        _refreshPending = false;
        if (!IsVisibleInTree()) return;
        RefreshTabLocks();
        RefreshRows();
    }

    private bool IsTabUnlocked(TabType tab)
    {
        if (PlayerManager.Instance == null)
            return tab == TabType.Make;

        int stationLevel = PlayerManager.Instance.WorkStationLevel;
        return tab switch
        {
            TabType.Cook => stationLevel >= CookUnlockLevel,
            TabType.Decompose => stationLevel >= DecomposeUnlockLevel,
            _ => true
        };
    }

    private void RefreshTabLocks()
    {
        RefreshTabStyle(make, TabType.Make);
        RefreshTabStyle(cook, TabType.Cook, CookUnlockLevel);
        RefreshTabStyle(disassemb, TabType.Decompose, DecomposeUnlockLevel);
    }

    private void RefreshTabStyle(BaseButton button, TabType tab, int unlockLevel = 0)
    {
        if (button == null) return;
        bool unlocked = IsTabUnlocked(tab);
        bool selected = unlocked && currentTab == tab;
        var style = selected ? _subTabActiveStyle : _subTabInactiveStyle;

        if (button is Button btn)
        {
            btn.AddThemeStyleboxOverride("normal", style);
            btn.AddThemeStyleboxOverride("hover", style);
            btn.AddThemeStyleboxOverride("pressed", style);
            btn.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        }

        var content = button.GetNode<Control>("Content");
        var icon = content.GetNode<TextureRect>("Icon");
        icon.Visible = unlocked;
        icon.SelfModulate = selected ? Colors.White : new Color(0.68f, 0.82f, 0.93f);

        var label = content.GetNode<Label>("Label");
        label.AddThemeColorOverride("font_color",
            !unlocked ? LockedColor : selected ? ActiveTabTextColor : InactiveTabTextColor);

        if (unlockLevel == 0) return;
        content.GetNode<TextureRect>("Lock").Visible = !unlocked;
        var level = content.GetNode<Label>("Lv");
        level.Visible = !unlocked;
        level.Text = $"Lv.{unlockLevel}";
    }

    private void SwitchTab(TabType tab)
    {
        if (!IsTabUnlocked(tab))
        {
            UIManager.Instance?.ShowCommonTips2("工作台等级不足");
            return;
        }
        currentTab = tab;
        if (_headingLabel != null)
        {
            _headingLabel.Text = currentTab switch
            {
                TabType.Cook => "烹饪食谱",
                TabType.Decompose => "拆解列表",
                _ => "制作配方"
            };
        }

        RefreshTabLocks();
        ResetList();
    }

    private void ResetList()
    {
        _selectedCfg = null;
        _recipeScroll.ScrollVertical = 0;
        RefreshRows();
    }

    private void RefreshRows()
    {
        if (ConfigManager.Instance == null) return;
        var all = ConfigManager.Instance.roofWorkstationItemList;
        if (all == null) return;

        foreach (var child in _recipeList.GetChildren())
        {
            if (child == _rowTemplate) continue;
            _recipeList.RemoveChild(child);
            child.QueueFree();
        }
        _rows.Clear();
        _rowCfgs.Clear();

        IEnumerable<RoofWorkstationItem> rows = currentTab switch
        {
            TabType.Make => all.Where(r => r.Type == 1),
            TabType.Cook => all.Where(r => r.Type == 2),
            TabType.Decompose => all.Where(r => r.GetID != null && r.GetID.Count > 0),
            _ => all
        };

        if (currentTab == TabType.Decompose)
        {
            rows = _showAll.ButtonPressed
                ? rows.OrderByDescending(IsRowAvailable)
                : rows.Where(IsRowAvailable);
        }
        else
        {
            var player = PlayerManager.Instance;
            bool HasRequiredLevel(RoofWorkstationItem cfg) => cfg.Level <= (player?.TotalMakeLevel ?? 1);
            bool IsPinnedTool(RoofWorkstationItem cfg) => currentTab == TabType.Make && IsToolRecipe(cfg);

            var ordered = rows.Where(cfg => IsPinnedTool(cfg)
                    ? IsToolRecipeVisible(cfg, player)
                    : _showAll.ButtonPressed || HasRequiredLevel(cfg))
                .OrderByDescending(IsPinnedTool);
            rows = _showAll.ButtonPressed ? ordered.ThenByDescending(HasRequiredLevel) : ordered;
        }
        foreach (var cfg in rows)
        {
            var row = (Button)_rowTemplate.Duplicate();
            _recipeList.AddChild(row);
            FillRow(row, cfg);
            row.Pressed += () => SelectRow(cfg);
            row.Show();
            _rows.Add(row);
            _rowCfgs.Add(cfg);
        }

        if (_selectedCfg == null || !_rowCfgs.Contains(_selectedCfg))
            _selectedCfg = _rowCfgs.FirstOrDefault();
        RefreshSelectionMark();
        RefreshDetailPanel();
    }

    private void FillRow(Button row, RoofWorkstationItem cfg)
    {
        var player = PlayerManager.Instance;
        bool dismantle = currentTab == TabType.Decompose;
        bool locked = !dismantle && cfg.Level > (player?.TotalMakeLevel ?? 1);
        var nameLabel = row.GetNode<Label>("Name");
        var arrow = row.GetNode<Label>("Arrow");
        var materials = row.GetNode<Control>("Materials");
        var owned = row.GetNode<Panel>("Owned");
        var effort = row.GetNode<Control>("Slot3");
        var lockHint = row.GetNode<Control>("Locked");

        row.GetNode<TextureRect>("IconBox/Icon").Texture = UIManager.GetMaterialIcon(cfg.ItemID);
        if (dismantle) nameLabel.OffsetRight = arrow.OffsetLeft - 6;
        SetItemTitle(nameLabel, cfg.ItemID, 33);
        nameLabel.AddThemeColorOverride("font_color", locked ? LockedColor : ValueColor);
        arrow.Visible = owned.Visible = dismantle;
        row.GetNode<ColorRect>("Sep").Visible = !dismantle;
        row.GetNode<Control>("CostDivider").Visible = effort.Visible = !locked && !dismantle && cfg.Stamina > 0;
        materials.Visible = !locked;
        lockHint.Visible = locked;
        if (locked)
        {
            lockHint.GetNode<Label>("LockTip").Text = $"需制作等级 Lv.{cfg.Level}";
            return;
        }

        var ids = dismantle ? cfg.GetID : cfg.MaterialID;
        var amounts = dismantle ? cfg.GetNum : cfg.MaterialNum;
        for (int i = 0; i < materials.GetChildCount(); i++)
        {
            var slot = materials.GetChild<Control>(i);
            slot.Visible = i < (ids?.Count ?? 0);
            if (!slot.Visible) continue;
            int amount = i < (amounts?.Count ?? 0) ? amounts[i] : 0;
            bool enough = dismantle || (player?.GetItemCount(ids[i]) ?? 0) >= amount;
            SetSlot(slot, UIManager.GetMaterialIcon(ids[i]), amount, enough);
        }

        if (dismantle)
        {
            int have = player?.GetItemCount(cfg.ItemID) ?? 0;
            var ownedLabel = owned.GetNode<Label>("Label");
            WarehouseItem.SetFittedText(ownedLabel, $"拥有 ×{have}", owned.Size.X - 16, 26, 14);
            ownedLabel.AddThemeColorOverride("font_color", have > 0 ? ValueColor : LockedColor);
        }
        else if (effort.Visible)
        {
            SetSlot(effort, _staminaTex, cfg.Stamina, (player?.BaseStamina ?? 0) >= cfg.Stamina);
        }
    }

    private static void SetSlot(Control slot, Texture2D texture, int amount, bool enough)
    {
        slot.GetNode<TextureRect>("Icon").Texture = texture;
        var count = slot.GetNode<Label>("Count");
        count.Text = $"×{amount}";
        count.AddThemeColorOverride("font_color", enough ? ValueColor : InsufficientColor);
    }

    private bool IsRowAvailable(RoofWorkstationItem cfg)
    {
        if (cfg == null || PlayerManager.Instance == null || !IsTabUnlocked(currentTab)) return false;
        if (currentTab == TabType.Decompose)
            return PlayerManager.Instance.GetItemCount(cfg.ItemID) > 0;
        if (currentTab == TabType.Make && IsToolRecipe(cfg) && !IsToolRecipeVisible(cfg, PlayerManager.Instance))
            return false;

        if (cfg.Level > PlayerManager.Instance.TotalMakeLevel) return false;

        if (cfg.MaterialID != null)
        {
            for (int i = 0; i < cfg.MaterialID.Count; i++)
            {
                int need = (cfg.MaterialNum != null && i < cfg.MaterialNum.Count) ? cfg.MaterialNum[i] : 0;
                if (PlayerManager.Instance.GetItemCount(cfg.MaterialID[i]) < need) return false;
            }
        }

        return PlayerManager.Instance.BaseStamina >= cfg.Stamina;
    }

    private static bool IsToolRecipe(RoofWorkstationItem cfg) =>
        ConfigManager.Instance?.itemDic?.TryGetValue(cfg.ItemID, out var item) == true && Item.IsTool(item);

    private static bool IsToolRecipeVisible(RoofWorkstationItem cfg, PlayerManager player)
    {
        if (player == null || player.HasItem(cfg.ItemID)) return false;

        int requiredStationLevel = ConfigManager.Instance.itemDic[cfg.ItemID].Rarity switch
        {
            1 => 2,
            2 => 3,
            3 => 4,
            _ => 1
        };
        return player.WorkStationLevel >= requiredStationLevel;
    }

    private void SelectRow(RoofWorkstationItem cfg)
    {
        _selectedCfg = cfg;
        RefreshDetailPanel();
        RefreshSelectionMark();
    }

    private void RefreshDetailPanel()
    {
        if (_selectedCfg == null)
        {
            ClearSelection();
            return;
        }

        _detailTip.Visible = false;
        _detailInfo.Visible = true;
        _detailIcon.Texture = UIManager.GetMaterialIcon(_selectedCfg.ItemID);
        SetItemTitle(_detailName, _selectedCfg.ItemID, 36);
        RefreshItemStats(_selectedCfg.ItemID);
        RefreshCosts(_selectedCfg);

        _actionLabel.Text = currentTab switch
        {
            TabType.Decompose => "拆解 »",
            TabType.Cook => "烹饪 »",
            _ => "制作 »"
        };
        _actionBtn.Show();

        bool enabled = IsRowAvailable(_selectedCfg);
        _actionBtn.Disabled = !enabled;
        _actionBtn.Material = enabled ? null : _disabledActionMaterial;
    }

    private static void SetItemTitle(Label label, int id, int size)
    {
        var item = ConfigManager.Instance.itemDic[id];
        label.GetNode<ColorRect>("../RarityLine").Color = WarehouseItem.GetRarityStyle(item.Rarity).Accent;
        WarehouseItem.SetFittedText(label, item.Name, label.OffsetRight - label.OffsetLeft, size, 23);
    }

    private void RefreshItemStats(int id)
    {
        var config = ConfigManager.Instance;
        var item = config.itemDic[id];
        _detailStats.Text = "";
        _itemHelp.Visible = item.Type is 1 or 2 or 3;
        if (item.Type is 1 or 2)
        {
            string stat = item.Type == 1 ? "饱食度" : "生命值";
            _detailSummary.Text = $"{stat}回复：{item.Num:+0;-0;0}";
            if (config.stateDic.TryGetValue(item.BuffID, out var state))
                _detailStats.Text = state.Effect;
        }
        else if (PlayerManager.TryGetEquipment(id, out var equipment))
        {
            _detailSummary.Text = string.IsNullOrWhiteSpace(equipment.EffectDes) ? "无特殊效果" : equipment.EffectDes;
            var player = PlayerManager.Instance;
            if (equipment.Type == (int)EquipmentSlot.Weapon)
                _detailStats.Text = $"伤害：{WarehouseDetails.Number(player.GetWeaponDamage(equipment))}";
            else if (equipment.Type != (int)EquipmentSlot.Accessory)
                _detailStats.Text = $"护甲值：{WarehouseDetails.Number(player.GetEquipmentDefence(equipment))}";
        }
        else
        {
            _detailSummary.Text = Item.IsTool(item) ? "关键道具·探索使用" : "制作材料";
            _itemHelp.Hide();
        }
        _detailStats.Visible = !string.IsNullOrWhiteSpace(_detailStats.Text);
        _detailStats.AddThemeFontSizeOverride("font_size", item.Type == 3 ? 32 : 26);
    }

    private void RefreshCosts(RoofWorkstationItem cfg)
    {
        bool dismantle = currentTab == TabType.Decompose;
        bool usesStamina = !dismantle && cfg.Stamina > 0;
        _effort.Visible = _effortDivider.Visible = usesStamina;
        _staminaCount.Text = $"×{cfg.Stamina}";

        for (int i = 0; i < _costs.GetChildCount(); i++)
        {
            var slot = _costs.GetChild<HBoxContainer>(i);
            slot.Visible = dismantle ? i == 0 : i < (cfg.MaterialID?.Count ?? 0);
            if (!slot.Visible) continue;

            int id = dismantle ? cfg.ItemID : cfg.MaterialID[i];
            int need = dismantle ? 1 : cfg.MaterialNum[i];
            int owned = PlayerManager.Instance.GetItemCount(id);
            slot.TooltipText = GetItemName(id);
            var icon = slot.GetNode<TextureRect>("Icon");
            icon.Texture = UIManager.GetMaterialIcon(id);
            var count = slot.GetNode<Label>("Count");
            float width = slot.CustomMinimumSize.X - icon.CustomMinimumSize.X - slot.GetThemeConstant("separation");
            WarehouseItem.SetFittedText(count, $"×{owned}/{need}", width, 30, 14);
            count.AddThemeColorOverride("font_color", owned < need ? InsufficientColor : Colors.White);
        }
    }

    private void RefreshSelectionMark()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            if (row == null || !IsInstanceValid(row)) continue;
            var mark = row.GetNodeOrNull<Panel>("SelectMark");
            if (mark != null) mark.Visible = _rowCfgs[i] != null && _rowCfgs[i] == _selectedCfg;
        }
    }

    private void ClearSelection()
    {
        _selectedCfg = null;
        if (_detailTip != null)
        {
            _detailTip.Text = _rowCfgs.Count == 0 ? "暂无可用配方，勾选「展示所有」查看全部" : currentTab switch
            {
                TabType.Cook => "请在上方选择食谱",
                TabType.Decompose => "请在上方选择物品进行拆解",
                _ => "请在上方选择配方"
            };
            _detailTip.Visible = true;
        }
        if (_detailInfo != null) _detailInfo.Visible = false;
        if (_actionBtn != null)
        {
            _actionBtn.Disabled = true;
            _actionBtn.Hide();
        }
        RefreshSelectionMark();
    }

    private void OnScrollGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb
            && mb.ButtonIndex == MouseButton.Left
            && mb.Pressed
            && !mb.Canceled)
        {
            ClearSelection();
        }
    }

    private void OnActionPressed()
    {
        if (_selectedCfg == null) return;
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;
        var pm = PlayerManager.Instance;
        var cfg = _selectedCfg;

        if (currentTab == TabType.Make && IsToolRecipe(cfg) && !IsToolRecipeVisible(cfg, pm))
        {
            RefreshRows();
            return;
        }

        bool decompose = currentTab == TabType.Decompose;
        if (!decompose && cfg.Level > pm.TotalMakeLevel)
        {
            UIManager.Instance?.ShowCommonTips2("制作等级不足");
            return;
        }

        if (decompose)
        {
            if (pm.GetItemCount(cfg.ItemID) <= 0)
            {
                UIManager.Instance?.ShowCommonTips2($"未持有{GetItemName(cfg.ItemID)}，无法拆解");
                return;
            }
        }
        else if (cfg.MaterialID != null)
        {
            for (int i = 0; i < cfg.MaterialID.Count; i++)
            {
                int need = (cfg.MaterialNum != null && i < cfg.MaterialNum.Count) ? cfg.MaterialNum[i] : 0;
                if (pm.GetItemCount(cfg.MaterialID[i]) < need)
                {
                    UIManager.Instance?.ShowCommonTips2("制作材料不足");
                    return;
                }
            }
        }

        if (!decompose && pm.BaseStamina < cfg.Stamina)
        {
            UIManager.Instance?.ShowCommonTips2("体力不足");
            return;
        }

        bool cookMode = currentTab == TabType.Cook;
        var pickups = new List<(int ItemId, int Count)>();

        void AddOutput(int itemId, int count)
        {
            int before = pm.GetItemCount(itemId);
            pm.AddItem(itemId, count, showPickup: cookMode);
            int gained = pm.GetItemCount(itemId) - before;
            if (!decompose) GameManager.Instance?.Today.RecordItem(itemId, gained);
            if (!cookMode && gained > 0)
                pickups.Add((itemId, gained));
        }

        if (!decompose && cfg.Stamina > 0)
            PlayerManager.Instance.AddItem(StaminaPropID, -cfg.Stamina);

        if (decompose)
        {
            PlayerManager.Instance.RemoveItem(cfg.ItemID, 1);
            if (cfg.GetID != null)
            {
                for (int i = 0; i < cfg.GetID.Count; i++)
                {
                    int n = (cfg.GetNum != null && i < cfg.GetNum.Count) ? cfg.GetNum[i] : 0;
                    if (n > 0) AddOutput(cfg.GetID[i], n);
                }
            }
        }
        else
        {
            if (cfg.MaterialID != null)
            {
                for (int i = 0; i < cfg.MaterialID.Count; i++)
                {
                    int need = (cfg.MaterialNum != null && i < cfg.MaterialNum.Count) ? cfg.MaterialNum[i] : 0;
                    if (need > 0) PlayerManager.Instance.RemoveItem(cfg.MaterialID[i], need);
                }
            }
            AddOutput(cfg.ItemID, 1);
        }

        if (cookMode)
        {
            UIManager.Instance?.ShowFurnitureActivity(GameManager.HeroActivity.Workbench, "做饭中...");
        }
        else
        {
            GameManager.Instance?.RecordHeroActivity(GameManager.HeroActivity.Workbench);
            UIManager.Instance?.ShowWorkbenchActivity(decompose ? "拆解中..." : "制作中...", pickups,
                revealHalfway: !decompose);
        }

        GD.Print($"[WSMakeUI] {(decompose ? "拆解" : "制作")}：{GetItemName(cfg.ItemID)} 完成");

        OnPlayerDataChanged();
    }

    private static string GetItemName(int itemID)
    {
        var itemDic = ConfigManager.Instance?.itemDic;
        if (itemDic != null && itemDic.ContainsKey(itemID))
            return itemDic[itemID].Name;
        return $"ID{itemID}";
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
