using Godot;

internal static class ButtonPressScale
{
    /// <summary>给按钮添加以中心缩放的按压反馈。传入独立的 visual 可保持按钮的点击区域固定。</summary>
    internal static void Attach(BaseButton button, Control visual = null, float pressedScale = 0.92f,
        System.Func<bool> enabled = null)
    {
        visual ??= button;
        Vector2 restingScale = visual.Scale;
        Tween animation = null;
        bool held = false;
        bool shrinking = false;

        void Restore()
        {
            animation?.Kill();
            animation = visual.CreateTween();
            animation.TweenProperty(visual, "scale", restingScale, 0.14)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        }

        button.ButtonDown += () =>
        {
            if (enabled?.Invoke() == false) return;
            held = shrinking = true;
            animation?.Kill();
            visual.PivotOffset = visual.Size * 0.5f;
            animation = visual.CreateTween();
            animation.TweenProperty(visual, "scale", restingScale * pressedScale, 0.07)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
            animation.TweenCallback(Callable.From(() =>
            {
                shrinking = false;
                if (!held) Restore();
            }));
        };
        button.ButtonUp += () =>
        {
            if (!held) return;
            held = false;
            if (!shrinking) Restore();
        };
        button.VisibilityChanged += () =>
        {
            if (button.IsVisibleInTree()) return;
            held = shrinking = false;
            animation?.Kill();
            visual.Scale = restingScale;
        };
    }

    internal static void AttachWithClick(BaseButton button, Control visual = null, System.Func<bool> enabled = null)
    {
        if (button == null) return;
        Attach(button, visual, enabled: enabled);
        button.Pressed += () =>
        {
            if (enabled?.Invoke() != false) UIManager.Instance?.PlayButtonClickSound();
        };
    }

    internal static void AttachButtonsWithClick(params BaseButton[] buttons)
    {
        foreach (var button in buttons) AttachWithClick(button);
    }
}
