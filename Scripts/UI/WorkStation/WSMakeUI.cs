using Godot;
using System.Collections.Generic;
using System.Linq;
using MyProject;

public partial class WSMakeUI : Control
{
	[Export] TextureButton make;
	[Export] TextureButton cook;
	[Export] TextureButton disassemb;
	[Export] private ShaderMaterial _disabledActionMaterial;

	private const int StaminaPropID = 10015;
	//功能解锁等级：做饭3级、拆解5级
	private const int CookUnlockLevel = 3;
	private const int DecomposeUnlockLevel = 5;
	//拆解列表固定行数
	private const int DecomposeRowCount = 5;

	private static readonly Color LockedColor = new(0.60f, 0.69f, 0.79f);
	private static readonly Color InactiveTabColor = new(0.58f, 0.76f, 0.92f);
	private static readonly Color InsufficientColor = new(1f, 0.40f, 0.36f);

	private enum TabType { Make = 0, Cook = 1, Decompose = 2 }
	private TabType currentTab = TabType.Make;

	private Texture2D _tabActive;
	private Texture2D _tabInactive;
	private Texture2D _staminaTex;

	private VBoxContainer _recipeList;
	private TextureButton _rowTemplate;
	private Label _infoValue;
	private Label _infoDetail;

	private Control _detailInfo;
	private Label _detailTip;
	private TextureRect _detailIcon;
	private Label _detailName;
	private Control _detailCost;
	private Label _detailCostLabel;
	private TextureButton _actionBtn;
	private Label _actionLabel;

	//当前选中的配置行
	private RoofWorkstationItem _selectedCfg;
	private readonly List<TextureButton> _rows = new();
	private readonly List<RoofWorkstationItem> _rowCfgs = new();
	private readonly Dictionary<Texture2D, Texture2D> _fittedIcons = new();

	public override void _Ready()
	{
		_tabActive = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/building/tab_selected.png");
		_tabInactive = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/building/tab_unselected.png");
		_staminaTex = UIManager.GetMaterialIcon(StaminaPropID);

		_infoValue = GetNode<Label>("InfoBar/InfoValue");
		_infoDetail = GetNode<Label>("InfoBar/InfoDetail");

		_detailInfo = GetNode<Control>("DetailCard/DetailInfo");
		_detailTip = GetNode<Label>("DetailCard/DetailTip");
		_detailIcon = GetNode<TextureRect>("DetailCard/DetailInfo/DetailIconBox/Icon");
		_detailName = GetNode<Label>("DetailCard/DetailInfo/DetailName");
		_detailCost = GetNode<Control>("DetailCard/DetailInfo/DetailCost");
		_detailCostLabel = _detailCost.GetNode<Label>("Label");
		_actionBtn = GetNode<TextureButton>("DetailCard/ActionBtn");
		_actionLabel = GetNode<Label>("DetailCard/ActionBtn/Label");

		_recipeList = GetNode<VBoxContainer>("RecipeScroll/RecipeList");
		_rowTemplate = GetNode<TextureButton>("RecipeScroll/RecipeList/RowTemplate");
		_rowTemplate.Hide();

		if (make != null) make.Pressed += () => SwitchTab(TabType.Make);
		if (cook != null) cook.Pressed += () => SwitchTab(TabType.Cook);
		if (disassemb != null) disassemb.Pressed += () => SwitchTab(TabType.Decompose);
		if (_actionBtn != null) _actionBtn.Pressed += OnActionPressed;

		//点击空白处清空选中
		var recipeScroll = GetNode<ScrollContainer>("RecipeScroll");
		recipeScroll.GuiInput += OnScrollGuiInput;

		CallDeferred(nameof(DeferredInit));
	}

	public override void _ExitTree()
	{
		if (PlayerManager.Instance != null)
		{
			PlayerManager.Instance.GetItem -= OnPlayerDataChanged;
		}
	}

