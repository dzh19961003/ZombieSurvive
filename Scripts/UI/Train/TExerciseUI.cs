using Godot;
using System;
using MyProject;

public partial class TExerciseUI : Control
{
    [Export] private ShaderMaterial _disabledActionMaterial;

    private static readonly Color StaminaNormalColor = new(0.863f, 0.933f, 0.976f, 1f);
    private static readonly Color InsufficientColor = new(1f, 0.478f, 0.412f, 1f);
    private static readonly Color ExpAmberColor = new(1f, 0.690f, 0.341f, 1f);
    private static readonly Color MutedColor = new(0.486f, 0.620f, 0.722f, 1f);
    private static readonly Color PillActiveTextColor = new(0.761f, 0.898f, 0.957f, 1f);

    private class Furniture
    {
        public string DisplayName;
        public string ExpLabel;
        public string ActionText;
        public PlayerManager.TrainStatType StatType;
    }

    private readonly Furniture[] _furnitures =
    {
        new() { DisplayName = "哑铃", ExpLabel = "力量经验", ActionText = "撸铁 »", StatType = PlayerManager.TrainStatType.Strength },
        new() { DisplayName = "跑步机", ExpLabel = "速度经验", ActionText = "跑步 »", StatType = PlayerManager.TrainStatType.Agility },
        new() { DisplayName = "书柜", ExpLabel = "智力经验", ActionText = "阅读 »", StatType = PlayerManager.TrainStatType.Intelligence },
    };

    private class RowUi
    {
        public Label Name;
        public Label Times;
        public Label ExpLabel;
        public Label ExpGain;
        public Label StaminaNum;
        public Button ActionBtn;
        public Label ActionLabel;
    }

    private readonly RowUi[] _rows = new RowUi[3];
    private Label _bottomNote;

