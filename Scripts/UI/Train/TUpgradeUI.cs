using Godot;
using System;
using MyProject;

public partial class TUpgradeUI : Control
{
    [Export] public BaseButton upgrade;
    [Export] private ShaderMaterial _disabledActionMaterial;
    [Export] private Texture2D[] _levelTextures = [];

    private const int MaxLevel = 5;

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

    private Label _expCur;
    private Label _expArrow;
    private Label _expNext;
    private Control _expDeltaBox;
    private Label _expDelta;

    private Label _timesCur;
    private Label _timesArrow;
    private Label _timesNext;
    private Control _timesDeltaBox;
    private Label _timesDelta;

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

        _expCur = GetNode<Label>("EffectsCard/ExpRow/Values/ExpCur");
        _expArrow = GetNode<Label>("EffectsCard/ExpRow/Values/ExpArrow");
        _expNext = GetNode<Label>("EffectsCard/ExpRow/Values/ExpNext");
        _expDeltaBox = GetNode<Control>("EffectsCard/ExpRow/Values/ExpDeltaBox");
        _expDelta = GetNode<Label>("EffectsCard/ExpRow/Values/ExpDeltaBox/ExpDelta");

        _timesCur = GetNode<Label>("EffectsCard/TimesRow/Values/TimesCur");
        _timesArrow = GetNode<Label>("EffectsCard/TimesRow/Values/TimesArrow");
        _timesNext = GetNode<Label>("EffectsCard/TimesRow/Values/TimesNext");
        _timesDeltaBox = GetNode<Control>("EffectsCard/TimesRow/Values/TimesDeltaBox");
        _timesDelta = GetNode<Label>("EffectsCard/TimesRow/Values/TimesDeltaBox/TimesDelta");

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
            GD.PrintErr("[TUpgradeUI] PlayerManager 或 ConfigManager 未就绪");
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

    private static RoofTrain FindConfig(int level)
    {
        var dic = ConfigManager.Instance?.roofTrainDic;
        return dic != null && dic.TryGetValue(level, out var cfg) ? cfg : null;
    }

    private void RefreshDisplay()
    {
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;

        currentLevel = PlayerManager.Instance.TrainLevel;
        bool isUnlockStep = currentLevel == 1 && !PlayerManager.Instance.TrainUnlocked;
        bool isMaxLevel = currentLevel >= MaxLevel && PlayerManager.Instance.TrainUnlocked;

        int targetLevel = isUnlockStep ? 2 : Mathf.Clamp(currentLevel + 1, 1, MaxLevel);
        int previewLevel = isMaxLevel ? MaxLevel : targetLevel;
        if (_levelTextures != null && _levelTextures.Length > 0)
            _previewArt.Texture = _levelTextures[Mathf.Clamp(previewLevel, 1, _levelTextures.Length) - 1];

        var curCfg = FindConfig(currentLevel);
        var nextCfg = FindConfig(targetLevel);
        var reqCfg = isUnlockStep ? FindConfig(1) : FindConfig(currentLevel + 1);
        bool showNext = !isMaxLevel && nextCfg != null && reqCfg != null;

        RefreshLevelAndDescription(isUnlockStep, isMaxLevel, showNext, targetLevel);
        RefreshStats(curCfg, nextCfg, isUnlockStep, showNext);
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
            _descLabel.Text = "修缮天台锻炼与阅读角，解锁角色属性训练。";
        }
        else if (isMaxLevel)
        {
            _lvCaption.Text = "当前等级";
            _lvCur.Text = $"Lv.{currentLevel}";
            _levelArrow.Visible = false;
            _lvNext.Visible = false;
            _descLabel.Text = "自律区已达最高等级，提供最高训练效率与次数。";
        }
        else
        {
            _lvCaption.Text = "扩建等级";
            _lvCur.Text = $"Lv.{currentLevel}";
            _levelArrow.Visible = showNext;
            _lvNext.Visible = showNext;
            _lvNext.Text = $"Lv.{targetLevel}";
            _descLabel.Text = "升级健身与阅读器材，提升经验效率与每日次数。";
        }
    }

    // 经验获取效率 / 单项每日次数（去量词化，纯数字展示）
    private void RefreshStats(RoofTrain curCfg, RoofTrain nextCfg, bool isUnlockStep, bool showNext)
    {
        int playerPercent = GetPlayerExpBonusPercent();
        int curExp = isUnlockStep ? 0 : (playerPercent + (curCfg?.ExpAdd ?? 0));
        int curTimes = isUnlockStep ? 0 : (curCfg?.MaxTrainTimes ?? 0);

        _expCur.Text = curExp > 0 ? $"+{curExp}%" : $"{curExp}%";
        _timesCur.Text = curTimes.ToString();

        _expArrow.Visible = showNext;
        _expNext.Visible = showNext;
        _expDeltaBox.Visible = showNext;

        _timesArrow.Visible = showNext;
        _timesNext.Visible = showNext;
        _timesDeltaBox.Visible = showNext;

        if (showNext)
        {
            int nextExp = playerPercent + (nextCfg?.ExpAdd ?? 0);
            int nextTimes = nextCfg?.MaxTrainTimes ?? curTimes;

            _expNext.Text = nextExp > 0 ? $"+{nextExp}%" : $"{nextExp}%";
            _timesNext.Text = nextTimes.ToString();

            _expDelta.Text = $"+{Mathf.Max(0, nextExp - curExp)}%";
            _timesDelta.Text = $"+{Mathf.Max(0, nextTimes - curTimes)}";
        }
    }

    private static int GetPlayerExpBonusPercent()
    {
        if (PlayerManager.Instance == null) return 0;
        double bonus = PlayerManager.Instance.Intelligence * Consts.expPerIntellect
                     + (PlayerManager.Instance.Exp_acq_rate - 1.0) * 100.0;
        return (int)Math.Round(bonus);
    }

    private void RefreshRequirements(RoofTrain cfg, bool isUnlockStep, bool isMaxLevel)
    {
        bool showRequirements = !isMaxLevel && cfg != null;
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
            _upgradeLabel.Text = isUnlockStep ? "修复自律区 »" : "升级自律区 »";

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

        currentLevel = PlayerManager.Instance.TrainLevel;
        if (expectedLevel.HasValue && expectedLevel != currentLevel) return;
        bool isUnlock = currentLevel == 1 && !PlayerManager.Instance.TrainUnlocked;

        var cfg = isUnlock ? FindConfig(1) : FindConfig(currentLevel + 1);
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
            UIManager.Instance.ShowFurnitureUpgrade(FurnitureActivityPopup.UpgradeTarget.Train, () =>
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
            PlayerManager.Instance.SetTrainUnlocked(true);
            GD.Print("[TUpgradeUI] 自律区已修复");
        }
        else
        {
            currentLevel++;
            PlayerManager.Instance.SetTrainLevel(currentLevel);
            GD.Print($"[TUpgradeUI] 升级成功，当前等级：{currentLevel}");
        }

        RefreshDisplay();
        if (GetParent()?.GetParent() is TrainUI host)
            host.RefreshHeader();
    }

    private static bool IsEnough(int itemID, int need) => need == 0 || GetItemHave(itemID) >= need;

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
