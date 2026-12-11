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
    [Export] private Texture2D face;
    [Export] private Texture2D categoryIcons;
    [Export] private Texture2D supplyIcons;
    [Export] private TextureRect categoryIcon;
    [Export] private ColorRect rarityRail;
    [Export] private ColorRect rarityUnderline;

    private const int CategorySize = 48;
    private const int SupplySize = 54;
    private static readonly Color CommonAccent = new("#83c3ca");
    private static readonly Color RareAccent = new("#b49bc8");
    private static readonly Color HighRarityAccent = new("#d3a977");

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
        var rarityAccent = highest switch { >= 5 => HighRarityAccent, >= 4 => RareAccent, _ => CommonAccent };
        rarityRail.Color = rarityAccent;
        rarityUnderline.Color = rarityAccent;
        SetCategory(room.ID);
        const int nameSize = 38;
        var font = nameLabel.GetThemeFont("font");
        float textWidth = font.GetStringSize(nameLabel.Text, fontSize: nameSize).X;
        nameLabel.AddThemeFontSizeOverride("font_size",
            textWidth > nameLabel.Size.X ? Math.Max(25, (int)(nameSize * nameLabel.Size.X / textWidth)) : nameSize);
        clickBtn.QueueRedraw();
        for (int i = 0; i < amounts.Length; i++)
        {
            if (amounts[i] == 0) continue;

            supplyRow.AddChild(new TextureRect
            {
                Texture = GetTile(supplyIcons, i, SupplySize),
                TextureFilter = TextureFilterEnum.Linear,
                CustomMinimumSize = new Vector2(SupplySize, SupplySize),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            });
        }
    }

    private void SetCategory(int roomId)
    {
        // 只复用八个区域图标。新房间默认用通用图标，分档独立由物资配置决定。
        int tile = roomId switch
        {
            1 or 9 or 14 or 19 or 26 or 33 or 34 or 43 or 44 or 53 or 59 or 60 or 65 => 0, // 大堂、前台
            10 or 12 or 25 or 52 => 1, // 电脑、设备室
            11 or 13 or 18 or 20 or 21 or 24 or 30 or 35 or 36 or 51 or 74 or 76 => 2, // 包间、办公或休息
            3 or 4 or 8 or 17 or 27 or 31 or 32 or 42 or 45 or 47 or 48 or 49 or 50 or 63 or 64 or 66 or 70 or 71 => 3, // 仓储
            28 or 29 or 67 or 68 or 75 => 4, // 工具、车间
            15 or 16 or 37 or 54 or 55 or 56 or 57 or 58 or 61 or 62 => 5, // 医疗
            2 or 5 or 6 or 7 or 22 or 23 or 39 or 46 or 73 => 6, // 餐饮
            _ => 7
        };
        categoryIcon.Texture = GetTile(categoryIcons, tile, CategorySize);
    }

    private static AtlasTexture GetTile(Texture2D atlas, int tile, int size) => new()
    {
        Atlas = atlas,
        Region = new Rect2(tile * size, 0, size, size),
        FilterClip = true
    };

    private void DrawFace()
    {
        bool active = !clickBtn.Disabled && !mask.Visible;
        var mode = clickBtn.GetDrawMode();
        bool hovered = active && mode == BaseButton.DrawMode.Hover;
        bool pressed = active && (mode == BaseButton.DrawMode.Pressed || mode == BaseButton.DrawMode.HoverPressed);
        float brightness = hovered ? 1.10f : pressed ? 0.89f : 1.0f;
        clickBtn.DrawTexture(face, new Vector2(-1, pressed ? 1 : -1), new Color(brightness, brightness, brightness));
    }
}
