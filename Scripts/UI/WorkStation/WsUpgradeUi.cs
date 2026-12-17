using Godot;
using MyProject;

public partial class WsUpgradeUi : Control
{
    [Export] public BaseButton upgrade;
    [Export] private ShaderMaterial _disabledActionMaterial;
    [Export] private Texture2D[] _levelTextures = [];

    private const int CookUnlockLevel = 3;
    private const int DecomposeUnlockLevel = 5;
    private const int MaxLevel = 5;

    private static readonly Color ValueColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color InsufficientColor = new(1f, 0.478f, 0.412f, 1f);
    private static readonly Color UnlockedStatusColor = new(0.518f, 0.922f, 0.620f, 1f);
    private static readonly Color NextUnlockStatusColor = new(1f, 0.690f, 0.341f, 1f);
    private static readonly Color LockedStatusColor = new(0.486f, 0.620f, 0.722f, 1f);

    private StyleBoxFlat _wellNormalStyle;
    private StyleBoxFlat _wellLackingStyle;

    private int currentLevel = 1;

    private TextureRect _previewArt;
    private Label _lvCaption;
    private Label _lvCur;
    private Label _levelArrow;
    private Label _lvNext;
    private Label _descLabel;

    private Label _makeCur;
    private Label _makeArrow;
    private Label _makeNext;
    private Control _makeDeltaBox;
    private Label _makeDelta;
    private Label _cookStatus;
    private Label _decomposeStatus;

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

        _makeCur = GetNode<Label>("EffectsCard/LevelRow/Values/MakeCur");
        _makeArrow = GetNode<Label>("EffectsCard/LevelRow/Values/MakeArrow");
        _makeNext = GetNode<Label>("EffectsCard/LevelRow/Values/MakeNext");
        _makeDeltaBox = GetNode<Control>("EffectsCard/LevelRow/Values/MakeDeltaBox");
        _makeDelta = GetNode<Label>("EffectsCard/LevelRow/Values/MakeDeltaBox/MakeDelta");

        _cookStatus = GetNode<Label>("EffectsCard/CookRow/Status");
        _decomposeStatus = GetNode<Label>("EffectsCard/DecomposeRow/Status");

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
            GD.PrintErr("[WsUpgradeUi] PlayerManager 或 ConfigManager 未就绪");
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

    private static RoofWorkstation FindConfig(int level)
    {
        var dic = ConfigManager.Instance?.roofWorkstationDic;
        return dic != null && dic.TryGetValue(level, out var cfg) ? cfg : null;
    }

    private void RefreshDisplay()
    {
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;

        currentLevel = PlayerManager.Instance.WorkStationLevel;
        bool isUnlockStep = currentLevel == 1 && !PlayerManager.Instance.WorkstationUnlocked;
        bool isMaxLevel = currentLevel >= MaxLevel && PlayerManager.Instance.WorkstationUnlocked;

        int targetLevel = isUnlockStep ? 2 : Mathf.Clamp(currentLevel + 1, 1, MaxLevel);
        int previewLevel = isMaxLevel ? MaxLevel : targetLevel;
        if (_levelTextures != null && _levelTextures.Length > 0)
            _previewArt.Texture = _levelTextures[Mathf.Clamp(previewLevel, 1, _levelTextures.Length) - 1];

        var reqCfg = isUnlockStep ? FindConfig(1) : FindConfig(currentLevel + 1);
        bool showNext = !isMaxLevel && reqCfg != null;

        RefreshLevelAndDescription(isUnlockStep, isMaxLevel, showNext, targetLevel);
        RefreshStats(isUnlockStep, showNext, targetLevel);
        RefreshRequirements(reqCfg, isUnlockStep, isMaxLevel);
    }

    private void RefreshLevelAndDescription(bool isUnlockStep, bool isMaxLevel, bool showNext, int targetLevel)
    {
        if (isUnlockStep)
        {
            _lvCaption.Text = "修复设施";
            _lvCur.Text = "待修复";
            _levelArrow.Visible = showNext;
            _lvNext.Visible = showNext;
            _lvNext.Text = $"Lv.{targetLevel}";
            _descLabel.Text = "修缮天台破损工作台，解锁装备与工具制作。";
        }
        else if (isMaxLevel)
        {
            _lvCaption.Text = "当前等级";
            _lvCur.Text = $"Lv.{currentLevel}";
            _levelArrow.Visible = false;
            _lvNext.Visible = false;
            _descLabel.Text = "工作台已达最高等级，全部制作与拆解功能均已开放。";
        }
        else
        {
            _lvCaption.Text = "扩建等级";
            _lvCur.Text = $"Lv.{currentLevel}";
            _levelArrow.Visible = showNext;
            _lvNext.Visible = showNext;
            _lvNext.Text = $"Lv.{targetLevel}";
            _descLabel.Text = "扩建工作台设备，提升制作等级并解锁更多功能。";
        }
    }

