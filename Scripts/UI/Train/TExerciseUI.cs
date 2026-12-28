using Godot;
using MyProject;

public partial class TExerciseUI : Control
{
    [Export] private ShaderMaterial _disabledActionMaterial;

    private static readonly Color StaminaNormalColor = new(0.863f, 0.933f, 0.976f, 1f);
    private static readonly Color InsufficientColor = new(1f, 0.478f, 0.412f, 1f);
    private static readonly Color ExpAmberColor = new(1f, 0.635f, 0.204f, 1f);
    private static readonly Color MutedColor = new(0.486f, 0.620f, 0.722f, 1f);
    private static readonly Color PillActiveTextColor = new(0.761f, 0.898f, 0.957f, 1f);

    private class Furniture
    {
        public string DisplayName;
        public string ActionText;
        public PlayerManager.TrainStatType StatType;
    }

    private readonly Furniture[] _furnitures =
    {
        new() { DisplayName = "哑铃", ActionText = "撸铁 »", StatType = PlayerManager.TrainStatType.Strength },
        new() { DisplayName = "跑步机", ActionText = "跑步 »", StatType = PlayerManager.TrainStatType.Agility },
        new() { DisplayName = "书柜", ActionText = "阅读 »", StatType = PlayerManager.TrainStatType.Intelligence },
    };

    private class RowUi
    {
        public Label StatValue;
        public Label Times;
        public Label ExpValue;
        public Label ExpGain;
        public ProgressBar ExpProgress;
        public Label StaminaNum;
        public Button ActionBtn;
        public Label ActionLabel;
    }

    private readonly RowUi[] _rows = new RowUi[3];

    public override void _Ready()
    {
        for (int i = 0; i < _rows.Length; i++)
        {
            string row = $"Row{i + 1}";
            int index = i;
            var btn = GetNode<Button>($"{row}/ActionBtn");
            var ui = new RowUi
            {
                StatValue = GetNode<Label>($"{row}/Title/StatValue"),
                Times = GetNode<Label>($"{row}/TimesPill/Times"),
                ExpValue = GetNode<Label>($"{row}/ExpRow/ExpValue"),
                ExpGain = GetNode<Label>($"{row}/ExpGain"),
                ExpProgress = GetNode<ProgressBar>($"{row}/ExpTrack/Progress"),
                StaminaNum = GetNode<Label>($"{row}/StaminaNum"),
                ActionBtn = btn,
                ActionLabel = btn.GetNode<Label>("Label"),
            };
            ui.ExpProgress.MaxValue = PlayerManager.ExpMax;
            ButtonPressScale.AttachWithClick(btn);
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
        if (PlayerManager.Instance is not { } player || ConfigManager.Instance == null) return;

        RefreshRows(player);
    }

    private void RefreshRows(PlayerManager player)
    {
        int maxTimes = player.MaxTrainTimes;
        int staminaCost = player.TrainStaminaCostValue;
        bool noStamina = !player.CanConsumeTrainStamina;

        for (int i = 0; i < _furnitures.Length; i++)
        {
            Furniture f = _furnitures[i];
            RowUi row = _rows[i];

            int used = player.GetTrainTimes(i);
            bool timesUp = used >= maxTimes;

            var (stat, experience) = f.StatType switch
            {
                PlayerManager.TrainStatType.Strength => (player.Strength, player.Strength_exp),
                PlayerManager.TrainStatType.Agility => (player.Agility, player.Agility_exp),
                _ => (player.Intelligence, player.Intelligence_exp),
            };
            row.StatValue.Text = stat.ToString();
            row.ExpValue.Text = $"{experience} / {PlayerManager.ExpMax}";
            row.ExpProgress.Value = experience;
            row.ExpGain.Text = $"+{player.PreviewTrainingExperience(f.StatType)}";
            row.ExpGain.AddThemeColorOverride("font_color", timesUp ? MutedColor : ExpAmberColor);

            row.Times.Text = $"今日 {used} / {maxTimes}";
            row.Times.AddThemeColorOverride("font_color", timesUp ? MutedColor : PillActiveTextColor);

            row.StaminaNum.Text = $"基地体力 ×{staminaCost}";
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
        if (PlayerManager.Instance is not { } player || ConfigManager.Instance == null) return;
        Furniture f = _furnitures[index];

        if (!player.TrainUnlocked)
        {
            UIManager.Instance?.ShowCommonTips2("得先修好才能使用");
            return;
        }
        if (player.GetTrainTimes(index) >= player.MaxTrainTimes)
        {
            UIManager.Instance?.ShowCommonTips2("今天太累了，明天再锻炼吧");
            return;
        }
        if (!player.TryConsumeTrainStamina())
        {
            UIManager.Instance?.ShowCommonTips2("基地体力不足，锻炼不动了");
            return;
        }

        int finalExp = player.GainTrainExp(f.StatType);
        player.AddTrainTimes(index);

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

        UIManager.Instance?.ShowFurnitureActivity(activity, "自律中...");
    }
}
