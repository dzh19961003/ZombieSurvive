using Godot;

// 共用的房间 / 策略主按钮。已完成时仍可响应房间提示，不足时由调用方禁用输入。
public partial class ExploreActionButton : Button
{
    [Export] private Label caption;
    [Export] private TextureRect arrow;
    [Export] private TextureRect tick;

    public void SetState(string text, int size, bool finished, bool disabled)
    {
        Disabled = disabled;
        bool active = !finished && !disabled;
        caption.Text = finished ? "已搜完" : text;
        caption.AddThemeFontSizeOverride("font_size", finished ? 39 : size);
        caption.AddThemeColorOverride("font_color", new Color(finished ? "#abe0d8" : disabled ? "#a4bbc5" : "#fffaf0"));
        tick.Visible = finished;
        arrow.Visible = active;
        if (finished && !disabled)
        {
            var inactive = GetThemeStylebox("disabled");
            foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
                AddThemeStyleboxOverride(state, inactive);
        }
    }
}