    public override void _Ready()
    {
        _bottomNote = GetNode<Label>("BottomNote");

        for (int i = 0; i < _rows.Length; i++)
        {
            string row = $"Row{i + 1}";
            int index = i;
            var btn = GetNode<Button>($"{row}/ActionBtn");
            var ui = new RowUi
            {
                Name = GetNode<Label>($"{row}/Name"),
                Times = GetNode<Label>($"{row}/TimesPill/Times"),
                ExpLabel = GetNode<Label>($"{row}/ExpRow/ExpLabel"),
                ExpGain = GetNode<Label>($"{row}/ExpRow/ExpGain"),
                StaminaNum = GetNode<Label>($"{row}/StaminaNum"),
                ActionBtn = btn,
                ActionLabel = btn.GetNode<Label>("Label"),
            };
            ui.ActionBtn.Pressed += () => OnTrainPressed(index);
            _rows[i] = ui;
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
            GD.PrintErr("[TExerciseUI] PlayerManager 或 ConfigManager 未就绪");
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

    private void RefreshDisplay()
    {
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;

        int trainLevel = PlayerManager.Instance.TrainLevel;
        int staminaCost = PlayerManager.Instance.TrainStaminaCostValue;
        int finalExp = CalcFinalExp();

        RefreshFootnote(trainLevel);
        RefreshRows(staminaCost, finalExp);
    }

    private void RefreshFootnote(int trainLevel)
    {
        var cfg = GetLevelConfig(trainLevel);
        int equipPercent = cfg != null ? cfg.ExpAdd : 0;
        int totalBonus = GetPlayerExpBonusPercent() + equipPercent;
        if (_bottomNote != null)
            _bottomNote.Text = $"当前经验效率 {(totalBonus >= 0 ? "+" : "")}{totalBonus}% · 每日零点重置次数";
    }

    private void RefreshRows(int staminaCost, int finalExp)
    {
        int maxTimes = PlayerManager.Instance.MaxTrainTimes;
        bool noStamina = !PlayerManager.Instance.CanConsumeTrainStamina;

        for (int i = 0; i < _furnitures.Length; i++)
        {
            Furniture f = _furnitures[i];
            RowUi row = _rows[i];

            int used = PlayerManager.Instance.GetTrainTimes(i);
            bool timesUp = used >= maxTimes;

            row.Name.Text = f.DisplayName;
            row.ExpLabel.Text = f.ExpLabel;
            row.ExpGain.Text = $"+{finalExp}";
            row.ExpGain.AddThemeColorOverride("font_color", timesUp ? MutedColor : ExpAmberColor);

            row.Times.Text = $"今日 {used} / {maxTimes}";
            row.Times.AddThemeColorOverride("font_color", timesUp ? MutedColor : PillActiveTextColor);

            row.StaminaNum.Text = $"体力 ×{staminaCost}";
            row.StaminaNum.AddThemeColorOverride("font_color",
                timesUp ? MutedColor : (noStamina ? InsufficientColor : StaminaNormalColor));

            bool disabled = timesUp || noStamina;
            row.ActionBtn.Disabled = disabled;
            row.ActionBtn.Material = disabled ? _disabledActionMaterial : null;
            row.ActionLabel.Text = timesUp ? "今日已达上限" : f.ActionText;
            row.ActionLabel.AddThemeFontSizeOverride("font_size", timesUp ? 28 : 34);
        }
    }

    private void OnTrainPressed(int index)
    {
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;
        Furniture f = _furnitures[index];

        if (!PlayerManager.Instance.TrainUnlocked)
        {
            UIManager.Instance?.ShowCommonTips2("得先修好才能使用");
            return;
        }
        if (PlayerManager.Instance.GetTrainTimes(index) >= PlayerManager.Instance.MaxTrainTimes)
        {
            UIManager.Instance?.ShowCommonTips2("今天太累了，明天再锻炼吧");
            return;
        }
        if (!PlayerManager.Instance.TryConsumeTrainStamina())
        {
            UIManager.Instance?.ShowCommonTips2("体力不足，锻炼不动了");
            return;
        }

        int finalExp = CalcFinalExp();
        PlayerManager.Instance.GainTrainExp(f.StatType, finalExp);
        PlayerManager.Instance.AddTrainTimes(index);

        var activity = f.StatType switch
        {
            PlayerManager.TrainStatType.Strength => GameManager.HeroActivity.Dumbbell,
            PlayerManager.TrainStatType.Agility => GameManager.HeroActivity.Running,
            _ => GameManager.HeroActivity.Reading,
        };
        GameManager.Instance?.RecordHeroActivity(activity);
        GD.Print($"[TExerciseUI] {f.DisplayName}锻炼完成，获得{finalExp}经验");

        RefreshDisplay();
        if (GetParent()?.GetParent() is TrainUI host)
            host.RefreshHeader();

        UIManager.Instance?.ShowFurnitureActivity(activity, "自律中...", () =>
        {
            if (IsInstanceValid(this) && IsVisibleInTree())
                UIManager.Instance?.ShowCommonTips2($"{f.ExpLabel}+{finalExp}");
        });
    }

    private static RoofTrain GetLevelConfig(int level)
    {
        var dic = ConfigManager.Instance?.roofTrainDic;
        return dic != null && dic.TryGetValue(level, out var cfg) ? cfg : null;
    }

    private static int GetPlayerExpBonusPercent()
    {
        if (PlayerManager.Instance == null) return 0;
        double bonus = PlayerManager.Instance.Intelligence * Consts.expPerIntellect
                     + (PlayerManager.Instance.Exp_acq_rate - 1.0) * 100.0;
        return (int)Math.Round(bonus);
    }

    private static int CalcFinalExp()
    {
        if (PlayerManager.Instance == null || ConfigManager.Instance == null) return Consts.trainExp;

        var cfg = GetLevelConfig(PlayerManager.Instance.TrainLevel);
        int trainBonusPercent = cfg != null ? cfg.ExpAdd : 0;

        double playerBonusPercent = PlayerManager.Instance.Intelligence * Consts.expPerIntellect
                                  + (PlayerManager.Instance.Exp_acq_rate - 1.0) * 100.0;

        return (int)Math.Round(Consts.trainExp * (1.0 + (playerBonusPercent + trainBonusPercent) / 100.0));
    }
}
