using Godot;
using MyProject;

public partial class PlantUpgradeUI : Control
{
    [Export] public BaseButton upgrade;
    [Export] private ShaderMaterial _disabledActionMaterial;
    [Export] private Texture2D[] _levelTextures = [];

    private const int MaxLevel = 4;

    private static readonly Color ValueColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color InsufficientColor = new(1f, 0.478f, 0.412f, 1f);

    private StyleBoxFlat _wellNormalStyle;
    private StyleBoxFlat _wellLackingStyle;

    private int currentLevel = 1;

    private TextureRect _previewArt;
    private Label _lvCaption;
    private Label _lvCur;
    private Label _levelArrow;
    private Label _lvNext;
    private Label _descLabel;
    private Label _countCur;
    private Label _countArrow;
    private Label _countNext;
    private Control _countDeltaBox;
    private Label _countDelta;
    private Label _speedCur;
    private Label _speedArrow;
    private Label _speedNext;
    private Control _speedDeltaBox;
    private Label _speedDelta;

    private Control _reqHeadingWrap;
    private Label _reqTitle;
    private Control _reqRow;
    private Label _maxTip;
    private Label _upgradeLabel;

    private Control[] _reqSlots;
    private Panel[] _reqWells;
    private TextureRect[] _reqIcons;
    private Label[] _reqNames;
    private Label[] _reqCounts;

    public override void _Ready()
    {
        _wellNormalStyle = MakeWellStyle(new Color(0.012f, 0.071f, 0.118f, 0.82f), new Color("#2b678a"));
        _wellLackingStyle = MakeWellStyle(new Color(0.180f, 0.063f, 0.078f, 0.48f), new Color(1f, 0.478f, 0.412f, 0.78f));

        _previewArt = GetNode<TextureRect>("EffectsCard/PreviewWell/PreviewArt");
        _lvCaption = GetNode<Label>("EffectsCard/LvCaption");
        _lvCur = GetNode<Label>("EffectsCard/LvTransition/LvCur");
        _levelArrow = GetNode<Label>("EffectsCard/LvTransition/LevelArrow");
        _lvNext = GetNode<Label>("EffectsCard/LvTransition/LvNext");
        _descLabel = GetNode<Label>("EffectsCard/DescLabel");

        _countCur = GetNode<Label>("EffectsCard/CountRow/Values/CountCur");
        _countArrow = GetNode<Label>("EffectsCard/CountRow/Values/CountArrow");
        _countNext = GetNode<Label>("EffectsCard/CountRow/Values/CountNext");
        _countDeltaBox = GetNode<Control>("EffectsCard/CountRow/Values/CountDeltaBox");
        _countDelta = GetNode<Label>("EffectsCard/CountRow/Values/CountDeltaBox/CountDelta");

        _speedCur = GetNode<Label>("EffectsCard/SpeedRow/Values/SpeedCur");
        _speedArrow = GetNode<Label>("EffectsCard/SpeedRow/Values/SpeedArrow");
        _speedNext = GetNode<Label>("EffectsCard/SpeedRow/Values/SpeedNext");
        _speedDeltaBox = GetNode<Control>("EffectsCard/SpeedRow/Values/SpeedDeltaBox");
        _speedDelta = GetNode<Label>("EffectsCard/SpeedRow/Values/SpeedDeltaBox/SpeedDelta");

        _reqHeadingWrap = GetNode<Control>("ReqHeading");
        _reqTitle = GetNode<Label>("ReqHeading/ReqTitle");
        _reqRow = GetNode<Control>("ReqRow");
        _maxTip = GetNode<Label>("MaxTip");

        _reqSlots = new Control[]
        {
            GetNode<Control>("ReqRow/Req1"),
            GetNode<Control>("ReqRow/Req2"),
            GetNode<Control>("ReqRow/Req3")
        };
        _reqWells = new Panel[]
        {
            GetNode<Panel>("ReqRow/Req1/IconWell"),
            GetNode<Panel>("ReqRow/Req2/IconWell"),
            GetNode<Panel>("ReqRow/Req3/IconWell")
        };
        _reqIcons = new TextureRect[]
        {
            GetNode<TextureRect>("ReqRow/Req1/IconWell/Icon"),
            GetNode<TextureRect>("ReqRow/Req2/IconWell/Icon"),
            GetNode<TextureRect>("ReqRow/Req3/IconWell/Icon")
        };
        _reqNames = new Label[]
        {
            GetNode<Label>("ReqRow/Req1/Name"),
            GetNode<Label>("ReqRow/Req2/Name"),
            GetNode<Label>("ReqRow/Req3/Name")
        };
        _reqCounts = new Label[]
        {
            GetNode<Label>("ReqRow/Req1/Count"),
            GetNode<Label>("ReqRow/Req2/Count"),
            GetNode<Label>("ReqRow/Req3/Count")
        };

        if (upgrade != null)
        {
            _upgradeLabel = upgrade.GetNodeOrNull<Label>("Label");
            upgrade.Pressed += OnUpgradePressed;
        }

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
        if (PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            GD.PrintErr("[PlantUpgradeUI] PlayerManager 或 ConfigManager 未就绪");
            return;
        }
        PlayerManager.Instance.GetItem += OnPlayerDataChanged;
        VisibilityChanged += OnVisibilityChanged;
        RefreshDisplay();
    }

