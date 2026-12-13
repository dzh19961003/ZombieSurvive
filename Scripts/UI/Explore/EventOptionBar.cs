using Godot;
using System;

public partial class EventOptionBar : Control
{
    [Export] private Label textLabel;
    [Export] private Control requirement;
    [Export] private TextureRect needIcon;
    [Export] private Label needNum;
    [Export] private TextureRect arrow;
    [Export] private Button button;

    public void Setup(string text, bool enough, Texture2D demandTex, int num, Action onClick)
    {
        bool hasDemand = demandTex != null || num > 0;
        textLabel.Size = new Vector2(hasDemand ? 752 : 840, 124);
        textLabel.Text = text;
        textLabel.AddThemeColorOverride("font_color", new Color(enough ? "#fcf7e6" : "#91a8b6"));
        requirement.Visible = hasDemand;
        arrow.Visible = !hasDemand;
        needIcon.Texture = demandTex;
        needIcon.Modulate = enough ? Colors.White : new Color(0.8f, 0.8f, 0.8f);
        needNum.Text = num.ToString();
        needNum.AddThemeColorOverride("font_color", new Color(enough ? "#83e5c6" : "#ff8986"));
        button.Disabled = !enough;
        button.Pressed += () => { if (!button.Disabled) onClick(); };
    }
}
