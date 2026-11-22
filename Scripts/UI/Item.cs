using Godot;
using MyProject;
using System;

public partial class Item : Control
{
	public int ID;
    public int num;

    // 外部可以覆盖点击行为（出门装物品界面用它把"打开详情"改成"装进背包"）
    public Action<Item> OnClickOverride;

	[Export] public TextureRect[] Rarity;
	[Export] public TextureButton BG;
    [Export] public TextureRect itemIcon;
    [Export] public Label numLabel;
    [Export] public TextureRect edge;
    [Export] public TextureRect numBg;
    [Export] public TextureRect itemType;
    public override void _Ready()
	{
		BG.Pressed += OnItemClick;
        InitialItem();
    }

	public void InitialItem() 
	{       
        if (ID == 0)
		{          
            itemIcon.Visible = false;
            for (int i = 0; i < Rarity.Length; i++)
            {
                Rarity[i].Visible = false;
            }
            numLabel.Text = "";
        }
		else
		{
            numBg.Visible = true;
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
        if (ID==0)
        {
            return;
        }
        // 有覆盖回调时只执行回调，不打开物品详情面板
        if (OnClickOverride != null)
        {
            OnClickOverride(this);
            return;
        }
        int type = ConfigManager.Instance.itemDic[ID].Type;
        if (type == 3)
        {
            UIManager.Instance.ShowEquipmentDetails(ID, this, false);
            return;
        }

        edge.Visible = true;
        UIManager.Instance.item = this;
        switch (type)
        {
            case 1:
                DetailsFood foodTips = (DetailsFood)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsFood.tscn");
                foodTips.InitialTips(ID);
                UIManager.Instance.SetSpwanPosition(this,foodTips);
                break;
            case 2:
                DetailsFood medicTips = (DetailsFood)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsMedic.tscn");
                medicTips.InitialTips(ID);
                SetSpwanPosition(medicTips);
                break;
            case 4:
                DetailsMaterial materialTips = (DetailsMaterial)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsMaterial.tscn");
                materialTips.InitialTips(ID);
                SetSpwanPosition(materialTips);
                break;
            default:
                break;
        }
    }

    //设置标签位置的方法
    private void SetSpwanPosition(Control control) 
    {

        Vector2 itemGlobalPos = this.GlobalPosition;    
        
        float itemRight = itemGlobalPos.X + Size.X;  
        float itemTop = itemGlobalPos.Y; 


        Vector2 controlSize = control.Size;
        if (controlSize == Vector2.Zero) 
        { 
            controlSize = new Vector2(400, 500);
        }
            

        float controlX, controlY;

        // 屏幕宽度
        float screenWidth = GetViewport().GetVisibleRect().Size.X;

        // 右侧放得下
        if (itemRight + controlSize.X <= screenWidth)
        {
            controlX = itemRight;
        }
        //放不下
        else
        {
            controlX = itemGlobalPos.X - controlSize.X;
        }

        // 竖直方向：
        controlY = itemTop;
        if (controlY < 0)
        { 
            controlY = 0;
        } 
        if (controlY + controlSize.Y > GetViewport().GetVisibleRect().Size.Y)
        { 
            controlY = GetViewport().GetVisibleRect().Size.Y - controlSize.Y;
        }

        // 4) 赋值
        control.Position = new Vector2(controlX, controlY);
    }
}
