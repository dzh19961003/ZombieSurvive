using Godot;
using MyProject;

public partial class RoomChooseUI : Control
{
    [Export] public Label hpLabel;
    [Export] public Label armorLabel;
    [Export] public Label staminaLabel;
    [Export] public Label bagLabel;
    [Export] public Label titleLabel;
    [Export] public Label hintLabel;
    [Export] public Label desLabel;
    [Export] public RoomChooseRoute route;
    [Export] public ExploreLayerDots layerDots;
    [Export] public Label layerCounter;
    [Export] public HBoxContainer roomRow;
    [Export] public Button leaveBtn;
    [Export] public TextureRect bgImage;
    [Export] public Button nextLayerBtn;

    [Export] public bool previewAllFinished;
    [Export] public bool previewLastLayer;
    [Export(PropertyHint.Range, "1,3")] public int previewRoomCount = 3;
    [Export(PropertyHint.Range, "1,4")] public int previewLayer = 3;

    private const string CardPath = "res://UI/Explore/roomCard.tscn";
    private const string RoomChoosePath = "res://UI/Explore/RoomChooseUI.tscn";
    private const string RoomFinishedTip = "这里已经没有什么好探索的了。";
    private const string LastLayerTip = "这次已经探索完毕了，下次再来吧。";
    private static readonly Color NormalColor = new("#f4e7cd");
    private static readonly Color WarnColor = new(1f, 0.35f, 0.3f);

    private bool desTyped;
    private bool lastLayerMasked;
    private Texture2D fallbackBackground;

    public override void _Ready()
    {
        leaveBtn.Pressed += OnLeaveClicked;
        nextLayerBtn.Pressed += OnNextLayerClicked;
        fallbackBackground = bgImage.Texture;

        if (GameManager.Instance == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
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
        titleLabel.Text = building.Name;
        ShowLayer(building.LayerNum, gm.exploreLayer);
        SpawnRooms(building, gm.exploreLayer);
        ShowBuildingBg(building);
        CheckLayerState(building);

        if (!desTyped)
        {
            TextTyper.TypeText(desLabel, building.EnterDes);
            desTyped = true;
        }
    }

    private void CheckLayerState(Building building)
    {
        var gm = GameManager.Instance;
        bool allFinished = true;
        foreach (Node node in roomRow.GetChildren())
        {
            if (node is RoomCard card && !card.IsFinished)
            {
                allFinished = false;
                break;
            }
        }

        bool isLastLayer = gm.exploreLayer >= building.LayerNum;
        SetNavigationState(allFinished && !isLastLayer, isLastLayer && (allFinished || gm.lastLayerFinished));
    }

    private void SetNavigationState(bool showNext, bool maskAll)
    {
        hintLabel.Visible = !showNext && !maskAll;
        nextLayerBtn.Visible = showNext;
        route.SetArrowsVisible(!showNext && !maskAll);
        lastLayerMasked = maskAll;

        foreach (Node node in roomRow.GetChildren())
            if (node is RoomCard card)
                card.mask.Visible = maskAll || card.IsFinished;

        if (maskAll)
        {
            desLabel.Text = LastLayerTip;
            desTyped = true;
        }
    }

    private void ShowBuildingBg(Building building)
    {
        string path = $"res://Assets/Images/BuildingBg/{building.Image}.png";
        bgImage.Texture = ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) ?? fallbackBackground : fallbackBackground;
    }

    public void RefreshNumbers()
    {
        var pm = PlayerManager.Instance;
        var gm = GameManager.Instance;

        hpLabel.Text = pm.Hp.ToString();
        armorLabel.Text = pm.Armor.ToString();
        staminaLabel.Text = pm.ExploreStamina.ToString();

        int kinds = gm.BagItemDic.Count;
        int cap = pm.BagNum;
        bagLabel.Text = $"{kinds}/{cap}";
        bagLabel.AddThemeColorOverride("font_color", kinds > cap ? WarnColor : NormalColor);
    }

    private void ShowLayer(int total, int current)
    {
        int active = total > 0 ? Mathf.Clamp(current, 1, total) : 0;
        layerDots.SetLayer(total, active);
        layerCounter.Text = total > 0 ? $"{active}/{total}" : "";
    }

    private void SpawnRooms(Building building, int layer)
    {
        ClearRoomCards();
        var cardScene = GD.Load<PackedScene>(CardPath);
        foreach (int id in building.RoomID)
        {
            Room room = ConfigManager.Instance.roomDic[id];
            if (room.RoomLayer == layer)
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

        if (lastLayerMasked)
        {
            UIManager.Instance?.ShowCommonTips2(LastLayerTip);
            return;
        }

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

    private void OnNextLayerClicked()
    {
        var gm = GameManager.Instance;
        if (gm == null)
            return;

        gm.exploreLayer++;
        UIManager.Instance.DeleteUI(this);
        UIManager.Instance.CreateUI(RoomChoosePath);
    }

    private void OnLeaveClicked()
    {
        if (UIManager.Instance == null)
            return;

        if (lastLayerMasked)
        {
            UIManager.Instance.DeleteUI(this);
            return;
        }

        CommonTips tips = UIManager.Instance.ShowCommonTips("离开地点", $"是否要离开{titleLabel.Text}？");
        tips.OnConfirm = () => UIManager.Instance.DeleteUI(this);
    }

    private void ShowPreview()
    {
        hpLabel.Text = "100";
        armorLabel.Text = "120";
        staminaLabel.Text = "25";
        bagLabel.Text = "1/20";
        titleLabel.Text = "渔网网咖";
        ShowLayer(4, previewLastLayer ? 4 : Mathf.Clamp(previewLayer, 1, previewAllFinished ? 3 : 4));
        desLabel.Text = "走廊一片寂静，两侧的门半掩着。";

        Room[] rooms =
        {
            new() { ID = 9, Name = "网吧大厅", ExploreNum = 8, Medic = 1, Food = 2, Equip = 1 },
            new() { ID = 11, Name = "散座区", ExploreNum = 8, Medic = 1, Food = 2 },
            new() { ID = 10, Name = "包间区", ExploreNum = 16, Medic = 1, Food = 2 }
        };

        var cardScene = GD.Load<PackedScene>(CardPath);
        int[] remaining = { 8, 6, 12 };
        int[] indices = previewRoomCount switch { 1 => new[] { 1 }, 2 => new[] { 0, 2 }, _ => new[] { 0, 1, 2 } };
        foreach (int index in indices)
            AddRoomCard(cardScene, rooms[index], previewAllFinished || previewLastLayer ? 0 : remaining[index]);
        LayoutRoomCards();
        SetNavigationState(previewAllFinished && !previewLastLayer, previewLastLayer);
    }
}
