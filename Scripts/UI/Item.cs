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
            var item = ConfigManager.Instance.itemDic[ID];
            itemIcon.Texture = GetIcon(item);
            itemType.Texture = GetTypeIcon(item.Type) ?? itemType.Texture;
            
            //读取稀有度
            for (int i = 0; i < Rarity.Length; i++)
            {
                Rarity[i].Visible = false;
            }
            Rarity[item.Rarity - 1].Visible = true;
            numLabel.Text = num.ToString();
        }		       
    }
    internal static Texture2D GetIcon(MyProject.Item item) =>
        string.IsNullOrEmpty(item?.Icon) ? null
            : ResourceLoader.Load<Texture2D>($"res://Assets/Images/Items/{item.Icon}.png");

    internal static Texture2D GetTypeIcon(int type)
    {
        int icon = type switch
        {
            1 => 1,
            2 => 3,
            3 => 2,
            4 => 5,
            5 => 4,
            _ => 0,
        };
        return icon == 0 ? null : ResourceLoader.Load<Texture2D>($"res://Assets/Images/UI/New/itemType_{icon}_1.png");
    }

    private void OnItemClick()
    {
        if (ID != 0) OnClickOverride?.Invoke(this);
    }
}
