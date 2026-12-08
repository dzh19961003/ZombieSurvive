using Godot;
using MyProject;

public partial class DetailsTalent : Control
{
    [Export] public Panel[] Rarity;
    [Export] public Label nameLable;
    [Export] public Label descriptino;
    [Export] public Button BG;
    [Export] public Button closeBtn;

    public override void _Ready()
    {
        closeBtn.Pressed+= () =>
        {
            UIManager.Instance.HideUI("res://UI/DetailsTag/DetailsTalent.tscn");
        };
        BG.Pressed += () =>
        {
            UIManager.Instance.HideUI("res://UI/DetailsTag/DetailsTalent.tscn");            
        };
    }
    public void InitialTips(int ID)
    {
        var talent = ConfigManager.Instance.talentDic[ID];
        int rarityIndex = Mathf.Clamp(talent.Rarity, 1, Rarity.Length) - 1;
        for (int i = 0; i < Rarity.Length; i++)
        {
            Rarity[i].Visible = i == rarityIndex;
        }
        nameLable.Text = talent.Name;
        descriptino.Text = talent.Effect;
        var badgeLabel = Rarity[rarityIndex].GetNode<Label>("Label");
        nameLable.AddThemeColorOverride("font_color", badgeLabel.GetThemeColor("font_color"));
    }
}