    private void OnPlayerDataChanged() => CallDeferred(nameof(RefreshDisplay));

    private void OnVisibilityChanged()
    {
        if (Visible) RefreshDisplay();
    }

    private RoofPlants FindConfig(int level)
    {
        var dic = ConfigManager.Instance?.roofPlantsDic;
        return dic != null && dic.TryGetValue(level, out var cfg) ? cfg : null;
    }

    private void RefreshDisplay()
    {
        if (PlantManager.Instance == null || ConfigManager.Instance == null) return;

        currentLevel = PlantManager.Instance.PlantLevel;
        bool isUnlockStep = currentLevel == 1 && !PlantManager.Instance.PlantUnlocked;
        bool isMaxLevel = currentLevel >= MaxLevel && PlantManager.Instance.PlantUnlocked;

        int previewLevel = isUnlockStep ? 2 : isMaxLevel ? MaxLevel : Mathf.Clamp(currentLevel + 1, 1, MaxLevel);
        if (_levelTextures != null && _levelTextures.Length > 0)
            _previewArt.Texture = _levelTextures[Mathf.Clamp(previewLevel, 1, _levelTextures.Length) - 1];

        var curCfg = FindConfig(currentLevel);
        var nextCfg = isUnlockStep ? FindConfig(2) : FindConfig(currentLevel + 1);
        bool showNext = !isMaxLevel && nextCfg != null;

        RefreshLevelAndDescription(isUnlockStep, isMaxLevel, showNext);
        RefreshStats(curCfg, nextCfg, isUnlockStep, showNext);
        RefreshRequirements(isUnlockStep ? curCfg : nextCfg, isUnlockStep, isMaxLevel);
    }

    private void RefreshLevelAndDescription(bool isUnlockStep, bool isMaxLevel, bool showNext)
    {
        if (isUnlockStep)
        {
            _lvCaption.Text = "修复设施";
            _lvCur.Text = "待修复";
            _levelArrow.Visible = showNext;
            _lvNext.Visible = showNext;
            _lvNext.Text = "Lv.2";
            _descLabel.Text = "修缮天台破损木箱，解锁作物种植功能。";
        }
        else if (isMaxLevel)
        {
            _lvCaption.Text = "当前等级";
            _lvCur.Text = $"Lv.{currentLevel}";
            _levelArrow.Visible = false;
            _lvNext.Visible = false;
            _descLabel.Text = "种植区已达最高等级，全部种植床均已开放。";
        }
        else
        {
            _lvCaption.Text = "扩建等级";
            _lvCur.Text = $"Lv.{currentLevel}";
            _levelArrow.Visible = showNext;
            _lvNext.Visible = showNext;
            _lvNext.Text = $"Lv.{currentLevel + 1}";
            _descLabel.Text = "扩建木质种植床，提升种植上限与生长速度。";
        }
    }

    // 同时种植数量（无量词“位”） / 每日生长进度
    private void RefreshStats(RoofPlants curCfg, RoofPlants nextCfg, bool isUnlockStep, bool showNext)
    {
        int curNum = isUnlockStep ? 0 : (curCfg?.GrowNum ?? 0);
        int curSpeed = isUnlockStep ? 0 : (curCfg?.GrowSpeed ?? 0);

        _countCur.Text = curNum.ToString();
        _speedCur.Text = curSpeed.ToString();

        _countArrow.Visible = showNext;
        _countNext.Visible = showNext;
        _countDeltaBox.Visible = showNext;

        _speedArrow.Visible = showNext;
        _speedNext.Visible = showNext;
        _speedDeltaBox.Visible = showNext;

        if (showNext)
        {
            int nextNum = nextCfg?.GrowNum ?? curNum;
            int nextSpeed = nextCfg?.GrowSpeed ?? curSpeed;
            _countNext.Text = nextNum.ToString();
            _speedNext.Text = nextSpeed.ToString();
            _countDelta.Text = $"+{Mathf.Max(0, nextNum - curNum)}";
            _speedDelta.Text = $"+{Mathf.Max(0, nextSpeed - curSpeed)}";
        }
    }

