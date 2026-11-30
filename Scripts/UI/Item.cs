using Godot;
using MyProject;
using System;

public partial class Item : Control
{
	public int ID;
    public int num;

    // 由所在列表处理点击，例如查看详情或转移物品。
    public Action<Item> OnClickOverride;

	[Export] public TextureRect[] Rarity;
	[Export] public TextureButton BG;
    [Export] public TextureRect itemIcon;
    [Export] public Label numLabel;
    [Export] public TextureRect edge;
    [Export] public TextureRect itemType;
    public override void _Ready()
	{
		BG.Pressed += OnItemClick;
        InitialItem();
    }

	public virtual void InitialItem()
	{       
        if (ID == 0)
		{          
            itemIcon.Visible = false;
            itemType.Hide();
            for (int i = 0; i < Rarity.Length; i++)
            {
                Rarity[i].Visible = false;
            }
            numLabel.Text = "";
        }
		else
		{
            itemType.Visible = true;
            itemIcon.Visible = true;
            //读取物品图标
            itemIcon.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/Items/" + ConfigManager.Instance.itemDic[ID].Icon + ".png");
            switch (ConfigManager.Instance.itemDic[ID].Type)
            {
                case 1:
                    itemType.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/New/itemType_1_1.png");
                    break;
                case 2:
                    itemType.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/New/itemType_3_1.png");
                    break;
                case 3:
                    itemType.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/New/itemType_2_1.png");
                    break;
                case 4:
                    itemType.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/New/itemType_5_1.png");
                    break;
                case 5:
                    itemType.Texture = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/New/itemType_4_1.png");
                    break;
                default:
                    break;
            }
            
            //读取稀有度
            for (int i = 0; i < Rarity.Length; i++)
            {
                Rarity[i].Visible = false;
            }
            Rarity[ConfigManager.Instance.itemDic[ID].Rarity - 1].Visible = true;
            numLabel.Text = num.ToString();
        }		       
    }
    private void OnItemClick()
    {
        if (ID != 0) OnClickOverride?.Invoke(this);
    }
}
