using Godot;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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
    private const int DecomposeRowCount = 5;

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
    private VBoxContainer _recipeList;
    private Button _rowTemplate;

    private Control _detailInfo;
    private Label _detailTip;
    private TextureRect _detailIcon;
    private Label _detailName;
    private RichTextLabel _detailSummary;
    private Button _actionBtn;
    private Label _actionLabel;

    private RoofWorkstationItem _selectedCfg;
    private readonly List<Button> _rows = new();
    private readonly List<RoofWorkstationItem> _rowCfgs = new();
    private readonly Dictionary<Texture2D, Texture2D> _fittedIcons = new();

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
        _detailIcon = GetNode<TextureRect>("DetailCard/DetailInfo/DetailIconBox/Icon");
        _detailName = GetNode<Label>("DetailCard/DetailInfo/DetailName");
        _detailSummary = GetNode<RichTextLabel>("DetailCard/DetailInfo/DetailSummary");
        _actionBtn = GetNode<Button>("DetailCard/ActionBtn");
        _actionLabel = GetNode<Label>("DetailCard/ActionBtn/Label");

        _recipeList = GetNode<VBoxContainer>("ListShell/RecipeScroll/RecipeList");
        _rowTemplate = GetNode<Button>("ListShell/RecipeScroll/RecipeList/RowTemplate");
        _rowTemplate.Hide();

        if (make != null) make.Pressed += () => SwitchTab(TabType.Make);
        if (cook != null) cook.Pressed += () => SwitchTab(TabType.Cook);
        if (disassemb != null) disassemb.Pressed += () => SwitchTab(TabType.Decompose);
        if (_actionBtn != null) _actionBtn.Pressed += OnActionPressed;

        var recipeScroll = GetNode<ScrollContainer>("ListShell/RecipeScroll");
        recipeScroll.GuiInput += OnScrollGuiInput;

        VisibilityChanged += OnVisibilityChanged;
        CallDeferred(nameof(DeferredInit));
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
        if (!Visible) return;
        RefreshTabLocks();
        RefreshRows();
        RefreshDetailPanel();
    }

    private void OnPlayerDataChanged()
    {
        CallDeferred(nameof(RefreshTabLocks));
        CallDeferred(nameof(RefreshRows));
        CallDeferred(nameof(RefreshDetailPanel));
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

        _selectedCfg = null;
        RefreshTabLocks();
        RefreshRows();

        // 默认选中第一条有效配方，便于直接查看与制作
        var firstCfg = _rowCfgs.FirstOrDefault(c => c != null);
        if (firstCfg != null)
            SelectRow(firstCfg);
        else
            ClearSelection();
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

        if (currentTab == TabType.Decompose)
        {
            while (_rows.Count < DecomposeRowCount)
            {
                var row = (Button)_rowTemplate.Duplicate();
                _recipeList.AddChild(row);
                FillEmptyRow(row);
                row.Show();
                _rows.Add(row);
                _rowCfgs.Add(null);
            }
        }

        RefreshSelectionMark();
    }

    private void FillRow(Button row, RoofWorkstationItem cfg)
    {
        row.Disabled = false;

        var iconBox = row.GetNode<Panel>("IconBox");
        var icon = row.GetNode<TextureRect>("IconBox/Icon");
        var nameLabel = row.GetNode<Label>("Name");
        var sep = row.GetNode<ColorRect>("Sep");
        var arrow = row.GetNode<Label>("Arrow");
        var costDivider = row.GetNode<Control>("CostDivider");
        var lockTip = row.GetNode<Label>("LockTip");
        var owned = row.GetNode<Panel>("Owned");

        row.GetNode<Panel>("SelectMark").Visible = false;
        iconBox.Visible = true;
        nameLabel.Visible = true;
        sep.Visible = false;
        arrow.Visible = false;
        costDivider.Visible = false;
        lockTip.Visible = false;
        owned.Visible = false;

        icon.Texture = GetFittedItemIcon(cfg.ItemID);
        nameLabel.Text = GetItemName(cfg.ItemID);
        nameLabel.OffsetRight = 340f;

        if (currentTab == TabType.Decompose)
        {
            arrow.Visible = true;
            sep.Visible = true;
            nameLabel.OffsetRight = arrow.OffsetLeft - 6f;

            var getIDs = cfg.GetID ?? new List<int>();
            var getNums = cfg.GetNum ?? new List<int>();
            for (int i = 0; i < 2; i++)
            {
                bool has = i < getIDs.Count;
                int num = (has && i < getNums.Count) ? getNums[i] : 0;
                SetSlot(row, i, has, has ? UIManager.GetMaterialIcon(getIDs[i]) : null, $"×{num}", ValueColor);
            }
            SetSlot(row, 2, false, null, "", ValueColor);

            int have = PlayerManager.Instance?.GetItemCount(cfg.ItemID) ?? 0;
            owned.Visible = true;
            var ownedLabel = owned.GetNode<Label>("Label");
            ownedLabel.Text = $"拥有 ×{have}";
            ownedLabel.AddThemeColorOverride("font_color", have > 0 ? ValueColor : LockedColor);
            return;
        }

        sep.Visible = true;
        int totalMakeLevel = (PlayerManager.Instance?.WorkStationLevel ?? 1) + (PlayerManager.Instance?.PlayerMakeLevel ?? 0);
        if (cfg.Level > totalMakeLevel)
        {
            lockTip.Visible = true;
            lockTip.Text = $"需总制作等级 Lv.{cfg.Level}";
            nameLabel.AddThemeColorOverride("font_color", LockedColor);
            SetSlot(row, 0, false, null, "", ValueColor);
            SetSlot(row, 1, false, null, "", ValueColor);
            SetSlot(row, 2, false, null, "", ValueColor);
            return;
        }

        nameLabel.AddThemeColorOverride("font_color", ValueColor);

        var mats = cfg.MaterialID ?? new List<int>();
        var matNums = cfg.MaterialNum ?? new List<int>();
        for (int i = 0; i < 2; i++)
        {
            if (i >= mats.Count)
            {
                SetSlot(row, i, false, null, "", ValueColor);
                continue;
            }
            int need = i < matNums.Count ? matNums[i] : 0;
            bool enough = (PlayerManager.Instance?.GetItemCount(mats[i]) ?? 0) >= need;
            SetSlot(row, i, true, UIManager.GetMaterialIcon(mats[i]), $"×{need}", enough ? ValueColor : InsufficientColor);
        }

        int stamina = PlayerManager.Instance?.BaseStamina ?? 0;
        costDivider.Visible = cfg.Stamina > 0;
        SetSlot(row, 2, cfg.Stamina > 0, _staminaTex, $"×{cfg.Stamina}", stamina >= cfg.Stamina ? ValueColor : InsufficientColor);
    }

    private static void SetSlot(Button row, int index, bool visible, Texture2D tex, string numText, Color numColor)
    {
        var slot = row.GetNode<Control>($"Slot{index + 1}");
        slot.Visible = visible;
        if (!visible) return;

        slot.GetNode<TextureRect>("Icon").Texture = tex;
        var count = slot.GetNode<Label>("Count");
        count.Text = numText;
        count.AddThemeColorOverride("font_color", numColor);
    }

    private static void FillEmptyRow(Button row)
    {
        row.Disabled = true;
        row.MouseDefaultCursorShape = CursorShape.Arrow;
        row.GetNode<Panel>("SelectMark").Visible = false;
        row.GetNode<Panel>("IconBox").Visible = false;
        row.GetNode<Label>("Name").Visible = false;
        row.GetNode<ColorRect>("Sep").Visible = false;
        row.GetNode<Label>("Arrow").Visible = false;
        row.GetNode<Control>("CostDivider").Visible = false;
        row.GetNode<Label>("LockTip").Visible = false;
        row.GetNode<Panel>("Owned").Visible = false;
        row.GetNode<Control>("Slot1").Visible = false;
        row.GetNode<Control>("Slot2").Visible = false;
        row.GetNode<Control>("Slot3").Visible = false;
    }

    private bool IsRowAvailable(RoofWorkstationItem cfg)
    {
        if (cfg == null || PlayerManager.Instance == null) return false;
        if (cfg.Level > PlayerManager.Instance.WorkStationLevel + PlayerManager.Instance.PlayerMakeLevel) return false;

        if (currentTab == TabType.Decompose)
        {
            if (PlayerManager.Instance.GetItemCount(cfg.ItemID) <= 0) return false;
        }
        else if (cfg.MaterialID != null)
        {
            for (int i = 0; i < cfg.MaterialID.Count; i++)
            {
                int need = (cfg.MaterialNum != null && i < cfg.MaterialNum.Count) ? cfg.MaterialNum[i] : 0;
                if (PlayerManager.Instance.GetItemCount(cfg.MaterialID[i]) < need) return false;
            }
        }

        return PlayerManager.Instance.BaseStamina >= cfg.Stamina;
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
        _detailIcon.Texture = GetFittedItemIcon(_selectedCfg.ItemID);
        _detailName.Text = GetItemName(_selectedCfg.ItemID);
        _detailSummary.Text = BuildDetailSummary(_selectedCfg);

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

    private string BuildDetailSummary(RoofWorkstationItem cfg)
    {
        int totalMakeLevel = (PlayerManager.Instance?.WorkStationLevel ?? 1) + (PlayerManager.Instance?.PlayerMakeLevel ?? 0);
        if (currentTab != TabType.Decompose && cfg.Level > totalMakeLevel)
            return $"[color=#7c9eb8]需总制作等级 Lv.{cfg.Level} 解锁[/color]";

        var sb = new StringBuilder();
        if (currentTab == TabType.Decompose)
        {
            sb.Append("产出：");
            var getIDs = cfg.GetID ?? new List<int>();
            var getNums = cfg.GetNum ?? new List<int>();
            for (int i = 0; i < getIDs.Count; i++)
            {
                int num = i < getNums.Count ? getNums[i] : 0;
                if (num <= 0) continue;
                if (i > 0) sb.Append(" · ");
                sb.Append($"{GetItemName(getIDs[i])}×{num}");
            }
            if (cfg.Stamina > 0)
            {
                bool stamOk = (PlayerManager.Instance?.BaseStamina ?? 0) >= cfg.Stamina;
                string col = stamOk ? "#9ec8e0" : "#ff7a69";
                sb.Append($" · [color={col}]体力×{cfg.Stamina}[/color]");
            }
            return sb.ToString();
        }

        sb.Append("消耗：");
        var mats = cfg.MaterialID ?? new List<int>();
        var matNums = cfg.MaterialNum ?? new List<int>();
        for (int i = 0; i < mats.Count; i++)
        {
            int need = i < matNums.Count ? matNums[i] : 0;
            if (need <= 0) continue;
            bool ok = (PlayerManager.Instance?.GetItemCount(mats[i]) ?? 0) >= need;
            if (i > 0) sb.Append(" · ");
            sb.Append(ok
                ? $"{GetItemName(mats[i])}×{need}"
                : $"[color=#ff7a69]{GetItemName(mats[i])}×{need}[/color]");
        }
        if (cfg.Stamina > 0)
        {
            bool stamOk = (PlayerManager.Instance?.BaseStamina ?? 0) >= cfg.Stamina;
            if (mats.Count > 0) sb.Append(" · ");
            sb.Append(stamOk
                ? $"体力×{cfg.Stamina}"
                : $"[color=#ff7a69]体力×{cfg.Stamina}[/color]");
        }
        return sb.ToString();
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
            _detailTip.Text = currentTab switch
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

        if (cfg.Level > pm.WorkStationLevel + pm.PlayerMakeLevel)
        {
            UIManager.Instance?.ShowCommonTips2("制作等级不足");
            return;
        }

        if (currentTab == TabType.Decompose)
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

        if (pm.BaseStamina < cfg.Stamina)
        {
            UIManager.Instance?.ShowCommonTips2("体力不足");
            return;
        }

        bool decompose = currentTab == TabType.Decompose;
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

        if (cfg.Stamina > 0)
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

        CallDeferred(nameof(RefreshRows));
        CallDeferred(nameof(RefreshDetailPanel));
    }

    private Texture2D GetFittedItemIcon(int itemID)
    {
        var texture = UIManager.Instance?.GetItemIcon(itemID);
        if (texture == null) return null;
        if (_fittedIcons.TryGetValue(texture, out var fitted)) return fitted;

        using var image = texture.GetImage();
        if (image == null) return texture;
        var bounds = image.GetUsedRect();
        fitted = bounds.HasArea()
            ? new AtlasTexture { Atlas = texture, Region = bounds, FilterClip = true }
            : texture;
        _fittedIcons[texture] = fitted;
        return fitted;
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
