using Godot;
using MyProject;

public partial class DetailsState : Control
{
    [Export] public Label nameLabel;
    [Export] public Label desLabel;
    [Export] public Label timeLabel;
    [Export] public Button BG;
    [Export] public Button closeBtn;
    [Export] public Panel timeBG;
    public override void _Ready()
    {
        ButtonPressScale.AttachWithClick(closeBtn);
        BG.Pressed += () =>
        {
            UIManager.Instance.HideUI("res://UI/DetailsTag/DetailsState.tscn");            
        };
        closeBtn.Pressed += () =>
        {
            UIManager.Instance.HideUI("res://UI/DetailsTag/DetailsState.tscn");
        };
    }
    public void Initail(int ID)
    {
        var state = ConfigManager.Instance.stateDic[ID];
        bool positive = state.Positive != 0;
        var accent = Color.FromHtml(positive ? "#b1e4b7" : "#ffc3c0");
        timeBG.ThemeTypeVariation = positive ? "PropertyPositive" : "PropertyNegative";
        nameLabel.AddThemeColorOverride("font_color", accent);
        timeLabel.AddThemeColorOverride("font_color", accent);
        nameLabel.Text = state.Name;
        desLabel.Text = state.Effect;
        timeLabel.Text = state.Time.ToString() + "天";
    }
}