	private void DeferredInit()
	{
		if (ConfigManager.Instance == null)
		{
			GD.PrintErr("[WSMakeUI] ConfigManager 未就绪");
			return;
		}
		if (PlayerManager.Instance != null)
		{
			// 玩家物品变化时刷新行的可用状态
			PlayerManager.Instance.GetItem += OnPlayerDataChanged;
		}
		RefreshTabLocks();
		//当前页签未解锁时回到制作页
		if (!IsTabUnlocked(currentTab)) currentTab = TabType.Make;
		SwitchTab(currentTab);
	}

	private void OnPlayerDataChanged()
	{
		CallDeferred(nameof(RefreshInfo));
		CallDeferred(nameof(RefreshTabLocks));
		CallDeferred(nameof(RefreshRows));
		CallDeferred(nameof(RefreshActionBtn));
	}

	//判断子页签是否解锁
	private bool IsTabUnlocked(TabType tab)
	{
		if (PlayerManager.Instance == null)
		{
			return tab == TabType.Make;
		}
		int stationLevel = PlayerManager.Instance.WorkStationLevel;
		switch (tab)
		{
			case TabType.Cook:
				return stationLevel >= CookUnlockLevel;
			case TabType.Decompose:
				return stationLevel >= DecomposeUnlockLevel;
			default:
				return true;
		}
	}

	//顶部总制作等级信息
	private void RefreshInfo()
	{
		if (PlayerManager.Instance == null) return;
		int stationLevel = PlayerManager.Instance.WorkStationLevel;
		int roleLevel = PlayerManager.Instance.PlayerMakeLevel;
		_infoValue.Text = $"{stationLevel + roleLevel}";
		_infoDetail.Text = $"角色 {roleLevel} + 工作台 {stationLevel}";
	}

	private void RefreshTabLocks()
	{
		RefreshTabStyle(make, TabType.Make);
		RefreshTabStyle(cook, TabType.Cook, CookUnlockLevel);
		RefreshTabStyle(disassemb, TabType.Decompose, DecomposeUnlockLevel);
	}

	private void RefreshTabStyle(TextureButton button, TabType tab, int unlockLevel = 0)
	{
		bool unlocked = IsTabUnlocked(tab);
		bool selected = unlocked && currentTab == tab;
		button.TextureNormal = selected ? _tabActive : _tabInactive;
		var content = button.GetNode<Control>("Content");
		var icon = content.GetNode<TextureRect>("Icon");
		icon.Visible = unlocked;
		icon.SelfModulate = selected ? Colors.White : new Color(0.73f, 0.85f, 0.96f);
		content.GetNode<Label>("Label").AddThemeColorOverride("font_color",
			!unlocked ? LockedColor : selected ? Colors.White : InactiveTabColor);
		if (unlockLevel == 0) return;

		content.GetNode<TextureRect>("Lock").Visible = !unlocked;
		var level = content.GetNode<Label>("Lv");
		level.Visible = !unlocked;
		level.Text = $"Lv.{unlockLevel}";
	}

	//切换页签
	private void SwitchTab(TabType tab)
	{
		if (!IsTabUnlocked(tab))
		{
			UIManager.Instance.ShowCommonTips2("工作台等级不足");
			return;
		}
		currentTab = tab;
		ClearSelection();
		RefreshInfo();
		RefreshTabLocks();
		RefreshRows();
	}

	//按当前页签筛选配置并重建物品列表
	private void RefreshRows()
	{
		if (ConfigManager.Instance == null) return;
		var all = ConfigManager.Instance.roofWorkstationItemList;
		if (all == null) return;

		//清空旧行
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
			TabType.Make      => all.Where(r => r.Type == 1),
			TabType.Cook      => all.Where(r => r.Type == 2),
			TabType.Decompose => all.Where(r => r.GetID != null && r.GetID.Count > 0),
			_ => all,
		};

