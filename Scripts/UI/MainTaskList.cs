using Godot;
using System.Collections.Generic;

/// <summary>
/// 主界面（MainUI）左上角任务提示栏（方案 B：轻量深海蓝左到右渐隐底带 + 左侧暖金细竖线）：
/// - 实时根据当前任务条数动态调整背景高度，无任务时自动隐藏
/// - 完成任务时：前置方框内渐出绿勾 -> 停留 1 秒 -> 整行文本与绿勾一同渐出消失
/// - 若玩家在仓库等遮罩界面内达成条件，会等返回基地主界面后再播放完成动画，确保肉眼可见
/// </summary>
public partial class MainTaskList : Control
{
    private const float BoxSize = 30f;
    private const float RowMinHeight = 46f;
    private const float VerticalPadding = 11f;
    private const double CheckFadeInSeconds = 0.28;
    private const double CompletedHoldSeconds = 1.0;
    private const double RowFadeOutSeconds = 0.35;
    private const double CollapseSeconds = 0.18;

    private sealed partial class CheckmarkDraw : Control
    {
        private static readonly Color CheckColor = Color.FromHtml("#6ef28a");

        public override void _Draw()
        {
            Vector2[] points =
            [
                new Vector2(5f, 15.5f),
                new Vector2(12f, 22.5f),
                new Vector2(25f, 7.5f),
            ];
            DrawPolyline(points, CheckColor, 4.0f, true);
        }
    }

    private sealed class TaskRowView
    {
        public string Id;
        public Control RowContainer;
        public Panel Checkbox;
        public CheckmarkDraw Checkmark;
        public Label TextLabel;
        public bool Completing;
        public Tween AnimTween;
    }

    private TextureRect _backdrop;
    private Panel _accentBar;
    private VBoxContainer _rowsBox;
    private TaskManager _taskManager;

    private readonly Dictionary<string, TaskRowView> _rows = new();
    private readonly List<string> _pendingCompletionIds = new();

    private StyleBoxFlat _boxPendingStyle;
    private StyleBoxFlat _boxDoneStyle;
    private Tween _panelFadeTween;
    private double _unblockedDelay;

    public override void _Ready()
    {
        _backdrop = GetNode<TextureRect>("%Backdrop");
        _accentBar = GetNode<Panel>("%AccentBar");
        _rowsBox = GetNode<VBoxContainer>("%RowsBox");
        _rowsBox.SortChildren += SyncBackdropHeight;

        _boxPendingStyle = MakeBox(new Color(0.015f, 0.075f, 0.125f, 0.92f), new Color(0.45f, 0.76f, 0.90f, 0.95f));
        _boxDoneStyle = MakeBox(new Color(0.14f, 0.36f, 0.22f, 0.94f), new Color(0.48f, 0.90f, 0.58f, 0.98f));

        SetProcess(false);
        CallDeferred(nameof(BindTaskManager));
    }

    public override void _ExitTree()
    {
        UnbindTaskManager();
    }

    private void BindTaskManager()
    {
        var manager = TaskManager.Instance;
        if (manager == null || manager == _taskManager)
            return;

        UnbindTaskManager();
        _taskManager = manager;
        _taskManager.TaskAdded += OnTaskAdded;
        _taskManager.TaskCompleted += OnTaskCompleted;
        _taskManager.TasksReset += RebuildFromManager;
        RebuildFromManager();
    }

    private void UnbindTaskManager()
    {
        if (IsInstanceValid(_taskManager))
        {
            _taskManager.TaskAdded -= OnTaskAdded;
            _taskManager.TaskCompleted -= OnTaskCompleted;
            _taskManager.TasksReset -= RebuildFromManager;
        }
        _taskManager = null;
    }

    private void RebuildFromManager()
    {
        _panelFadeTween?.Kill();
        _panelFadeTween = null;
        _pendingCompletionIds.Clear();
        SetProcess(false);

        foreach (var row in _rows.Values)
            row.AnimTween?.Kill();
        _rows.Clear();

        foreach (Node child in _rowsBox.GetChildren())
        {
            _rowsBox.RemoveChild(child);
            child.QueueFree();
        }

        if (_taskManager != null)
        {
            foreach (var def in _taskManager.GetActiveTasks())
                AddRowImmediate(def, animateIn: false);
        }

        if (_rows.Count > 0)
        {
            Modulate = Colors.White;
            _backdrop.Modulate = Colors.White;
            _accentBar.Modulate = Colors.White;
            Visible = true;
            CallDeferred(nameof(SyncBackdropHeight));
        }
        else
        {
            Visible = false;
        }
    }