    private void RefreshStats(bool isUnlockStep, bool showNext, int targetLevel)
    {
        int curVal = isUnlockStep ? 0 : currentLevel;
        _makeCur.Text = curVal.ToString();
        _makeArrow.Visible = showNext;
        _makeNext.Visible = showNext;
        _makeDeltaBox.Visible = showNext;
        if (showNext)
        {
            _makeNext.Text = targetLevel.ToString();
            _makeDelta.Text = $"+{Mathf.Max(0, targetLevel - curVal)}";
        }

        RefreshFeatureRow(_cookStatus, CookUnlockLevel, isUnlockStep, showNext, targetLevel);
        RefreshFeatureRow(_decomposeStatus, DecomposeUnlockLevel, isUnlockStep, showNext, targetLevel);
    }

    private void RefreshFeatureRow(Label status, int unlockLevel, bool isUnlockStep, bool showNext, int targetLevel)
    {
        bool unlockedNow = !isUnlockStep && currentLevel >= unlockLevel;
        bool unlocksNext = !unlockedNow && showNext && targetLevel >= unlockLevel;
        if (unlockedNow)
        {
            status.Text = "已解锁";
            status.AddThemeColorOverride("font_color", UnlockedStatusColor);
        }
        else if (unlocksNext)
        {
            status.Text = "未解锁 → 已解锁";
            status.AddThemeColorOverride("font_color", NextUnlockStatusColor);
        }
        else
        {
            status.Text = $"Lv.{unlockLevel} 解锁";
            status.AddThemeColorOverride("font_color", LockedStatusColor);
        }
    }

    private void RefreshRequirements(RoofWorkstation reqCfg, bool isUnlockStep, bool isMaxLevel)
    {
        bool showRequirements = !isMaxLevel && reqCfg != null;
        _reqHeadingWrap.Visible = showRequirements;
        _reqRow.Visible = showRequirements;
        _maxTip.Visible = !showRequirements;

        if (!showRequirements)
        {
            if (upgrade != null)
            {
                upgrade.Disabled = true;
                upgrade.Material = _disabledActionMaterial;
            }
            if (_upgradeLabel != null) _upgradeLabel.Text = "已满级";
            return;
        }

        _reqTitle.Text = isUnlockStep ? "修复需求" : "升级需求";
        if (upgrade != null)
        {
            upgrade.Disabled = false;
            upgrade.Material = null;
        }
        if (_upgradeLabel != null)
            _upgradeLabel.Text = isUnlockStep ? "修复工作台 »" : "升级工作台 »";

        for (int i = 0; i < _reqSlots.Length; i++)
        {
            int itemID = (reqCfg.ItemID != null && i < reqCfg.ItemID.Count) ? reqCfg.ItemID[i] : 0;
            int need = (reqCfg.ItemNum != null && i < reqCfg.ItemNum.Count) ? reqCfg.ItemNum[i] : 0;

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

        currentLevel = PlayerManager.Instance.WorkStationLevel;
        if (expectedLevel.HasValue && expectedLevel != currentLevel) return;
        bool isUnlock = currentLevel == 1 && !PlayerManager.Instance.WorkstationUnlocked;

        var cfg = isUnlock ? FindConfig(1) : FindConfig(currentLevel + 1);
        if (cfg == null)
        {
            UIManager.Instance.ShowCommonTips2("工作台已达最高等级，无法升级");
            return;
        }

        if (cfg.ItemID != null && cfg.ItemNum != null)
        {
            for (int i = 0; i < cfg.ItemID.Count; i++)
            {
                int itemID = cfg.ItemID[i];
                int need = i < cfg.ItemNum.Count ? cfg.ItemNum[i] : 0;
                if (need > 0 && GetItemHave(itemID) < need)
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
        if (GetParent()?.GetParent() is WorkstationUI host)
            host.RefreshHeader();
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