    private void RefreshRequirements(RoofPlants cfg, bool isUnlockStep, bool isMaxLevel)
    {
        if (isMaxLevel)
        {
            _maxTip.Visible = true;
            _reqHeadingWrap.Visible = false;
            _reqRow.Visible = false;
            if (upgrade != null)
            {
                upgrade.Disabled = true;
                upgrade.Material = _disabledActionMaterial;
            }
            if (_upgradeLabel != null) _upgradeLabel.Text = "已满级";
            return;
        }

        _maxTip.Visible = false;
        _reqHeadingWrap.Visible = true;
        _reqRow.Visible = true;
        _reqTitle.Text = isUnlockStep ? "修复需求" : "升级需求";
        if (upgrade != null)
        {
            upgrade.Disabled = false;
            upgrade.Material = null;
        }
        if (_upgradeLabel != null)
            _upgradeLabel.Text = isUnlockStep ? "修复种植区 »" : "升级种植区 »";

        if (cfg == null) return;

        for (int i = 0; i < _reqSlots.Length; i++)
        {
            int itemID = (cfg.ItemID != null && i < cfg.ItemID.Count) ? cfg.ItemID[i] : 0;
            int need = (cfg.ItemNum != null && i < cfg.ItemNum.Count) ? cfg.ItemNum[i] : 0;

            bool hasRequirement = itemID != 0 && need != 0;
            _reqSlots[i].Visible = hasRequirement;
            if (!hasRequirement) continue;

            _reqNames[i].Text = GetItemName(itemID);
            _reqIcons[i].Texture = UIManager.GetMaterialIcon(itemID);

            int have = GetItemHave(itemID);
            bool lacking = have < need;
            _reqCounts[i].Text = $"{have} / {need}";
            _reqCounts[i].AddThemeColorOverride("font_color", lacking ? InsufficientColor : ValueColor);
            _reqWells[i].AddThemeStyleboxOverride("panel", lacking ? _wellLackingStyle : _wellNormalStyle);
        }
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
        if (PlantManager.Instance == null || ConfigManager.Instance == null) return;

        currentLevel = PlantManager.Instance.PlantLevel;
        if (expectedLevel.HasValue && expectedLevel != currentLevel) return;
        bool isUnlock = currentLevel == 1 && !PlantManager.Instance.PlantUnlocked;

        var cfg = isUnlock ? FindConfig(currentLevel) : FindConfig(currentLevel + 1);
        if (cfg == null)
        {
            UIManager.Instance.ShowCommonTips2("已达最高等级");
            return;
        }

        if (cfg.ItemID != null && cfg.ItemNum != null)
        {
            for (int i = 0; i < cfg.ItemID.Count; i++)
            {
                int itemID = cfg.ItemID[i];
                int need = i < cfg.ItemNum.Count ? cfg.ItemNum[i] : 0;
                if (!IsEnough(itemID, need))
                {
                    UIManager.Instance.ShowCommonTips2(isUnlock ? "修复材料不足" : "升级材料不足");
                    return;
                }
            }
        }

        if (!expectedLevel.HasValue)
        {
            int level = currentLevel;
            UIManager.Instance.ShowFurnitureUpgrade(FurnitureActivityPopup.UpgradeTarget.Plant, () =>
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

        if (isUnlock)
        {
            PlantManager.Instance.SetPlantUnlocked(true);
            GD.Print("[PlantUpgradeUI] 种植区已修复");
        }
        else
        {
            int newLevel = currentLevel + 1;
            PlantManager.Instance.SetPlantLevel(newLevel);
            GD.Print($"[PlantUpgradeUI] 升级成功，当前等级：{newLevel}");
        }

        RefreshDisplay();
    }

    private bool IsEnough(int itemID, int need) => need == 0 || GetItemHave(itemID) >= need;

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
