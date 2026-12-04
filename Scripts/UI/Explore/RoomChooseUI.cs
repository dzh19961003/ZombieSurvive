using Godot;
using MyProject;

public partial class RoomChooseUI : Control
{
    [Export] public Label hpLabel;
    [Export] public Label armorLabel;
    [Export] public Label staminaLabel;
    [Export] public Label bagLabel;
    [Export] private Button bagButton;
    [Export] private PackedScene bagScene;
    [Export] public Label titleLabel;
    [Export] private Label layerFinishedLabel;
    [Export] public Label desLabel;
    [Export] public RoomChooseRoute route;
    [Export] public ExploreLayerDots layerDots;
    [Export] public Label layerCounter;
    [Export] public HBoxContainer roomRow;
    [Export] public Button leaveBtn;
    [Export] public TextureRect bgImage;

    [Export] public bool previewAllFinished;
    [Export] public bool previewLastLayer;
    [Export(PropertyHint.Range, "1,3")] public int previewRoomCount = 3;
    [Export(PropertyHint.Range, "1,4")] public int previewLayer = 1;

    private const string CardPath = "res://UI/Explore/roomCard.tscn";
    private const string RoomFinishedTip = "这里已经没有什么好探索的了。";
    private const string LockedLayerTip = "你还没有到达过这里。";
    private static readonly Color NormalColor = new("#f4e7cd");
    private static readonly Color WarnColor = new(1f, 0.35f, 0.3f);

    private bool desTyped;
    private bool lastLayerCleared;
    private int highestUnlockedLayer;
    private Texture2D fallbackBackground;
    private GameManager game;

    public override void _Ready()
    {
        leaveBtn.Pressed += OnLeaveClicked;
        layerDots.LayerSelected += OnLayerSelected;
        fallbackBackground = bgImage.Texture;

        game = GameManager.Instance;
        bagButton.Disabled = true;
        if (game == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            ShowPreview();
            return;
        }
        bagButton.Disabled = UIManager.Instance == null;
        bagButton.Pressed += OpenBag;
        game.BagItemsChanged += RefreshBagUsage;
        RefreshAll();
    }

    public override void _ExitTree()
    {
        if (game != null)
            game.BagItemsChanged -= RefreshBagUsage;
    }

    private void OpenBag() => BagUI.OpenFor(this, bagScene, RefreshNumbers);

    public void RefreshAll()
    {
        RefreshNumbers();
        var gm = GameManager.Instance;
        Building building = ConfigManager.Instance.buildingDic[gm.currentBuildingID];
        titleLabel.Text = building.Name;
        RefreshFloor(building);
        ShowBuildingBg(building);

        if (!desTyped)
        {
            TextTyper.TypeText(desLabel, building.EnterDes);
            desTyped = true;
        }
    }

    private void RefreshFloor(Building building)
    {
        var gm = GameManager.Instance;
        int unlocked = gm.GetHighestUnlockedLayer(building);
        gm.exploreLayer = Mathf.Clamp(gm.exploreLayer, 1, Mathf.Max(1, unlocked));
        ShowLayer(building.LayerNum, gm.exploreLayer, unlocked);
        SpawnRooms(building, gm.exploreLayer);
        SetNavigationState(gm.IsExploreLayerFinished(building, gm.exploreLayer), gm.exploreLayer == building.LayerNum);
    }

    private void SetNavigationState(bool layerFinished, bool isLastLayer)
    {
        layerFinishedLabel.Visible = layerFinished;
        route.SetArrowsVisible(!layerFinished);
        lastLayerCleared = layerFinished && isLastLayer;
    }

