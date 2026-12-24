using System;
using Godot;

public partial class ExploreLayerDots : Control
{
    [Export] private Texture2D lockIcon;
    public event Action<int> LayerSelected;

    public void SetLayer(int total, int current, int unlocked)
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        const float gap = 10f;
        float maxWidth = total > 4 ? 102f : 112f;
        float width = Mathf.Min(maxWidth, (Size.X + gap) / Mathf.Max(1, total) - gap);
        float height = Size.Y;

        for (int i = 1; i <= total; i++)
        {
            int layer = i;
            bool active = layer == current;
            bool locked = layer > unlocked;
            var button = new Button
            {
                Name = $"Layer{layer}",
                Position = new Vector2(Size.X - width - (total - layer) * (width + gap), 0),
                Size = new Vector2(width, height),
                MouseDefaultCursorShape = CursorShape.PointingHand,
                FocusMode = FocusModeEnum.None,
                ClipText = true
            };

            StyleBoxFlat normalStyle = active
                ? MakeStyle(new Color(0.055f, 0.245f, 0.375f, 0.96f), new Color(0.365f, 0.780f, 0.935f, 1f), 2, true)
                : locked
                    ? MakeStyle(new Color(0.012f, 0.055f, 0.095f, 0.84f), new Color(0.14f, 0.30f, 0.41f, 0.78f), 1, false)
                    : MakeStyle(new Color(0.018f, 0.094f, 0.149f, 0.88f), new Color(0.24f, 0.51f, 0.67f, 0.90f), 1, false);

            StyleBoxFlat hoverStyle = active
                ? normalStyle
                : locked
                    ? MakeStyle(new Color(0.018f, 0.075f, 0.125f, 0.88f), new Color(0.20f, 0.39f, 0.52f, 0.85f), 1, false)
                    : MakeStyle(new Color(0.040f, 0.165f, 0.255f, 0.94f), new Color(0.38f, 0.72f, 0.88f, 0.98f), 1, false);

            button.AddThemeStyleboxOverride("normal", normalStyle);
            button.AddThemeStyleboxOverride("hover", hoverStyle);
            button.AddThemeStyleboxOverride("pressed", hoverStyle);
            button.AddThemeStyleboxOverride("hover_pressed", hoverStyle);
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

            if (locked)
            {
                var label = new Label
                {
                    Text = $"区域{layer}",
                    Position = new Vector2(10, 0),
                    Size = new Vector2(width - 36, height),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                label.AddThemeFontSizeOverride("font_size", total > 4 ? 22 : 24);
                label.AddThemeColorOverride("font_color", new Color("#6e8fa3"));
                button.AddChild(label);

                if (lockIcon != null)
                {
                    button.AddChild(new TextureRect
                    {
                        Texture = lockIcon,
                        TextureFilter = TextureFilterEnum.Linear,
                        MouseFilter = MouseFilterEnum.Ignore,
                        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                        Modulate = new Color(0.68f, 0.82f, 0.92f, 0.84f),
                        Position = new Vector2(width - 28, (height - 19f) * 0.5f),
                        Size = new Vector2(19, 19)
                    });
                }
            }
            else
            {
                button.Text = $"区域{layer}";
                button.AddThemeFontSizeOverride("font_size", total > 4 ? 24 : 27);
                var textColor = new Color(active ? "#fcf7e6" : "#a8d0e4");
                foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color" })
                    button.AddThemeColorOverride(state, textColor);

                if (active)
                {
                    var accent = new Panel
                    {
                        Position = new Vector2(14, height - 6),
                        Size = new Vector2(width - 28, 4),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    var accentStyle = new StyleBoxFlat { BgColor = new Color("#ffb057") };
                    accentStyle.SetCornerRadiusAll(2);
                    accent.AddThemeStyleboxOverride("panel", accentStyle);
                    button.AddChild(accent);
                }
            }

            button.Pressed += () => LayerSelected?.Invoke(layer);
            AddChild(button);
        }
    }

    private static StyleBoxFlat MakeStyle(Color bg, Color border, int borderWidth, bool shadow)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            AntiAliasing = true
        };
        style.SetBorderWidthAll(borderWidth);
        style.SetCornerRadiusAll(12);
        style.SetContentMarginAll(0);
        if (shadow)
        {
            style.ShadowColor = new Color(0, 0.04f, 0.08f, 0.55f);
            style.ShadowSize = 8;
            style.ShadowOffset = new Vector2(0, 3);
        }
        return style;
    }
}
