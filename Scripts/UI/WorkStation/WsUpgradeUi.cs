using Godot;
using MyProject;

public partial class WsUpgradeUi : Control
{
	[Export] TextureButton upgrade;
	[Export] private ShaderMaterial _disabledActionMaterial;

	//额外功能解锁等级：做饭3级、拆解5级
	private const int CookUnlockLevel = 3;
	private const int DecomposeUnlockLevel = 5;
	private const int MaxLevel = 5;

	private static readonly Color LockedStatusColor = new(0.4862745f, 0.6196079f, 0.7215686f, 1f);
	private static readonly Color UnlockedStatusColor = new(1f, 0.68f, 0.34f);
	private static readonly Color ValueColor = new(1f, 0.97f, 0.89f);
	private static readonly Color InsufficientColor = new(1f, 0.47f, 0.42f);

	// 当前工作台等级
	private int currentLevel = 1;
	private int _makeValueFontSize;

	private FacilityUpgradePreview _preview;
	private Label _lvCur;
	private Label _lvNext;
	private TextureRect _levelArrow;
	private Label _makeLevelValue;
	private Label _makeNextLevelValue;
	private TextureRect _makeArrow;
	private Label _maxTip;
	private Label _requirementsTitle;
	private Control _requirements;
	private Label _upgradeLabel;
	private Control[] _reqSlots;
	private Label[] _reqNames;
	private Label[] _reqCounts;
	private TextureRect[] _reqIcons;

	private Label _nextHeading;
	private FacilityEffectDetails _effectDetails;
	private Label _cook;
	private Label _decompose;

	public override void _Ready()
	{
		_preview = GetNode<FacilityUpgradePreview>("WSTexture");
		_lvCur = GetNode<Label>("LvCur");
		_lvNext = GetNode<Label>("LvNext");
		_levelArrow = GetNode<TextureRect>("LevelArrow");
		_makeLevelValue = GetNode<Label>("Effects/MakeCur");
		_makeValueFontSize = _makeLevelValue.GetThemeFontSize("font_size");
		_makeNextLevelValue = GetNode<Label>("Effects/MakeNext");
		_makeArrow = GetNode<TextureRect>("Effects/MakeArrow");
		_maxTip = GetNode<Label>("maxTip");
		_requirementsTitle = GetNode<Label>("SectionTitle2");
		_requirements = GetNode<Control>("Requirements");
		_reqSlots = new[]
		{
			_requirements.GetNode<Control>("Req1"),
			_requirements.GetNode<Control>("Req2"),
			_requirements.GetNode<Control>("Req3")
		};

		_reqIcons = new[]
		{
			_reqSlots[0].GetNode<TextureRect>("Icon"),
			_reqSlots[1].GetNode<TextureRect>("Icon"),
			_reqSlots[2].GetNode<TextureRect>("Icon")
		};
		_reqNames = new[]
		{
			_reqSlots[0].GetNode<Label>("Name"),
			_reqSlots[1].GetNode<Label>("Name"),
			_reqSlots[2].GetNode<Label>("Name")
		};
		_reqCounts = new[]
		{
			_reqSlots[0].GetNode<Label>("Count"),
			_reqSlots[1].GetNode<Label>("Count"),
			_reqSlots[2].GetNode<Label>("Count")
		};

		_nextHeading = GetNode<Label>("Effects/NextHeading");
		_effectDetails = GetNode<FacilityEffectDetails>("Effects/EffectDetails");
		_cook = GetNode<Label>("Effects/CookCur");
		_decompose = GetNode<Label>("Effects/DecomposeCur");

		if (upgrade != null)
		{
			upgrade.Pressed += OnUpgradePressed;
			_upgradeLabel = upgrade.GetNode<Label>("Label");
		}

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
		if (PlayerManager.Instance == null || ConfigManager.Instance == null)
		{
			GD.PrintErr("[WsUpgradeUi] PlayerManager 或 ConfigManager 未就绪");
			return;
		}
		PlayerManager.Instance.GetItem += OnPlayerDataChanged;
		RefreshDisplay();
	}

	private void OnPlayerDataChanged()
	{
		// 玩家数据变化时刷新需求显示
		CallDeferred(nameof(RefreshDisplay));
	}

	private RoofWorkstation FindUpgradeConfig()
	{
		var dic = ConfigManager.Instance?.roofWorkstationDic;
		if (dic == null) return null;
		return dic.ContainsKey(currentLevel) ? dic[currentLevel] : null;
	}

	private RoofWorkstation FindNextUpgradeConfig()
	{
		var dic = ConfigManager.Instance?.roofWorkstationDic;
		if (dic == null) return null;
		return dic.ContainsKey(currentLevel + 1) ? dic[currentLevel + 1] : null;
	}

	private void RefreshDisplay()
	{
		if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;

		//工作台实际等级
		currentLevel = PlayerManager.Instance.WorkStationLevel;
		_preview.ShowLevel(currentLevel);
		//玩家制作等级
		int playerMakeLevel = PlayerManager.Instance.PlayerMakeLevel;
		int sumLevel = currentLevel + playerMakeLevel;

		bool isUnlockStep = currentLevel == 1 && !PlayerManager.Instance.WorkstationUnlocked;
		_effectDetails.SetBreakdown(playerMakeLevel.ToString(), isUnlockStep ? "修复后查看" : currentLevel.ToString());
		var cfg = isUnlockStep ? FindUpgradeConfig() : FindNextUpgradeConfig();

		RefreshLevelInfo(sumLevel, isUnlockStep);
		RefreshRequirements(cfg, isUnlockStep);
	}

