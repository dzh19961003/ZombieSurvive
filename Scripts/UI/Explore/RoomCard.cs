using Godot;
using MyProject;
using System;

public partial class RoomCard : Control
{
    public const float DesignWidth = 326;
    private const float DesignHeight = 440;
    [Export] public Label nameLabel;
    [Export] public Label progressLabel;
    [Export] public HBoxContainer supplyRow;
    [Export] public Button clickBtn;
    [Export] public Control mask;
    [Export] private Texture2D categoryIcons;
    [Export] private TextureRect categoryIcon;
    [Export] private ColorRect rarityUnderline;

    // 与设计图一致：药品、食物、装备、材料；仍按各字段是否非零显示。
    private const string IconDir = "res://Assets/Images/UI/Explore/ExploreNew/";
    private static readonly string[] SupplyIcons = { "medicine.png", "food.png", "equipment.png", "tools.png" };
    private static readonly Color Background = new("#0b2b42");
    private static readonly Color CommonAccent = new("#77cbdc");
    private static readonly Color RareAccent = new("#c09ada");
    private static readonly Color HighRarityAccent = new("#ffa840");
    private static readonly Color Cream = new("#f4e7cd");
    private Color rarityAccent = CommonAccent;
    private Color categoryAccent = new("#e8ab3d");

    // 当前卡片代表的房间ID
    public int RoomID;

    // 本房间是否已探索完（剩余次数0），RoomChooseUI 用它在点击时弹对应提示
    public bool IsFinished;

    // 点击后由 RoomChooseUI 接管（参数是房间ID）
    public Action<int> OnCardClicked;

    public override void _Ready()
    {
        clickBtn.Draw += DrawFace;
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
        int highest = Math.Max(Math.Max(room.Food, room.Medic), Math.Max(room.Equip, room.Material));
        rarityAccent = highest switch { >= 5 => HighRarityAccent, >= 4 => RareAccent, _ => CommonAccent };
        rarityUnderline.Color = rarityAccent;
        SetCategory(room.ID);
        const int nameSize = 38;
        var font = nameLabel.GetThemeFont("font");
        float textWidth = font.GetStringSize(nameLabel.Text, fontSize: nameSize).X;
        nameLabel.AddThemeFontSizeOverride("font_size",
            textWidth > nameLabel.Size.X ? Math.Max(25, (int)(nameSize * nameLabel.Size.X / textWidth)) : nameSize);
        clickBtn.QueueRedraw();
        var tileStyle = new StyleBoxFlat
        {
            BgColor = Background.Darkened(0.13f),
            BorderColor = new Color("#a6becb"),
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
                CustomMinimumSize = new Vector2(55, 55),
                MouseFilter = MouseFilterEnum.Ignore
            };
            tile.AddThemeStyleboxOverride("panel", tileStyle);
            var icon = new TextureRect
            {
                Texture = GD.Load<Texture2D>(IconDir + SupplyIcons[i]),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore,
                Position = new Vector2(5, 5),
                Size = new Vector2(45, 45)
            };
            supplyRow.AddChild(tile);
            tile.AddChild(icon);
        }
    }

    private void SetCategory(int roomId)
    {
        // 只复用八个区域图标。新房间默认用通用图标，分档独立由物资配置决定。
        var (tile, accent) = roomId switch
        {
            1 or 9 or 14 or 19 or 26 or 33 or 34 or 43 or 44 or 53 or 59 or 60 or 65 => (0, "#e8ab3d"), // 大堂、前台
            10 or 12 or 25 or 52 => (1, "#77cbdc"), // 电脑、设备室
            11 or 13 or 18 or 20 or 21 or 24 or 30 or 35 or 36 or 51 or 74 or 76 => (2, "#c09ada"), // 包间、办公或休息
            3 or 4 or 8 or 17 or 27 or 31 or 32 or 42 or 45 or 47 or 48 or 49 or 50 or 63 or 64 or 66 or 70 or 71 => (3, "#dbb47a"), // 仓储
            28 or 29 or 67 or 68 or 75 => (4, "#8bacbe"), // 工具、车间
            15 or 16 or 37 or 54 or 55 or 56 or 57 or 58 or 61 or 62 => (5, "#85c4ab"), // 医疗
            2 or 5 or 6 or 7 or 22 or 23 or 39 or 46 or 73 => (6, "#e7b773"), // 餐饮
            _ => (7, "#8cbed9")
        };
        categoryAccent = new Color(accent);
        categoryIcon.SelfModulate = categoryAccent.Darkened(0.72f);
        categoryIcon.Texture = new AtlasTexture
        {
            Atlas = categoryIcons,
            Region = new Rect2(tile * 16, 0, 16, 16),
            FilterClip = true
        };
    }

    private void DrawFace()
    {
        bool active = !clickBtn.Disabled && !mask.Visible;
        var mode = clickBtn.GetDrawMode();
        bool hovered = active && mode == BaseButton.DrawMode.Hover;
        bool pressed = active && (mode == BaseButton.DrawMode.Pressed || mode == BaseButton.DrawMode.HoverPressed);
        float down = pressed ? 2f : 0f;
        var highlight = new Color(hovered ? "#d4f4ff" : "#a3d7f3");
        var face = hovered ? Background.Lightened(0.10f) : Background;
        if (pressed)
            face = Background.Darkened(0.12f);

        DrawChamfer(new Rect2(4, 9, 322, 431), 23, new Color("#03141f"));
        DrawChamfer(new Rect2(0, down, 322, 430), 24, new Color("#3a6888"));
        DrawChamfer(new Rect2(2, 2 + down, 318, 424), 22, highlight);
        DrawChamfer(new Rect2(6, 6 + down, 310, 416), 20, new Color("#224b68"));
        DrawChamfer(new Rect2(8, 8 + down, 306, 412), 18, highlight.Darkened(0.16f));
        DrawChamfer(new Rect2(10, 10 + down, 302, 408), 17, face);
        clickBtn.DrawLine(new Vector2(25, 3 + down), new Vector2(295, 3 + down), new Color("#e4f8ff"), 2);

        clickBtn.DrawColoredPolygon(new Vector2[]
        {
            new(27, 11 + down), new(43, 11 + down), new(43, 32 + down), new(30, 45 + down),
            new(30, 417 + down), new(27, 417 + down), new(11, 402 + down), new(11, 27 + down)
        }, rarityAccent);
        DrawChamfer(new Rect2(38, 45 + down, 75, 77), 8, Cream.Lerp(categoryAccent, 0.18f));
    }

    private void DrawChamfer(Rect2 rect, float corner, Color color)
    {
        float x = rect.Position.X;
        float y = rect.Position.Y;
        float r = rect.End.X;
        float b = rect.End.Y;
        clickBtn.DrawColoredPolygon(new Vector2[]
        {
            new(x + corner, y), new(r - corner, y), new(r, y + corner), new(r, b - corner),
            new(r - corner, b), new(x + corner, b), new(x, b - corner), new(x, y + corner)
        }, color);
    }
}