    private void ShowBuildingBg(Building building)
    {
        string path = $"res://Assets/Images/BuildingBg/{building.Image}.png";
        bgImage.Texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) ?? fallbackBackground : fallbackBackground;
    }

    public void RefreshNumbers()
    {
        var pm = PlayerManager.Instance;
        hpLabel.Text = pm.Hp.ToString();
        armorLabel.Text = pm.Armor.ToString();
        staminaLabel.Text = pm.ExploreStamina.ToString();
        RefreshBagUsage();
    }

    private void RefreshBagUsage()
    {
        int kinds = game.BagItemDic.Count;
        int cap = PlayerManager.Instance.BagNum;
        bagLabel.Text = $"{kinds}/{cap}";
        bagLabel.AddThemeColorOverride("font_color", kinds > cap ? WarnColor : NormalColor);
    }

    private void ShowLayer(int total, int current, int unlocked)
    {
        int active = total > 0 ? Mathf.Clamp(current, 1, total) : 0;
        highestUnlockedLayer = unlocked;
        layerDots.SetLayer(total, active, unlocked);
        layerCounter.Text = total > 0 ? $"{active}/{total}" : "";
    }

    private void SpawnRooms(Building building, int layer)
    {
        ClearRoomCards();
        var cardScene = GD.Load<PackedScene>(CardPath);
        foreach (int id in building.RoomID)
        {
            if (ConfigManager.Instance.roomDic.TryGetValue(id, out Room room) && room.RoomLayer == layer)
                AddRoomCard(cardScene, room, GameManager.Instance.GetRoomExploreNum(id, room.ExploreNum));
        }
        LayoutRoomCards();
    }

    private void AddRoomCard(PackedScene cardScene, Room room, int remaining)
    {
        var card = cardScene.Instantiate<RoomCard>();
        roomRow.AddChild(card);
        card.Setup(room, remaining);
        card.OnCardClicked = EnterRoom;
    }

    // 一到三张卡片用同一尺寸，路线和卡片行共用间距。
    public void LayoutRoomCards()
    {
        int count = roomRow.GetChildCount();
        const int gap = 24;
        const float rowWidth = 1032;
        float cardWidth = count > 0 ? Mathf.Min(RoomCard.DesignWidth, (rowWidth + gap) / count - gap) : 0;
        foreach (Node node in roomRow.GetChildren())
            if (node is RoomCard card)
                card.SetDisplayWidth(cardWidth);

        roomRow.AddThemeConstantOverride("separation", gap);
        route.SetRooms(count, cardWidth, gap);
    }

    private void ClearRoomCards()
    {
        foreach (Node child in roomRow.GetChildren())
        {
            roomRow.RemoveChild(child);
            child.QueueFree();
        }
    }

    private void EnterRoom(int roomID)
    {
        var gm = GameManager.Instance;
        if (gm == null)
            return;

        foreach (Node node in roomRow.GetChildren())
        {
            if (node is RoomCard card && card.RoomID == roomID && card.IsFinished)
            {
                UIManager.Instance?.ShowCommonTips2(RoomFinishedTip);
                return;
            }
        }

        gm.roomID = roomID;
        gm.exploreState = 1;
        UIManager.Instance.CreateUI("res://UI/Explore/ExploreStrategyUI.tscn");
        UIManager.Instance.DeleteUI(this);
    }

    private void OnLayerSelected(int layer)
    {
        if (layer > highestUnlockedLayer)
        {
            UIManager.Instance?.ShowCommonTips2(LockedLayerTip, allowClickThrough: true);
            return;
        }

        var gm = GameManager.Instance;
        if (gm == null || gm.exploreLayer == layer) return;
        gm.exploreLayer = layer;
        RefreshFloor(ConfigManager.Instance.buildingDic[gm.currentBuildingID]);
    }

    private void OnLeaveClicked()
    {
        if (UIManager.Instance == null)
            return;

        if (lastLayerCleared)
        {
            ExitBuilding();
            return;
        }

        CommonTips tips = UIManager.Instance.ShowCommonTips("离开地点", $"是否要离开{titleLabel.Text}？");
        tips.OnConfirm = ExitBuilding;
    }

    private void ExitBuilding()
    {
        PlayerManager.Instance?.FillExplorationArmor();
        UIManager.Instance.DeleteUI(this);
    }

    private void ShowPreview()
    {
        hpLabel.Text = "100";
        armorLabel.Text = "120";
        staminaLabel.Text = "25";
        bagLabel.Text = "1/20";
        titleLabel.Text = "渔网网咖";
        int active = previewLastLayer ? 4 : Mathf.Clamp(previewLayer, 1, 4);
        bool layerFinished = previewAllFinished || previewLastLayer;
        ShowLayer(4, active, Mathf.Min(4, active + (layerFinished ? 1 : 0)));
        desLabel.Text = "走廊一片寂静，两侧的门半掩着。";

        Room[] rooms =
        {
            // 单独运行场景时，预览物资最高值为 3、4、5 的分档边界。
            new() { ID = 9, Name = "网吧大厅", ExploreNum = 8, Medic = 1, Food = 2, Equip = 3 },
            new() { ID = 10, Name = "散座区", ExploreNum = 8, Medic = 1, Food = 4 },
            new() { ID = 11, Name = "包间区", ExploreNum = 16, Medic = 4, Food = 5 }
        };

        var cardScene = GD.Load<PackedScene>(CardPath);
        int[] remaining = { 8, 6, 12 };
        int[] indices = previewRoomCount switch { 1 => new[] { 1 }, 2 => new[] { 0, 2 }, _ => new[] { 0, 1, 2 } };
        foreach (int index in indices)
            AddRoomCard(cardScene, rooms[index], layerFinished ? 0 : remaining[index]);
        LayoutRoomCards();
        SetNavigationState(layerFinished, active == 4);
    }
}
