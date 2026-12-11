using Godot;
using System;

// 探索详情界面里的一条选项
public partial class EventOptionBar : Control
{
    [Export] public TextureRect bg;
    [Export] public Label textLabel;
    [Export] public TextureRect needIcon;
    [Export] public Label needNum;
    [Export] public TextureRect exitIcon;
    [Export] public Button button;
    [Export] private Texture2D availablePlate;
    [Export] private Texture2D disabledPlate;
    [Export] private Texture2D leavePlate;

    private static readonly Color AvailableText = new("#f1e8d3");
    private static readonly Color DisabledText = new("#91a4ad");
    private static readonly Color LeaveText = new("#e9d9bd");
    private static readonly Color MetRequirement = new("#a8cfab");
    private static readonly Color UnmetRequirement = new("#c08f92");

    private Action onChosen;

    public override void _Ready()
    {
        button.Pressed += () => { if (!button.Disabled) onChosen?.Invoke(); };
    }

    // demandTex = 需求图标（null 表示这个选项没有需求）
    // showExit  = nextEvent 是 9998/9999 时，右侧改显示橙色退出门
    public void Setup(string text, bool enough, bool showExit, Texture2D demandTex, int num, Action onClick)
    {
        textLabel.Text = text;
        onChosen = onClick;

        bg.Texture = enough ? (showExit ? leavePlate : availablePlate) : disabledPlate;
        textLabel.AddThemeColorOverride("font_color", enough ? (showExit ? LeaveText : AvailableText) : DisabledText);

        needIcon.Texture = demandTex;
        needIcon.Visible = needIcon.Texture != null && !showExit;
        needIcon.Modulate = enough ? Colors.White : new Color(0.8f, 0.8f, 0.8f);
        needNum.Visible = needIcon.Visible;
        needNum.Text = num.ToString();
        needNum.AddThemeColorOverride("font_color", enough ? MetRequirement : UnmetRequirement);

        exitIcon.Visible = showExit;
        button.Disabled = !enough;
    }
}
