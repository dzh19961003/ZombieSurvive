using Godot;
using MyProject;
using System;
using System.Diagnostics;

/// <summary>
/// 日记面板：顶部显示"X日"，正文"点按续写"逐段显示。
/// 第一段停顿后自动出现，第二段起点屏幕出下一段；
/// 灰色"点击续写日记"提示紧贴当前最后一段下方（每帧跟随），持续淡入淡出。
/// 由 StartMenu.OpenDiary() 创建并调用 Show()。
/// </summary>
public partial class DiaryUI : Control
{
    private const float PenFadeInSeconds = 0.18f;
    private const float PenPassSeconds = 0.75f;
    private const float PenFadeOutStart = PenPassSeconds - 0.15f;
    private const float PenReferencePageHeight = 1695.0f;
    private const float PenLowestTipRatio = 5.0f / 6.0f;

    private Label dateLabel;
    private VBoxContainer contentBox;
    private Button closeBtn;
    private Label hintLabel;
    private Panel panel;
    private Node2D _pen;
    private Label _pendingParagraph;
    private Label _penParagraph;
    private int _penPasses;
    private long? _penStartedAt;

    // 提示的淡入淡出计时（0~1 三角波，来回变透明）
    private float _hintTimer;

    public override void _Ready()
    {
        dateLabel = GetNode<Label>("Panel/TitleRow/dateLabel");
        contentBox = GetNode<VBoxContainer>("Panel/ContentBox");
        closeBtn = GetNode<Button>("Panel/CloseBtn");
        panel = GetNode<Panel>("Panel");
        _pen = GetNode<Node2D>("Panel/Pen");
        // 提示 Label 在 Panel 下（不在 ContentBox 里），自己控制坐标
        hintLabel = GetNode<Label>("Panel/HintLabel");

        closeBtn.Pressed += OnClosePressed;
        contentBox.ChildEnteredTree += OnParagraphAdded;
        contentBox.SortChildren += PlayPendingParagraph;
        hintLabel.Visible = false;
    }

    public override void _Process(double delta)
    {
        // 每帧把 hint 跟随到 ContentBox 最后一段的下方（只在 hint 可见时定位）
        if (!Visible) return;
        AdvancePen();
        if (!IsInstanceValid(hintLabel)) return;

        if (hintLabel.Visible)
        {
            // 找 ContentBox 最后一个子节点（段落 Label）
            Node lastPara = null;
            foreach (var child in contentBox.GetChildren())
            {
                lastPara = child;
            }
            if (lastPara is Label lastLabel)
            {
                // 都用 Control.Position / GlobalPosition（Control 继承 CanvasItem）
                float lastH = lastLabel.Size.Y;
                // lastLabel 在 contentBox 内的位置 + contentBox 在 panel 内的位置
                // 直接算出在 panel 本地的 Y
                float lastInPanelY = (lastLabel.GlobalPosition.Y - panel.GlobalPosition.Y) + lastH;
                hintLabel.Position = new Vector2(hintLabel.Position.X, lastInPanelY + 24);
            }
        }

        // 持续淡入淡出（只在 hint 可见时跑）
        if (hintLabel.Visible)
        {
            _hintTimer += (float)delta / 0.8f;
            float t = _hintTimer % 2f;
            float alpha = t < 1f ? 1f - t : t - 1f;
            hintLabel.Modulate = new Color(1, 1, 1, 0.2f + alpha * 0.8f);
        }
        else
        {
            _hintTimer = 0;
        }
    }

    /// <summary>
    /// 显示日记。date 为 1~22，正文按"点按续写"逐段显示：
    /// 第一段停顿后自动出，第二段起点屏幕出下一段，提示每帧跟随最后一段下方。
    /// </summary>
    public void Show(int date, string text)
    {
        Visible = true;
        StopPenAnimation();
        _hintTimer = 0;
        dateLabel.Text ="第" + date + "日";

        // 清掉上一轮残留的段落 Label（hintLabel 在 Panel 下，不是 ContentBox 子节点，不会被误删）
        foreach (var child in contentBox.GetChildren())
        {
            contentBox.RemoveChild(child);
            child.QueueFree();
        }

        if (hintLabel != null && IsInstanceValid(hintLabel))
        {
            hintLabel.Visible = false;
            hintLabel.Modulate = new Color(1, 1, 1, 1);
        }

        if (string.IsNullOrEmpty(text))
        {
            TextTyper.CancelClickTyping();
            return;
        }

        // 首段由 TextTyper 定时出现，笔在段落加入时启动。
        TextTyper.TypeParagraphsByClick(contentBox, text, hintLabel);
    }

    private void OnParagraphAdded(Node child)
    {
        if (child is not Label paragraph) return;

        StopPenAnimation();
        _pendingParagraph = paragraph;
        contentBox.QueueSort();
    }

    private void PlayPendingParagraph()
    {
        var paragraph = _pendingParagraph;
        _pendingParagraph = null;
        if (!IsInstanceValid(paragraph) || !paragraph.IsInsideTree()) return;

        // Count wrapped lines once the container has assigned the paragraph its width.
        _penParagraph = paragraph;
        _penPasses = paragraph.GetLineCount() <= 2 ? 1 : 2;
        // The sprite is authored at the reference page height, with its origin at the nib.
        _pen.Scale = Vector2.One * (panel.Size.Y / PenReferencePageHeight);
        UpdatePen(0.0f, 0);
        _pen.Show();
    }

    private void AdvancePen()
    {
        if (_penParagraph == null) return;
        // Begin at the first animation frame, after wrapping and positioning the text.
        _penStartedAt ??= Stopwatch.GetTimestamp();
        float elapsed = (float)Stopwatch.GetElapsedTime(_penStartedAt.Value).TotalSeconds;
        if (elapsed >= PenPassSeconds * _penPasses)
        {
            StopPenAnimation();
            return;
        }

        int section = (int)(elapsed / PenPassSeconds);
        UpdatePen(elapsed - section * PenPassSeconds, section);
    }

    private void UpdatePen(float elapsed, int section)
    {
        var paragraph = _penParagraph;
        float travel = elapsed / PenPassSeconds;
        float bob = Mathf.Sin(elapsed * Mathf.Tau * 3.0f);
        float sectionHeight = paragraph.Size.Y / _penPasses;
        float bobAmplitude = Mathf.Min(8.0f, sectionHeight / 12.0f);
        _pen.Position = contentBox.Position + paragraph.Position + new Vector2(
            paragraph.Size.X * Mathf.Lerp(0.27f, 0.92f, travel),
            sectionHeight * (section + PenLowestTipRatio) - bobAmplitude * (1.0f - bob));
        _pen.Rotation = 0.025f * bob;

        float fadeIn = Mathf.SmoothStep(0.0f, PenFadeInSeconds, elapsed);
        float fadeOut = 1.0f - Mathf.SmoothStep(PenFadeOutStart, PenPassSeconds, elapsed);
        _pen.Modulate = new Color(1.0f, 1.0f, 1.0f, fadeIn * fadeOut);
    }

    private void StopPenAnimation()
    {
        _pendingParagraph = null;
        _penParagraph = null;
        _penStartedAt = null;
        _pen.Hide();
    }

    private void OnClosePressed()
    {
        StopPenAnimation();
        TextTyper.CancelClickTyping();
        UIManager.Instance.DeleteUI(this);
    }
}
