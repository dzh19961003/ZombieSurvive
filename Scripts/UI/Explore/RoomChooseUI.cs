using System.Collections.Generic;
using Godot;
using MyProject;

public partial class RoomChooseUI : Control
{
    [Export] private ExploreRoomHeader roomHeader;
    [Export] private Control directions;
    [Export] private Control complete;
    [Export] private ExploreActionButton nextFloor;
    [Export] private Label topFloor;
    [Export] public Label desLabel;
    [Export] public RoomChooseRoute route;
    [Export] public ExploreLayerDots layerDots;
    [Export] public HBoxContainer roomRow;
    [Export] public Button leaveBtn;
    [Export] public ExploreBackdrop bgImage;

    [Export] public bool previewAllFinished;
    [Export] public bool previewLastLayer;
    [Export(PropertyHint.Range, "1,3")] public int previewRoomCount = 3;
    [Export(PropertyHint.Range, "1,4")] public int previewLayer = 2;

    private const string CardPath = "res://UI/Explore/roomCard.tscn";
    private const string RoomFinishedTip = "这里已经没有什么好探索的了。";
    private const string LockedLayerTip = "你还没有到达过这里。";

    private bool desTyped;
    private int currentFloor;
    private string buildingName;
    private bool lastLayerCleared;
    private int highestUnlockedLayer;

    public override void _Ready()
    {
        leaveBtn.Pressed += OnLeaveClicked;
        layerDots.LayerSelected += OnLayerSelected;

        nextFloor.Pressed += () => OnLayerSelected(currentFloor + 1);
        if (!roomHeader.InGame)
        {
            ShowPreview();
            return;
        }
        RefreshAll();
    }

    public void RefreshAll()
    {
        RefreshNumbers();
        var gm = GameManager.Instance;
        Building building = ConfigManager.Instance.buildingDic[gm.currentBuildingID];
        buildingName = building.Name;
        // 只显示本次进入建筑后真正到过的房间，切换楼层不会改变当前位置。
        var rooms = ConfigManager.Instance.roomDic;
        Room last = building.RoomID.Contains(gm.roomID) ? rooms.GetValueOrDefault(gm.roomID) : null;
        roomHeader.SetLocation(buildingName, last?.Name ?? buildingName + "入口");
        var backdrop = last ?? (building.RoomID.Count > 0 ? rooms.GetValueOrDefault(building.RoomID[0]) : null);
        bgImage.ShowRoom(backdrop?.Image);
        RefreshFloor(building);

        if (!desTyped)
        {
            TextTyper.TypeText(desLabel, last?.Des ?? building.EnterDes);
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
        directions.Visible = route.Visible = !layerFinished;
        complete.Visible = layerFinished;
        topFloor.Visible = isLastLayer;
        nextFloor.Visible = !isLastLayer;
        nextFloor.SetState($"前往{currentFloor + 1}层", 41, false, false);
        lastLayerCleared = layerFinished && isLastLayer;
    }

    public void RefreshNumbers() => roomHeader.RefreshStats();

    private void ShowLayer(int total, int current, int unlocked)
    {
        int active = total > 0 ? Mathf.Clamp(current, 1, total) : 0;
        currentFloor = active;
        highestUnlockedLayer = unlocked;
        layerDots.SetLayer(total, active, unlocked);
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

    private void LayoutRoomCards()
    {
        int count = roomRow.GetChildCount();
        int gap = roomRow.GetThemeConstant("separation");
        int width = count switch { 1 => 616, 2 => 500, _ => 328 };
        foreach (RoomCard card in roomRow.GetChildren())
            card.SetDisplayWidth(width);
        route.SetRooms(roomRow, width, gap);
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

        CommonTips tips = UIManager.Instance.ShowCommonTips("离开地点", $"是否要离开{buildingName}？");
        tips.OnConfirm = ExitBuilding;
    }

    private void ExitBuilding()
    {
        PlayerManager.Instance?.FillExplorationArmor();
        UIManager.Instance.DeleteUI(this);
    }

    private void ShowPreview()
    {
        buildingName = "第一小学";
        int active = previewLastLayer ? 4 : Mathf.Clamp(previewLayer, 1, 4);
        bool layerFinished = previewAllFinished || previewLastLayer;
        ShowLayer(4, active, Mathf.Min(4, active + (layerFinished ? 1 : 0)));
        roomHeader.SetLocation(buildingName, layerFinished ? "医务室" : "办公室");
        bgImage.ShowRoom(layerFinished ? "room_37" : "room_36");
        desLabel.Text = layerFinished ? "药柜和病床都检查过了。窗外吹进一阵风，床边的帘子轻轻晃动。" :
            "办公桌上堆满了作业本，抽屉半开着。\n靠窗的柜子里还有几瓶常备药。";

        Room[] rooms =
        {
            new() { ID = 35, Image = "room_35", Name = "教室区", ExploreNum = 20, Food = 2, Equip = 3, Material = 1 },
            new() { ID = 36, Image = "room_36", Name = "办公室", ExploreNum = 16, Medic = 1, Food = 4, Material = 2 },
            new() { ID = 37, Image = "room_37", Name = "医务室", ExploreNum = 8, Medic = 4, Equip = 5 }
        };

        var cardScene = GD.Load<PackedScene>(CardPath);
        int[] remaining = { 12, 7, 8 };
        int[] indices = previewRoomCount switch { 1 => new[] { 1 }, 2 => new[] { 0, 2 }, _ => new[] { 0, 1, 2 } };
        foreach (int index in indices)
            AddRoomCard(cardScene, rooms[index], layerFinished ? 0 : remaining[index]);
        LayoutRoomCards();
        SetNavigationState(layerFinished, active == 4);
    }
}
