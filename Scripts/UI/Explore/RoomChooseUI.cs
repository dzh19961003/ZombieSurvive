using System;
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
    [Export] private AudioStream entryFootsteps;

    [Export] public bool previewAllFinished;
    [Export] public bool previewLastLayer;
    [Export(PropertyHint.Range, "1,3")] public int previewRoomCount = 3;
    [Export(PropertyHint.Range, "1,4")] public int previewLayer = 2;

    private const string CardPath = "res://UI/Explore/roomCard.tscn";
    private const string StrategyPath = "res://UI/Explore/ExploreStrategyUI.tscn";
    private const double PushInSeconds = 0.72;
    private const double HoldSeconds = 0.70;
    private const double RevealSeconds = 0.58;
    private const double ExitFadeSeconds = 0.32;
    private const double PullbackSeconds = PushInSeconds + RevealSeconds - ExitFadeSeconds;
    private const float LowerUiFadeSeconds = 0.3f;
    private const string RoomFinishedTip = "这里已经没有什么好探索的了。";
    private const string LockedLayerTip = "你还没有到达过这里。";

    private bool desTyped;
    private int currentFloor;
    private string buildingName;
    private bool lastLayerCleared;
    private int highestUnlockedLayer;
    private bool transitioning;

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
        nextFloor.SetState($"前往区域{currentFloor + 1}", 41, false, false);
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
        var ui = UIManager.Instance;
        if (transitioning || gm == null || ui == null ||
            ConfigManager.Instance?.roomDic.TryGetValue(roomID, out var room) != true)
            return;

        foreach (Node node in roomRow.GetChildren())
        {
            if (node is RoomCard card && card.RoomID == roomID && card.IsFinished)
            {
                UIManager.Instance?.ShowCommonTips2(RoomFinishedTip);
                return;
            }
        }

        ExploreStrategyUI strategy = null;
        PlayRoomTransition($"进入{room.Name}中", onCovered: () =>
        {
            int previousRoom = gm.roomID;
            int previousState = gm.exploreState;
            gm.roomID = roomID;
            gm.exploreState = 1;
            strategy = ui.CreateUI(StrategyPath) as ExploreStrategyUI;
            if (strategy != null) return;

            gm.roomID = previousRoom;
            gm.exploreState = previousState;
        }, onRevealed: () =>
        {
            if (strategy == null) return;
            strategy.RevealCards();
            ui.DeleteUI(this);
        });
    }

    internal void ReturnFromRoom(ExploreStrategyUI previous)
    {
        // Keep the old room visible through the fade. The transition layer draws above both panels.
        previous.Show();
        previous.MoveToFront();
        var room = ConfigManager.Instance.roomDic.GetValueOrDefault(GameManager.Instance.roomID);
        PlayRoomTransition($"正在退出{room?.Name ?? "当前房间"}", previous: previous);
    }

    public override void _Input(InputEvent input)
    {
        if (transitioning) GetViewport().SetInputAsHandled();
    }

    private void PlayRoomTransition(string text, Action onCovered = null, Action onRevealed = null,
        ExploreStrategyUI previous = null)
    {
        transitioning = true;
        bool leaving = previous != null;
        var stage = GetNode<Control>("Stage");
        var foreground = new List<(CanvasItem Node, Color Color)>();
        foreach (var child in stage.GetChildren())
        {
            if (child is CanvasItem item && item != bgImage)
                foreground.Add((item, item.Modulate));
        }

        var startPosition = bgImage.Position;
        var startScale = bgImage.Scale;
        var startPivot = bgImage.PivotOffset;
        bgImage.PivotOffset = bgImage.Size * 0.5f;
        Vector2 pushDirection = stage.Size * 0.5f - (startPosition + bgImage.PivotOffset);
        var layer = new CanvasLayer { Name = leaving ? "RoomExitTransition" : "RoomEntryTransition", Layer = 120 };
        AddChild(layer);
        var cover = new ColorRect
        {
            Name = "Cover",
            Color = Colors.Black,
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = MouseFilterEnum.Stop
        };
        layer.AddChild(cover);
        cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var caption = new Label
        {
            Name = "Caption",
            Text = text,
            Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        cover.AddChild(caption);
        caption.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        caption.AddThemeFontSizeOverride("font_size", 48);
        var footsteps = new AudioStreamPlayer
        {
            Name = "Footsteps",
            Stream = entryFootsteps,
            Bus = "Effects",
            VolumeDb = -4f
        };
        layer.AddChild(footsteps);

        void FramePush(float progress)
        {
            float camera = Mathf.SmoothStep(0f, 1f, progress);
            float uiOpacity = 1f - Mathf.SmoothStep(0f, 0.78f, progress);
            float lowerOpacity = leaving
                ? 1f - Mathf.SmoothStep(0f, LowerUiFadeSeconds, progress * (float)PullbackSeconds)
                : uiOpacity;
            bgImage.Scale = startScale * Mathf.Lerp(1f, 1.65f, camera);
            bgImage.Position = startPosition + pushDirection * camera;
            foreach (var (item, color) in foreground)
                item.Modulate = new Color(color, color.A * (item == roomHeader || item == layerDots ? uiOpacity : lowerOpacity));
            float opacity = leaving ? Mathf.SmoothStep(0.60f, 1f, progress) : Mathf.SmoothStep(0.12f, 1f, progress);
            cover.Modulate = new Color(1f, 1f, 1f, opacity);
        }

        void RestoreFrame()
        {
            bgImage.Scale = startScale;
            bgImage.Position = startPosition;
            bgImage.PivotOffset = startPivot;
            foreach (var (item, color) in foreground)
                item.Modulate = color;
        }

        if (entryFootsteps != null)
            footsteps.Play();
        var transition = CreateTween().SetIgnoreTimeScale(true);
        if (leaving)
        {
            transition.TweenProperty(cover, "modulate:a", 1f, ExitFadeSeconds);
            transition.TweenCallback(Callable.From(() =>
            {
                FramePush(1f);
                UIManager.Instance.DeleteUI(previous);
                caption.Show();
            }));
            transition.TweenInterval(HoldSeconds);
            transition.TweenCallback(Callable.From(caption.Hide));
            transition.TweenMethod(Callable.From<float>(FramePush), 1f, 0f, PullbackSeconds);
            transition.TweenCallback(Callable.From(RestoreFrame));
        }
        else
        {
            transition.TweenMethod(Callable.From<float>(FramePush), 0f, 1f, PushInSeconds);
            transition.TweenCallback(Callable.From(caption.Show));
            transition.TweenInterval(HoldSeconds);
            transition.TweenCallback(Callable.From(() =>
            {
                RestoreFrame();
                onCovered?.Invoke();
            }));
            transition.TweenProperty(cover, "modulate:a", 0f, RevealSeconds)
                .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        }
        transition.TweenCallback(Callable.From(() =>
        {
            footsteps.Stop();
            layer.QueueFree();
            transitioning = false;
            onRevealed?.Invoke();
        }));
    }

    private void OnLayerSelected(int layer)
    {
        if (transitioning) return;
        if (layer > highestUnlockedLayer)
        {
            UIManager.Instance?.ShowCommonTips2(LockedLayerTip, allowClickThrough: true);
            return;
        }

        var gm = GameManager.Instance;
        if (gm == null || gm.exploreLayer == layer) return;
        PlayRoomTransition("正在进入", onCovered: () =>
        {
            gm.exploreLayer = layer;
            RefreshFloor(ConfigManager.Instance.buildingDic[gm.currentBuildingID]);
        });
    }

    private void OnLeaveClicked()
    {
        if (transitioning || UIManager.Instance == null)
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
        UIManager.Instance.SetInsideExplorationBuilding(false);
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
