using Godot;
using MyProject;

public partial class StateTips : Control
{
	[Export] public Label nameLabel;
    [Export] public Label desLabel;
    [Export] public Label timeLabel;
    public override void _Ready()
	{

	}
	public void Initail(int ID) 
	{
		nameLabel.Text = ConfigManager.Instance.stateDic[ID].Name;
        if (ConfigManager.Instance.stateDic[ID].Positive == 0)
        {
            nameLabel.AddThemeColorOverride("font_color", Color.FromHtml("#ee634e"));
        }
        else
        {
            nameLabel.AddThemeColorOverride("font_color", Color.FromHtml("#9fce94"));
        }
        
        desLabel.Text = ConfigManager.Instance.stateDic[ID].Effect;
        int days = ConfigManager.Instance.stateDic[ID].Time;
        timeLabel.Text = days > 0 ? $"{days}天" : "-";
    }


}
