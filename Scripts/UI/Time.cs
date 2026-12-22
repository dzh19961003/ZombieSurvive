using Godot;
using System;

public partial class Time : TextureButton
{
	private const int DuskPeriod = 2;
	private const double FadeOutSeconds = 0.45;
	private const double FadeInSeconds = 0.55;

	private static readonly Color NormalTimeColor = new(0.94f, 0.98f, 1f, 1f);
	private static readonly Color DuskTimeColor = new(1f, 0.66f, 0.28f, 1f);

	private Label _timeLabel;
	private TextureButton _day;
	private Label _dayCount;
	private Tween _labelTween;
	private bool _holdAutoRefresh;

	public override void _Ready()
	{
		_timeLabel = GetNodeOrNull<Label>("Label");
		_day       = GetNodeOrNull<TextureButton>("Day");
		_dayCount  = GetNodeOrNull<Label>("Day/DayCount");
		CallDeferred(nameof(DeferredSetup));
	}

	private void DeferredSetup()
	{
		var gm = GameManager.Instance;
		if (gm == null)
		{
			GD.PrintErr("[Time] GameManager.Instance 仍为 null，初始化失败！");
			return;
		}
		if (!_holdAutoRefresh)
			RefreshTimeDisplay();
		gm.TimeChanged += OnTimeChanged;
	}

	public override void _ExitTree()
	{
		KillLabelTween();
		if (GameManager.Instance != null)
		{
			GameManager.Instance.TimeChanged -= OnTimeChanged;
		}
	}

	private void KillLabelTween()
	{
		if (_labelTween != null && GodotObject.IsInstanceValid(_labelTween))
			_labelTween.Kill();
		_labelTween = null;
	}

	private void OnTimeChanged(int period, int day)
	{
		if (_holdAutoRefresh) return;
		RefreshTimeDisplay(period, day);
	}

	/// <summary>
	/// 挂起自动刷新，让探索地图在展开后再手动播放时段文字的渐隐渐显过渡动画。
	/// </summary>
	public void SetHoldAutoRefresh(bool hold)
	{
		_holdAutoRefresh = hold;
		if (!hold)
			RefreshTimeDisplay();
	}

	/// <summary>
	/// 准备从旧时段过渡到新时段：先停留在旧时段文字与颜色（alpha = 1）。
	/// </summary>
	public void PreparePeriodTransition(int fromPeriod, int day)
	{
		_holdAutoRefresh = true;
		KillLabelTween();
		ApplyPeriodVisual(fromPeriod, day);
		if (_timeLabel != null)
			_timeLabel.SelfModulate = Colors.White;
	}

	/// <summary>
	/// 播放时段文字的渐出 -> 切换文字与颜色 -> 渐入过渡动画。
	/// </summary>
	public void PlayPeriodTransition(int toPeriod, int day, double delaySeconds = 0.0)
	{
		_holdAutoRefresh = false;
		KillLabelTween();
		if (_timeLabel == null)
		{
			ApplyPeriodVisual(toPeriod, day);
			return;
		}

		_labelTween = CreateTween().SetIgnoreTimeScale(true);
		if (delaySeconds > 0.0)
			_labelTween.TweenInterval(delaySeconds);

		_labelTween.TweenProperty(_timeLabel, "self_modulate:a", 0f, FadeOutSeconds)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.InOut);
		_labelTween.TweenCallback(Callable.From(() => ApplyPeriodVisual(toPeriod, day)));
		_labelTween.TweenProperty(_timeLabel, "self_modulate:a", 1f, FadeInSeconds)
			.SetTrans(Tween.TransitionType.Sine)
			.SetEase(Tween.EaseType.Out);
	}

	private void ApplyPeriodVisual(int period, int day)
	{
		if (_timeLabel != null)
		{
			_timeLabel.Text = GameManager.Instance?.GetTimePeriodName(period) ?? "";
			_timeLabel.AddThemeColorOverride("font_color", period == DuskPeriod ? DuskTimeColor : NormalTimeColor);
		}
		if (_dayCount != null)
		{
			_dayCount.Text = $"第{day}天";
		}
	}

	private void RefreshTimeDisplay(int period, int day)
	{
		KillLabelTween();
		ApplyPeriodVisual(period, day);
		if (_timeLabel != null)
			_timeLabel.SelfModulate = Colors.White;
	}

	private void RefreshTimeDisplay()
	{
		var gm = GameManager.Instance;
		if (gm == null) return;
		RefreshTimeDisplay(gm.CurrentTimePeriod, gm.DayCount);
	}
}
