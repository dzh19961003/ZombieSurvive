using Godot;
using MyProject;
using System;

public partial class DetailsMaterial : Control
{
    [Export] public TextureRect[] Rarity;
    [Export] public Label nameLable;
    [Export] public Button BG;
    [Export] public TextureRect typeIcon;
    [Export] public TextureRect itemIcon;
    public override void _Ready() => BG.Pressed += Hide;
    public void InitialTips(int ID)
    {
        itemIcon.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/Items/" + ConfigManager.Instance.itemDic[ID].Icon + ".png");
        for (int i = 0; i < Rarity.Length; i++)
        {
            Rarity[i].Visible = false;
        }
        Rarity[ConfigManager.Instance.itemDic[ID].Rarity - 1].Visible = true;
        nameLable.Text = ConfigManager.Instance.itemDic[ID].Name;
        typeIcon.Texture =UIManager.Instance.SetItemRarityType(ID);
        bool questItem = ConfigManager.Instance.itemDic[ID].Type == 5;
        GetNode<Label>("Name3").Text = questItem ? "任务道具详情" : "材料详情";
        GetNode<Label>("Name2").Text = questItem ? "任务道具" : "材料";
        GetNode<Label>("DescriptionTitle").Text = questItem ? "道具用途" : "材料用途";
        GetNode<Label>("noState").Text = questItem ? "用于探索任务" : "用于工作台制作物品或升级家具";
    }
}