		foreach (var cfg in rows)
		{
			var row = (TextureButton)_rowTemplate.Duplicate();
			_recipeList.AddChild(row);
			FillRow(row, cfg);
			row.Pressed += () => SelectRow(cfg);
			row.Show();
			_rows.Add(row);
			_rowCfgs.Add(cfg);
		}

		//拆解列表补足空行
		if (currentTab == TabType.Decompose)
		{
			while (_rows.Count < DecomposeRowCount)
			{
				var row = (TextureButton)_rowTemplate.Duplicate();
				_recipeList.AddChild(row);
				FillEmptyRow(row);
				row.Show();
				_rows.Add(row);
				_rowCfgs.Add(null);
			}
		}

		RefreshSelectionMark();
	}

	//填充整行
	private void FillRow(TextureButton row, RoofWorkstationItem cfg)
	{
		row.Disabled = false;

		var iconBox = row.GetNode<Panel>("IconBox");
		var icon = row.GetNode<TextureRect>("IconBox/Icon");
		var nameLabel = row.GetNode<Label>("Name");
		var sep = row.GetNode<ColorRect>("Sep");
		var arrow = row.GetNode<TextureRect>("Arrow");
		var costDivider = row.GetNode<Control>("CostDivider");
		var lockTip = row.GetNode<HBoxContainer>("LockTip");
		var owned = row.GetNode<Panel>("Owned");

		row.GetNode<Panel>("SelectMark").Visible = false;
		iconBox.Visible = true;
		sep.Visible = false;
		arrow.Visible = false;
		costDivider.Visible = false;
		lockTip.Visible = false;
		owned.Visible = false;

		//物品图标与名称
		icon.Texture = GetFittedItemIcon(cfg.ItemID);
		nameLabel.Text = GetItemName(cfg.ItemID);

		if (currentTab == TabType.Decompose)
		{
			//拆解：物品 → 产出材料，右侧显示拥有数量
			arrow.Visible = true;
			sep.Visible = true;
			nameLabel.OffsetRight = arrow.OffsetLeft - 6;

			var getIDs = cfg.GetID ?? new List<int>();
			var getNums = cfg.GetNum ?? new List<int>();
			for (int i = 0; i < 2; i++)
			{
				bool has = i < getIDs.Count;
				int num = (has && i < getNums.Count) ? getNums[i] : 0;
				SetSlot(row, i, has, has ? UIManager.GetMaterialIcon(getIDs[i]) : null, $"×{num}", Colors.White);
			}
			SetSlot(row, 2, false, null, "", Colors.White);

			int have = PlayerManager.Instance?.GetItemCount(cfg.ItemID) ?? 0;
			owned.Visible = true;
			var ownedLabel = owned.GetNode<Label>("Label");
			ownedLabel.Text = $"拥有×{have}";
			ownedLabel.AddThemeColorOverride("font_color", have > 0 ? Colors.White : LockedColor);
			return;
		}

		//制作/做饭：等级不足显示需求等级
		sep.Visible = true;
		int totalMakeLevel = (PlayerManager.Instance?.WorkStationLevel ?? 1) + (PlayerManager.Instance?.PlayerMakeLevel ?? 0);
		if (cfg.Level > totalMakeLevel)
		{
			lockTip.Visible = true;
			lockTip.GetNode<Label>("Num").Text = $"{cfg.Level}";
			SetSlot(row, 0, false, null, "", Colors.White);
			SetSlot(row, 1, false, null, "", Colors.White);
			SetSlot(row, 2, false, null, "", Colors.White);
			return;
		}

		//材料
		var mats = cfg.MaterialID ?? new List<int>();
		var matNums = cfg.MaterialNum ?? new List<int>();
		for (int i = 0; i < 2; i++)
		{
			if (i >= mats.Count)
			{
				SetSlot(row, i, false, null, "", Colors.White);
				continue;
			}
			int need = i < matNums.Count ? matNums[i] : 0;
			bool enough = (PlayerManager.Instance?.GetItemCount(mats[i]) ?? 0) >= need;
			SetSlot(row, i, true, UIManager.GetMaterialIcon(mats[i]), $"×{need}", enough ? Colors.White : InsufficientColor);
		}

		//体力
		int stamina = PlayerManager.Instance?.BaseStamina ?? 0;
		costDivider.Visible = cfg.Stamina > 0;
		SetSlot(row, 2, cfg.Stamina > 0, _staminaTex, $"×{cfg.Stamina}", stamina >= cfg.Stamina ? Colors.White : InsufficientColor);
	}

	//填充一个材料槽位
	private void SetSlot(TextureButton row, int index, bool visible, Texture2D tex, string numText, Color numColor)
	{
		var slot = row.GetNode<Control>($"Slot{index + 1}");
		slot.Visible = visible;
		if (!visible) return;

		var icon = slot.GetNode<TextureRect>("Icon");
		var count = slot.GetNode<Label>("Count");
		icon.Texture = tex;
		count.Text = numText;
		count.AddThemeColorOverride("font_color", numColor);
	}

	//拆解列表的空行
	private void FillEmptyRow(TextureButton row)
	{
		row.Disabled = true;
		row.GetNode<Panel>("SelectMark").Visible = false;
		row.GetNode<Panel>("IconBox").Visible = false;
		row.GetNode<Label>("Name").Visible = false;
		row.GetNode<ColorRect>("Sep").Visible = false;
		row.GetNode<TextureRect>("Arrow").Visible = false;
		row.GetNode<Control>("CostDivider").Visible = false;
		row.GetNode<HBoxContainer>("LockTip").Visible = false;
		row.GetNode<Panel>("Owned").Visible = false;
		row.GetNode<Control>("Slot1").Visible = false;
		row.GetNode<Control>("Slot2").Visible = false;
		row.GetNode<Control>("Slot3").Visible = false;
	}

	//判断一行当前是否可执行
	private bool IsRowAvailable(RoofWorkstationItem cfg)
	{
		if (cfg == null || PlayerManager.Instance == null) return false;

		//等级校验
		if (cfg.Level > PlayerManager.Instance.WorkStationLevel + PlayerManager.Instance.PlayerMakeLevel) return false;

		if (currentTab == TabType.Decompose)
		{
			//拆解需要持有目标物品
			if (PlayerManager.Instance.GetItemCount(cfg.ItemID) <= 0) return false;
		}
		else
		{
			//制作/做饭校验全部材料
			if (cfg.MaterialID != null)
			{
				for (int i = 0; i < cfg.MaterialID.Count; i++)
				{
					int need = (cfg.MaterialNum != null && i < cfg.MaterialNum.Count) ? cfg.MaterialNum[i] : 0;
					if (PlayerManager.Instance.GetItemCount(cfg.MaterialID[i]) < need) return false;
				}
			}
		}

		//体力校验
		if (PlayerManager.Instance.BaseStamina < cfg.Stamina) return false;

		return true;
	}

	//点击行，物品显示到详情区
	private void SelectRow(RoofWorkstationItem cfg)
	{
		_selectedCfg = cfg;

		_detailTip.Visible = false;
		_detailInfo.Visible = true;

		_detailIcon.Texture = GetFittedItemIcon(cfg.ItemID);
		_detailName.Text = GetItemName(cfg.ItemID);
		_actionLabel.Text = currentTab == TabType.Decompose ? "拆解" : "制作";
		_actionBtn.Show();
		_detailCost.Visible = currentTab == TabType.Decompose && cfg.Stamina > 0;

		RefreshActionBtn();
		RefreshSelectionMark();
	}

	//刷新动作按钮：条件不足时视觉变暗
	private void RefreshActionBtn()
	{
		if (_actionBtn == null) return;
		bool enabled = _selectedCfg != null && IsRowAvailable(_selectedCfg);
		_actionBtn.Disabled = !enabled;
		_actionBtn.Material = enabled ? null : _disabledActionMaterial;
		if (_selectedCfg != null && _detailCost.Visible)
		{
			_detailCostLabel.Text = $"基地体力 ×{_selectedCfg.Stamina}";
			bool enough = (PlayerManager.Instance?.BaseStamina ?? 0) >= _selectedCfg.Stamina;
			_detailCostLabel.AddThemeColorOverride("font_color", enough ? Colors.White : InsufficientColor);
		}
	}

	//刷新行选中高亮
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
				_ => "请在上方选择物品进行制作"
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

	//点击制作/拆解按钮
	private void OnActionPressed()
	{
		if (_selectedCfg == null) return;
		if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;
		var pm = PlayerManager.Instance;
		var cfg = _selectedCfg;

		//等级校验
		if (cfg.Level > pm.WorkStationLevel + pm.PlayerMakeLevel)
		{
			UIManager.Instance.ShowCommonTips2("制作等级不足");
			return;
		}

		//材料/持有物校验
		if (currentTab == TabType.Decompose)
		{
			if (pm.GetItemCount(cfg.ItemID) <= 0)
			{
				UIManager.Instance.ShowCommonTips2($"未持有{GetItemName(cfg.ItemID)}，无法拆解");
				return;
			}
		}
		else
		{
			if (cfg.MaterialID != null)
			{
				for (int i = 0; i < cfg.MaterialID.Count; i++)
				{
					int need = (cfg.MaterialNum != null && i < cfg.MaterialNum.Count) ? cfg.MaterialNum[i] : 0;
					if (pm.GetItemCount(cfg.MaterialID[i]) < need)
					{
						UIManager.Instance.ShowCommonTips2("制作材料不足");
						return;
					}
				}
			}
		}

		//体力校验
		if (pm.BaseStamina < cfg.Stamina)
		{
			UIManager.Instance.ShowCommonTips2("体力不足");
			return;
		}

		bool decompose = currentTab == TabType.Decompose;
		bool cook = currentTab == TabType.Cook;
		var pickups = new List<(int ItemId, int Count)>();

		void AddOutput(int itemId, int count)
		{
			int before = pm.GetItemCount(itemId);
			pm.AddItem(itemId, count, showPickup: cook);
			int gained = pm.GetItemCount(itemId) - before;
			if (!decompose) GameManager.Instance?.Today.RecordItem(itemId, gained);
			if (!cook && gained > 0)
				pickups.Add((itemId, gained));
		}

		// 扣体力
		if (cfg.Stamina > 0)
		{
			PlayerManager.Instance.AddItem(StaminaPropID, -cfg.Stamina);
		}

		if (decompose)
		{
			// 拆解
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
			// 扣材料，产出物品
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

		if (cook)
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

		//刷新列表与按钮状态
		CallDeferred(nameof(RefreshInfo));
		CallDeferred(nameof(RefreshRows));
		CallDeferred(nameof(RefreshActionBtn));
	}

	private Texture2D GetFittedItemIcon(int itemID)
	{
		var texture = UIManager.Instance?.GetItemIcon(itemID);
		if (texture == null) return null;
		if (_fittedIcons.TryGetValue(texture, out var fitted)) return fitted;

		// 只裁掉显示时的透明边距，保持物品原图和比例。
		using var image = texture.GetImage();
		if (image == null) return texture;
		var bounds = image.GetUsedRect();
		fitted = bounds.HasArea()
			? new AtlasTexture { Atlas = texture, Region = bounds, FilterClip = true }
			: texture;
		_fittedIcons[texture] = fitted;
		return fitted;
	}

	private string GetItemName(int itemID)
	{
		var itemDic = ConfigManager.Instance?.itemDic;
		if (itemDic != null && itemDic.ContainsKey(itemID))
		{
			return itemDic[itemID].Name;
		}
		return $"ID{itemID}";
	}
}
