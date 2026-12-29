using Godot;

internal static class TransitionCaption
{
    internal enum Icon { Day, Departure, Building, Room }

    private const int IconSize = 160;
    private const double FrameSeconds = 0.36;
    private const string IconAtlasPath = "res://Assets/Images/UI/Common/transition-icons.png";

    internal static Control Add(Control parent, string text, Icon icon, bool visible = true)
    {
        var center = new CenterContainer
        {
            Name = "TransitionCaption",
            Visible = visible,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        parent.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var stack = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        stack.AddThemeConstantOverride("separation", 28);
        center.AddChild(stack);

        var atlas = GD.Load<Texture2D>(IconAtlasPath);
        AtlasTexture Frame(int column) => new()
        {
            Atlas = atlas,
            Region = new Rect2(column * IconSize, (int)icon * IconSize, IconSize, IconSize),
            FilterClip = true
        };

        var first = Frame(0);
        var second = Frame(1);
        var picture = new TextureRect
        {
            Texture = first,
            CustomMinimumSize = new Vector2(IconSize, IconSize),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        stack.AddChild(picture);

        var label = new Label
        {
            Text = text,
            CustomMinimumSize = new Vector2(0, 80),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        label.AddThemeFontSizeOverride("font_size", 64);
        label.AddThemeColorOverride("font_color", new Color("f2e6bf"));
        stack.AddChild(label);

        Tween animation = null;
        void UpdateAnimation()
        {
            animation?.Kill();
            picture.Texture = first;
            if (!center.IsVisibleInTree())
                return;

            animation = center.CreateTween().SetIgnoreTimeScale(true)
                .SetPauseMode(Tween.TweenPauseMode.Process).SetLoops();
            animation.TweenInterval(FrameSeconds);
            animation.TweenCallback(Callable.From(() => picture.Texture = second));
            animation.TweenInterval(FrameSeconds);
            animation.TweenCallback(Callable.From(() => picture.Texture = first));
        }

        center.VisibilityChanged += UpdateAnimation;
        UpdateAnimation();
        return center;
    }
}