    private void OnTaskAdded(TaskManager.TaskDefinition def)
    {
        if (_rows.ContainsKey(def.Id))
            return;

        bool wasHidden = !Visible || _rows.Count == 0;
        AddRowImmediate(def, animateIn: !wasHidden);

        if (wasHidden)
        {
            _panelFadeTween?.Kill();
            Visible = true;
            _backdrop.Modulate = Colors.White;
            _accentBar.Modulate = Colors.White;
            Modulate = new Color(1f, 1f, 1f, 0f);
            _panelFadeTween = CreateTween();
            _panelFadeTween.TweenProperty(this, "modulate:a", 1f, 0.25);
        }
        else
        {
            _panelFadeTween?.Kill();
            Modulate = Colors.White;
            _backdrop.Modulate = Colors.White;
            _accentBar.Modulate = Colors.White;
        }

        SyncBackdropHeight();
        CallDeferred(nameof(SyncBackdropHeight));
    }

    private void AddRowImmediate(TaskManager.TaskDefinition def, bool animateIn)
    {
        var rowClip = new Control
        {
            Name = $"TaskRow_{def.Id}",
            CustomMinimumSize = new Vector2(0f, RowMinHeight),
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };

        var hbox = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hbox.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        hbox.AddThemeConstantOverride("separation", 14);
        rowClip.AddChild(hbox);

        var boxWrap = new CenterContainer
        {
            CustomMinimumSize = new Vector2(BoxSize + 2f, RowMinHeight),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        hbox.AddChild(boxWrap);

        var checkbox = new Panel
        {
            CustomMinimumSize = Vector2.One * BoxSize,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        checkbox.AddThemeStyleboxOverride("panel", _boxPendingStyle);
        boxWrap.AddChild(checkbox);

        var checkmark = new CheckmarkDraw
        {
            Name = "Checkmark",
            CustomMinimumSize = Vector2.One * BoxSize,
            PivotOffset = Vector2.One * (BoxSize / 2f),
            Modulate = new Color(1f, 1f, 1f, 0f),
            Scale = new Vector2(0.72f, 0.72f),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        checkmark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        checkbox.AddChild(checkmark);

        var label = new Label
        {
            Text = def.Title,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 34);
        label.AddThemeColorOverride("font_color", new Color(0.988f, 0.969f, 0.902f, 1f));
        label.AddThemeColorOverride("font_outline_color", new Color(0.012f, 0.055f, 0.095f, 0.88f));
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeColorOverride("font_shadow_color", new Color(0.008f, 0.032f, 0.056f, 0.80f));
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 2);
        hbox.AddChild(label);

        _rowsBox.AddChild(rowClip);

        var view = new TaskRowView
        {
            Id = def.Id,
            RowContainer = rowClip,
            Checkbox = checkbox,
            Checkmark = checkmark,
            TextLabel = label,
        };
        _rows[def.Id] = view;

        if (animateIn)
        {
            rowClip.Modulate = new Color(1f, 1f, 1f, 0f);
            view.AnimTween = CreateTween();
            view.AnimTween.TweenProperty(rowClip, "modulate:a", 1f, 0.22);
        }
    }

    private void OnTaskCompleted(string taskId)
    {
        if (!_rows.TryGetValue(taskId, out var view) || view.Completing)
            return;

        // 基地与地图共用任务数据，仅在当前可见的界面播放完成动画。
        if (!IsVisibleInTree())
        {
            RebuildFromManager();
            return;
        }

        // 若主界面当前被仓库等全屏弹窗遮挡，等返回基地后再播放绿勾与渐出动画
        if (CanPlayCompletionNow())
        {
            PlayCompletionSequence(view);
        }
        else if (!_pendingCompletionIds.Contains(taskId))
        {
            _pendingCompletionIds.Add(taskId);
            _unblockedDelay = 0.16;
            SetProcess(true);
        }
    }

    public override void _Process(double delta)
    {
        if (_pendingCompletionIds.Count == 0)
        {
            SetProcess(false);
            return;
        }

        if (!CanPlayCompletionNow())
        {
            _unblockedDelay = 0.16;
            return;
        }

        _unblockedDelay -= delta;
        if (_unblockedDelay > 0)
            return;

        var ready = new List<string>(_pendingCompletionIds);
        _pendingCompletionIds.Clear();
        SetProcess(false);

        foreach (string id in ready)
        {
            if (_rows.TryGetValue(id, out var view) && !view.Completing)
                PlayCompletionSequence(view);
        }
    }

    private bool CanPlayCompletionNow()
    {
        return IsVisibleInTree() && (Owner is ExploreMap || UIManager.Instance?.IsSceneClickBlocked() != true);
    }

    private void PlayCompletionSequence(TaskRowView view)
    {
        view.Completing = true;
        view.AnimTween?.Kill();

        view.Checkbox.AddThemeStyleboxOverride("panel", _boxDoneStyle);
        view.Checkmark.QueueRedraw();

        var tween = CreateTween();
        view.AnimTween = tween;

        // 1. 绿勾渐出（附带轻微舒展）+ 文本微微转为完成态浅绿
        var startColor = new Color(0.988f, 0.969f, 0.902f, 1f);
        var doneColor = new Color(0.76f, 0.93f, 0.81f, 0.94f);
        tween.SetParallel(true);
        tween.TweenProperty(view.Checkmark, "modulate:a", 1f, CheckFadeInSeconds)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(view.Checkmark, "scale", Vector2.One, CheckFadeInSeconds)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenMethod(Callable.From<float>(t =>
        {
            if (IsInstanceValid(view.TextLabel))
                view.TextLabel.AddThemeColorOverride("font_color", startColor.Lerp(doneColor, t));
        }), 0f, 1f, CheckFadeInSeconds);

        // 2. 等待 1 秒
        tween.SetParallel(false);
        tween.TweenInterval(CompletedHoldSeconds);

        // 3. 整条文本和绿勾一起渐出消失
        tween.TweenCallback(Callable.From(() => BeginFadeOutAndRemove(view)));
    }

    private void BeginFadeOutAndRemove(TaskRowView view)
    {
        if (!IsInstanceValid(view.RowContainer))
            return;

        bool isLastRemaining = _rows.Count <= 1;
        var tween = CreateTween();
        view.AnimTween = tween;

        if (isLastRemaining)
        {
            // 最后一条任务时，背景条带与该行一起柔和渐出，随后隐藏
            _panelFadeTween?.Kill();
            _panelFadeTween = CreateTween().SetParallel(true);
            _panelFadeTween.TweenProperty(_backdrop, "modulate:a", 0f, RowFadeOutSeconds)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            _panelFadeTween.TweenProperty(_accentBar, "modulate:a", 0f, RowFadeOutSeconds)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);

            tween.TweenProperty(view.RowContainer, "modulate:a", 0f, RowFadeOutSeconds)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tween.TweenCallback(Callable.From(() => FinishRemoveRow(view)));
        }
        else
        {
            // 还有其他任务时，该行先渐出，再平滑收拢高度并实时更新背景条带高度
            tween.TweenProperty(view.RowContainer, "modulate:a", 0f, RowFadeOutSeconds)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
            tween.TweenMethod(Callable.From<float>(h =>
            {
                if (!IsInstanceValid(view.RowContainer)) return;
                view.RowContainer.CustomMinimumSize = new Vector2(0f, h);
                SyncBackdropHeight();
            }), RowMinHeight, 0f, CollapseSeconds)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
            tween.TweenCallback(Callable.From(() => FinishRemoveRow(view)));
        }
    }

    private void FinishRemoveRow(TaskRowView view)
    {
        _rows.Remove(view.Id);
        if (IsInstanceValid(view.RowContainer))
        {
            if (view.RowContainer.GetParent() == _rowsBox)
                _rowsBox.RemoveChild(view.RowContainer);
            view.RowContainer.QueueFree();
        }

        if (_rows.Count == 0)
        {
            Visible = false;
            Modulate = Colors.White;
            _backdrop.Modulate = Colors.White;
            _accentBar.Modulate = Colors.White;
        }
        else
        {
            Modulate = Colors.White;
            _backdrop.Modulate = Colors.White;
            _accentBar.Modulate = Colors.White;
            SyncBackdropHeight();
            CallDeferred(nameof(SyncBackdropHeight));
        }
    }

    private void SyncBackdropHeight()
    {
        if (_rowsBox == null || _backdrop == null || _accentBar == null)
            return;

        float contentHeight = _rowsBox.GetCombinedMinimumSize().Y;
        if (contentHeight <= 0.5f)
        {
            int count = _rowsBox.GetChildCount();
            if (count <= 0) return;
            contentHeight = count * RowMinHeight + Mathf.Max(0, count - 1) * 5f;
        }

        float totalHeight = contentHeight + VerticalPadding * 2f;
        _rowsBox.Size = new Vector2(_rowsBox.Size.X, contentHeight);
        _backdrop.Position = new Vector2(0f, -VerticalPadding);
        _backdrop.Size = new Vector2(_backdrop.Size.X, totalHeight);
        _accentBar.Position = new Vector2(0f, -VerticalPadding);
        _accentBar.Size = new Vector2(_accentBar.Size.X, totalHeight);
        Size = new Vector2(_backdrop.Size.X, contentHeight);
    }

    private static StyleBoxFlat MakeBox(Color bg, Color border)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomRight = 5,
            CornerRadiusBottomLeft = 5,
        };
        style.SetBorderWidthAll(3);
        return style;
    }
}
