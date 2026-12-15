using System;
using Godot;

public partial class ExploreLayerDots : Control
{
    [Export] private Texture2D selected;
    [Export] private Texture2D normal;
    [Export] private Texture2D lockIcon;
    public event Action<int> LayerSelected;

    public void SetLayer(int total, int current, int unlocked)
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        float width = Mathf.Min(total > 4 ? 96 : 112, (Size.X + 16) / Mathf.Max(1, total) - 16);
        for (int i = 1; i <= total; i++)
        {
            int layer = i;
            bool active = layer == current;
            bool locked = layer > unlocked;
            var button = new Button
            {
                Name = $"Layer{layer}",
                Text = $"区域{layer}",
                Position = new Vector2(Size.X - width - (total - layer) * (width + 16), 0),
                MouseDefaultCursorShape = CursorShape.PointingHand,
                FocusMode = FocusModeEnum.None
            };
            var plate = new StyleBoxTexture { Texture = active ? selected : normal };
            plate.SetTextureMarginAll(16);
            plate.SetContentMarginAll(0);
            foreach (string state in new[] { "normal", "pressed", "hover", "hover_pressed" })
                button.AddThemeStyleboxOverride(state, plate);
            button.AddThemeFontSizeOverride("font_size", total > 4 ? 28 : 32);
            button.AddThemeColorOverride("font_color", new Color(active ? "#fcf7e6" : locked ? "#829eb0" : "#aecdde"));
            button.Size = new Vector2(width, Size.Y);
            button.Pressed += () => LayerSelected?.Invoke(layer);
            AddChild(button);
            if (locked)
                button.AddChild(new TextureRect
                {
                    Texture = lockIcon, MouseFilter = MouseFilterEnum.Ignore,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    Position = new Vector2(width - 26, -12), Size = new Vector2(35, 35)
                });
        }
    }
}
