using Godot;
using System;
using MyProject;

public partial class TExerciseUI : Control
{
	[Export] private ShaderMaterial _disabledActionMaterial;

	private static readonly Color InsufficientColor = new(1f, 0.47f, 0.42f);

	private class Furniture
	{
		public string DisplayName;
		public string ExpLabel;
		public string ActionText;
		public PlayerManager.TrainStatType StatType;
	}

	private readonly Furniture[] _furnitures = new Furniture[]
	{
		new Furniture { DisplayName = "哑铃", ExpLabel = "力量经验", ActionText = "撸铁", StatType = PlayerManager.TrainStatType.Strength },
		new Furniture { DisplayName = "跑步机", ExpLabel = "速度经验", ActionText = "跑步", StatType = PlayerManager.TrainStatType.Agility },
		new Furniture { DisplayName = "书柜", ExpLabel = "智力经验", ActionText = "阅读", StatType = PlayerManager.TrainStatType.Intelligence },
	};

	private class RowUi
	{
		public Label Name;
		public RichTextLabel ExpText;
		public RichTextLabel Times;
		public Label StaminaNum;
		public Button ActionBtn;
		public Label StatusTip;
	}

	private readonly RowUi[] _rows = new RowUi[3];

	private Label _levelValue;
	private Label _expValue;

	public override void _Ready()
	{
		_levelValue = GetNode<Label>("Summary/LevelValue");
		_expValue = GetNode<Label>("Summary/ExpValue");

		for (int i = 0; i < _rows.Length; i++)
		{
			string row = $"Row{i + 1}";
			int index = i;
			var ui = new RowUi
			{
				Name = GetNode<Label>($"{row}/Name"),
				ExpText = GetNode<RichTextLabel>($"{row}/ExpText"),


				Times = GetNode<RichTextLabel>($"{row}/Times"),
				StaminaNum = GetNode<Label>($"{row}/StaminaNum"),
				ActionBtn = GetNode<Button>($"{row}/ActionBtn"),
				StatusTip = GetNode<Label>($"{row}/StatusTip"),
			};
			ui.ActionBtn.Pressed += () => OnTrainPressed(index);
			_rows[i] = ui;
		}

		CallDeferred(nameof(DeferredInit));
	}

	public override void _ExitTree()
	{
		if (PlayerManager.Instance != null)
		{
			PlayerManager.Instance.GetItem -= OnPlayerDataChanged;
		}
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

	private void OnPlayerDataChanged()
	{
		CallDeferred(nameof(RefreshDisplay));
	}

	private void OnVisibilityChanged()
	{
		if (Visible) RefreshDisplay();
	}

	private void RefreshDisplay()
	{
		if (PlayerManager.Instance == null || ConfigManager.Instance == null) return;

		int trainLevel = PlayerManager.Instance.TrainLevel;
		// 单次锻炼消耗的玩家体力（10027）
		int staminaCost = PlayerManager.Instance.TrainStaminaCostValue;
		int finalExp = CalcFinalExp();

		RefreshSummary(trainLevel);
		RefreshRows(staminaCost, finalExp);
	}

	// 顶部概要：自律区当前等级 + 当前经验效率
	private void RefreshSummary(int trainLevel)
	{
		_levelValue.Text = $"Lv.{trainLevel}";

		var cfg = GetLevelConfig(trainLevel);
		int equipPercent = cfg != null ? cfg.ExpAdd : 0;
		_expValue.Text = $"+{GetPlayerExpBonusPercent() + equipPercent}%";
	}

	private void RefreshRows(int staminaCost, int finalExp)
	{
		int maxTimes = PlayerManager.Instance.MaxTrainTimes;
		for (int i = 0; i < _furnitures.Length; i++)
		{
			Furniture f = _furnitures[i];
			RowUi row = _rows[i];

			row.Name.Text = f.DisplayName;
			row.ActionBtn.Text = f.ActionText;
			// 经验文案：展示实际可获得经验
			row.ExpText.Text = $"{f.ExpLabel} [color=#ffb35c]+{finalExp}[/color]";

			// 今日次数
			int used = PlayerManager.Instance.GetTrainTimes(i);
			row.Times.Text = $"今日次数 [color=#ffb35c]{used} / {maxTimes}[/color]";

			// 体力消耗
			row.StaminaNum.Text = $"体力 ×{staminaCost}";
			bool noStamina = !PlayerManager.Instance.CanConsumeTrainStamina;
			row.StaminaNum.AddThemeColorOverride("font_color", noStamina ? InsufficientColor : Colors.White);

			// 次数用尽或体力不足
			bool timesUp = used >= maxTimes;
			row.ActionBtn.Disabled = timesUp || noStamina;
			row.ActionBtn.Material = row.ActionBtn.Disabled ? _disabledActionMaterial : null;
			row.StatusTip.Text = timesUp ? "今日次数已用尽" : (noStamina ? "体力不足" : "");
			row.StatusTip.Visible = timesUp || noStamina;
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
		// 扣玩家体力（10027）
		if (!PlayerManager.Instance.TryConsumeTrainStamina())
		{
			UIManager.Instance?.ShowCommonTips2("体力不足，锻炼不动了");
			return;
		}

		// 发放最终经验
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
		UIManager.Instance?.ShowFurnitureActivity(activity, "自律中...", () =>
		{
			if (IsInstanceValid(this) && IsVisibleInTree())
				UIManager.Instance?.ShowCommonTips2($"{f.ExpLabel}+{finalExp}");
		});
	}

	// 自律区当前等级配置
	private RoofTrain GetLevelConfig(int level)
	{
		var dic = ConfigManager.Instance?.roofTrainDic;
		if (dic == null) return null;
		return dic.ContainsKey(level) ? dic[level] : null;
	}

	// 玩家经验获取效率加成：智力加成 + 状态/天赋等效率加成
	private int GetPlayerExpBonusPercent()
	{
		if (PlayerManager.Instance == null) return 0;
		double bonus = PlayerManager.Instance.Intelligence * Consts.expPerIntellect
		             + (PlayerManager.Instance.Exp_acq_rate - 1.0) * 100.0;
		return (int)Math.Round(bonus);
	}

	// 最终锻炼经验 = trainExp × (1 + 玩家加成% + 自律区等级加成%)
	private int CalcFinalExp()
	{
		if (PlayerManager.Instance == null || ConfigManager.Instance == null) return Consts.trainExp;

		var cfg = GetLevelConfig(PlayerManager.Instance.TrainLevel);
		int trainBonusPercent = cfg != null ? cfg.ExpAdd : 0;

		double playerBonusPercent = PlayerManager.Instance.Intelligence * Consts.expPerIntellect
		                          + (PlayerManager.Instance.Exp_acq_rate - 1.0) * 100.0;

		return (int)Math.Round(Consts.trainExp * (1.0 + (playerBonusPercent + trainBonusPercent) / 100.0));
	}
}
