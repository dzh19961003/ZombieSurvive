using Godot;

/// <summary>弹窗效果。每个弹窗持有一份，在打开时对内容面板调用 Play，遮罩保持原尺寸。</summary>
internal sealed class PopupEffect
{
    private Tween animation;

    internal void Play(Control panel)
    {
        // 缓存弹窗或连续确认时，上一轮动画不能继续修改本轮缩放。
        animation?.Kill();
        animation = panel.CreateTween().SetIgnoreTimeScale(true);
        AppendScale(animation, panel);
    }

    internal static void AppendScale(Tween tween, Control panel)
    {
        panel.PivotOffset = panel.Size * 0.5f;
        panel.Scale = Vector2.One * 0.6f;
        tween.TweenProperty(panel, "scale", Vector2.One * 1.1f, 0.15)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(panel, "scale", Vector2.One, 0.10)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
    }
}