	//工作台等级与总制作等级展示
	private void RefreshLevelInfo(int sumLevel, bool isUnlockStep)
	{
		_lvCur.Text = currentLevel == 1 ? "待修复" : $"Lv.{currentLevel}";
		bool hasNext = !isUnlockStep && currentLevel < MaxLevel;
		_lvNext.Visible = hasNext;
		_levelArrow.Visible = hasNext;
		if (hasNext) _lvNext.Text = $"Lv.{currentLevel + 1}";

		_makeLevelValue.Text = isUnlockStep ? "修复后查看" : $"{sumLevel}";
		_makeLevelValue.AddThemeColorOverride("font_color", isUnlockStep ? LockedStatusColor : ValueColor);
		_makeLevelValue.AddThemeFontSizeOverride("font_size", isUnlockStep ? 32 : _makeValueFontSize);
		_nextHeading.Visible = hasNext;
		_makeNextLevelValue.Visible = _makeArrow.Visible = hasNext;
		_makeNextLevelValue.Text = $"{sumLevel + 1}";

		RefreshFeature(_cook, CookUnlockLevel);
		RefreshFeature(_decompose, DecomposeUnlockLevel);
	}

	private void RefreshFeature(Label status, int unlockLevel)
	{
		bool unlocked = currentLevel >= unlockLevel;
		status.Text = unlocked ? "已解锁" : $"Lv.{unlockLevel} 解锁";
		status.AddThemeColorOverride("font_color", unlocked ? UnlockedStatusColor : LockedStatusColor);
	}

	private void RefreshRequirements(RoofWorkstation reqCfg, bool isUnlockStep)
	{
		bool isMax = currentLevel >= MaxLevel && PlayerManager.Instance.WorkstationUnlocked;
		bool showRequirements = !isMax && reqCfg != null;
		_requirements.Visible = showRequirements;
		_requirementsTitle.Visible = showRequirements;
		_requirementsTitle.Text = isUnlockStep ? "修复需求" : "升级需求";
		_maxTip.Visible = !showRequirements;
		if (upgrade != null)
		{
			upgrade.Disabled = !showRequirements;
			upgrade.Material = showRequirements ? null : _disabledActionMaterial;
			_upgradeLabel.Text = !showRequirements ? "已满级" : isUnlockStep ? "修复" : "升级";
		}
		if (!showRequirements) return;

		// 动态填充三个需求槽位
		for (int i = 0; i < _reqNames.Length; i++)
		{
			int itemID = (reqCfg.ItemID != null && i < reqCfg.ItemID.Count) ? reqCfg.ItemID[i] : 0;
			int need = (reqCfg.ItemNum != null && i < reqCfg.ItemNum.Count) ? reqCfg.ItemNum[i] : 0;

			bool hasRequirement = itemID != 0 && need != 0;
			_reqSlots[i].Visible = hasRequirement;
			if (!hasRequirement) continue;
			_reqNames[i].Text = GetItemName(itemID);

			_reqIcons[i].Texture = UIManager.GetMaterialIcon(itemID);

			int have = GetItemHave(itemID);
			bool insufficient = have < need;
			_reqCounts[i].Text = $"{have} / {need}";
			//资源不足红色，充足白色
			_reqCounts[i].AddThemeColorOverride("font_color", insufficient ? InsufficientColor : ValueColor);
		}
	}

	private string GetItemName(int itemID)
	{
		if (itemID < 10000)
		{
			var itemDic = ConfigManager.Instance?.itemDic;
			return itemDic != null && itemDic.ContainsKey(itemID) ? itemDic[itemID].Name : "";
		}

		if (itemID == 10015) return "建设体力";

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

		currentLevel = PlayerManager.Instance.WorkStationLevel;
		if (expectedLevel.HasValue && expectedLevel != currentLevel) return;
		bool isUnlock = currentLevel == 1 && !PlayerManager.Instance.WorkstationUnlocked;

		var cfg = isUnlock ? FindUpgradeConfig() : FindNextUpgradeConfig();
		if (cfg == null)
		{
			UIManager.Instance.ShowCommonTips2("工作台已达最高等级，无法升级");
			return;
		}

		//校验所有材料是否充足
		if (cfg.ItemID != null && cfg.ItemNum != null)
		{
			for (int i = 0; i < cfg.ItemID.Count; i++)
			{
				int itemID = cfg.ItemID[i];
				int need = i < cfg.ItemNum.Count ? cfg.ItemNum[i] : 0;
				if (GetItemHave(itemID) < need)
				{
					UIManager.Instance.ShowCommonTips2(isUnlock ? "修复材料不足" : "材料不足");
					return;
				}
			}
		}

		if (!expectedLevel.HasValue)
		{
			int level = currentLevel;
			UIManager.Instance.ShowFurnitureUpgrade(FurnitureActivityPopup.UpgradeTarget.Workstation, () =>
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

		if (isUnlock)
		{
			PlayerManager.Instance.SetWorkstationUnlocked(true);
			GD.Print("[WsUpgradeUi] 工作台已修复");
		}
		else
		{
			currentLevel++;
			GD.Print($"[WsUpgradeUi] 升级成功，当前等级：{currentLevel}");
			PlayerManager.Instance.SetWorkStationLevel(currentLevel);
		}

		RefreshDisplay();
	}
}
