using Godot;
using MyProject;
using System;

public partial class RoomCard : Control
{
    public const float DesignWidth = 326;
    private const float DesignHeight = 352;
    [Export] public Label nameLabel;
    [Export] public Label progressLabel;
    [Export] public HBoxContainer supplyRow;
    [Export] public Button clickBtn;
    [Export] public Control mask;

    // 与设计图一致：药品、食物、装备、材料；仍按各字段是否非零显示。
    private const string IconDir = "res://Assets/Images/UI/Explore/ExploreNew/";
    private static readonly string[] SupplyIcons = { "medicine.png", "food.png", "equipment.png", "tools.png" };

    // 当前卡片代表的房间ID
    public int RoomID;

    // 本房间是否已探索完（剩余次数0），RoomChooseUI 用它在点击时弹对应提示
    public bool IsFinished;

    // 点击后由 RoomChooseUI 接管（参数是房间ID）
    public Action<int> OnCardClicked;

    public override void _Ready()
    {
        clickBtn.Pressed += () => OnCardClicked?.Invoke(RoomID);
    }

    // 如有更多房间，整张卡片一起缩放，底边仍与路线箭头对齐。
    public void SetDisplayWidth(float width)
    {
        CustomMinimumSize = new Vector2(width, DesignHeight);
        var visual = GetNode<Control>("Visual");
        float scale = width / DesignWidth;
        visual.Scale = Vector2.One * scale;
        visual.Position = new Vector2(0, DesignHeight * (1 - scale));
    }

    // room = 房间配置，left = 该房间剩余可探索次数
    public void Setup(Room room, int left)
    {
        RoomID = room.ID;
        nameLabel.Text = room.Name;
        progressLabel.Text = $"{left}/{room.ExploreNum}";

        // 剩余次数为 0 时盖黑色半透明遮罩（遮罩 mouse_filter=Ignore，点击穿透到 ClickBtn，
        // 由 RoomChooseUI 在 EnterRoom 里判断 IsFinished 决定弹什么提示，不进入探索）
        IsFinished = left <= 0;
        mask.Visible = IsFinished;

        // 先清掉上一次生成的图标
        foreach (Node n in supplyRow.GetChildren())
        {
            supplyRow.RemoveChild(n);
            n.QueueFree();
        }

        // 四种物资，配置里数量不为 0 才显示图标
        int[] amounts = { room.Medic, room.Food, room.Equip, room.Material };
        var tileStyle = new StyleBoxFlat
        {
            BgColor = new Color("#092b40"),
            BorderColor = new Color("#629cbc"),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            AntiAliasing = false
        };
        for (int i = 0; i < amounts.Length; i++)
        {
            if (amounts[i] == 0) continue;

            var tile = new Panel
            {
                CustomMinimumSize = new Vector2(62, 62),
                MouseFilter = MouseFilterEnum.Ignore
            };
            tile.AddThemeStyleboxOverride("panel", tileStyle);
            var icon = new TextureRect
            {
                Texture = GD.Load<Texture2D>(IconDir + SupplyIcons[i]),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
                Position = new Vector2(7, 7),
                Size = new Vector2(48, 48)
            };
            supplyRow.AddChild(tile);
            tile.AddChild(icon);
        }
    }
}
