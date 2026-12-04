using Godot;
using MyProject;

public partial class ExploreStrategyUI : Control
{
    [Export] public ExploreRoomHeader roomHeader;

    // 5.房间描述、2/3搜索卡、4中断按钮、背景
    [Export] public Label desLabel;
    [Export] public Button quickBtn;
    [Export] public Button carefulBtn;
    [Export] public Button leaveBtn;
    [Export] public TextureRect bgImage;

    // 完成房间后仍允许点击整张卡以提示已探索完毕。
    [Export] public Button quickMaskBtn;
    [Export] public Button carefulMaskBtn;

    // F6 单跑这个场景时，勾选其中一个可以看对应的禁用样式
    [Export] public bool previewFinished = false;
    [Export] public bool previewNoStamina = false;

    private const string RoomChoosePath = "res://UI/Explore/RoomChooseUI.tscn";
    private const string ExploreChoosePath = "res://UI/Explore/ExploreChooseUI.tscn";
    private const string FinishedTip = "这里已经没有什么好探索的了。";
    private const int QuickCost = 1;
    private const int CarefulCost = 2;

    private static readonly Color NormalColor = new("#f4e7cd");

    private Room currentRoom;
    private bool desTyped = false;
    private bool finished = false;     // 探索次数用完：会改描述框和退出按钮

    public override void _Ready()
    {
        quickBtn.Pressed += () => DoSearch(1);
        carefulBtn.Pressed += () => DoSearch(2);
        leaveBtn.Pressed += OnLeaveClicked;
        quickMaskBtn.Pressed += OnMaskClicked;
        carefulMaskBtn.Pressed += OnMaskClicked;
        roomHeader.StatsRefreshed += RefreshSearchAvailability;

        // F6 单跑这个场景时单例都不存在，用假数据把界面画出来
        if (GameManager.Instance == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            ShowPreview();
            return;
        }
        RefreshAll();
    }

    // 统一刷新入口，后续别的流程可以直接调
    public void RefreshAll()
    {
        var gm = GameManager.Instance;
        Building building = ConfigManager.Instance.buildingDic[gm.currentBuildingID];
        currentRoom = ConfigManager.Instance.roomDic[gm.roomID];
        roomHeader.SetLocation(building.Name, currentRoom.Name);
        RefreshRoomProgress();
        RefreshNoise();
        ShowBuildingBg(building);

        RefreshBlockState();
        RefreshNumbers();

        // 描述只在进界面时打印一次，后面刷新不重复打字；探索完毕时显示固定文案，不打印房间描述
        if (!finished && !desTyped)
        {
            TextTyper.TypeText(desLabel, currentRoom.Des);
            desTyped = true;
        }
    }

    // 事件结算（含关键支线保留次数）之后才判断是否清空整层。
    public void ReturnFromSearch()
    {
        RefreshAll();
        TryLeaveCompletedLayer();
    }

    private bool TryLeaveCompletedLayer()
    {
        if (!finished) return false;
        var gm = GameManager.Instance;
        Building building = ConfigManager.Instance.buildingDic[gm.currentBuildingID];
        if (!gm.IsExploreLayerFinished(building, gm.exploreLayer)) return false;

        if (gm.exploreLayer < building.LayerNum)
            gm.exploreLayer++;
        BackToRoomChoose();
        return true;
    }

    private void RefreshBlockState()
    {
        var gm = GameManager.Instance;
        if (gm == null || currentRoom == null) return;
        bool nowFinished = gm.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum) <= 0;
        if (nowFinished != finished)
        {
            finished = nowFinished;
            ApplyFinishedLook(finished);
        }
    }

    private void RefreshSearchAvailability()
    {
        var player = PlayerManager.Instance;
        SetSearchAvailability(player.CanAffordExploreStamina(QuickCost), player.CanAffordExploreStamina(CarefulCost));
    }

    private void SetSearchAvailability(bool canSearchQuickly, bool canSearchCarefully)
    {
        quickBtn.Disabled = finished || !canSearchQuickly;
        carefulBtn.Disabled = finished || !canSearchCarefully;
        quickMaskBtn.Visible = finished;
        carefulMaskBtn.Visible = finished;
    }

    // 只有「探索次数用完」才切换描述文案和退出按钮文字
    private void ApplyFinishedLook(bool value)
    {
        desLabel.Text = value ? FinishedTip : (currentRoom != null ? currentRoom.Des : "");
        desLabel.AddThemeColorOverride("font_color", value ? Colors.White : NormalColor);
        desLabel.AddThemeFontSizeOverride("font_size", value ? 36 : 30);
        if (value) desTyped = true;   // 别让打字机把固定文案盖掉

        leaveBtn.Text = value ? "离开区域" : "中断探索";
    }

    private void OnMaskClicked() => UIManager.Instance?.ShowCommonTips2(FinishedTip);

    public void RefreshNumbers()
    {
        roomHeader.RefreshStats();
    }

    private void RefreshNoise()
    {
        roomHeader.SetNoise(GameManager.Instance.exploreNoise);
    }

    private void RefreshRoomProgress()
    {
        int remaining = GameManager.Instance.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);
        roomHeader.SetProgress(remaining, currentRoom.ExploreNum);
    }

    // type: 1=快速搜索 2=仔细搜索
    private void DoSearch(int type)
    {
        var pm = PlayerManager.Instance;
        var gm = GameManager.Instance;
        if (pm == null || gm == null)   // F6 预览状态，不跑逻辑
        {
            GD.Print("[ExploreStrategyUI] 预览模式，不执行搜索逻辑");
            return;
        }

        if (finished)
        {
            OnMaskClicked();
            return;
        }

        int cost = type == 1 ? QuickCost : CarefulCost;
        if (!pm.CostExploreStamina(cost))
        {
            RefreshNumbers();
            return;
        }

        // 一次搜索 = 一次探索，点下去立刻扣掉房间剩余次数
        gm.CostRoomExploreNum(gm.roomID);

        int addNoise = Tools.GetRandomNumber(type == 1 ? Consts.quickNoiseProgress : Consts.carefulNoiseProgress);
        gm.exploreNoise += addNoise;
        if (gm.exploreNoise >= 100)
        {
            gm.exploreNoise -= 100;   // 满100减100，多余部分不保留
            if (TriggerBattle(() => ContinueSearch(type)))
                return;
        }

        ContinueSearch(type);
    }

    private void ContinueSearch(int type)
    {
        Show();
        RefreshNumbers();
        RefreshNoise();
        RefreshRoomProgress();

        // 五、探索详情界面：抽事件、逐字打描述、发奖励、生成选项
        // 本界面不销毁，事件链走完删掉详情界面后直接露出来并 RefreshAll
        var ui = UIManager.Instance.CreateUI(ExploreChoosePath);
        if (ui is ExploreChooseUI choose) choose.Init(type, this);
    }

    private bool TriggerBattle(System.Action resume)
    {
        if (!UIManager.Instance.OpenBattleFromPool(currentRoom.EnemyPool, resume, () =>
        {
            Show();
            RefreshAll();
        }))
            return false;
        Hide();
        return true;
    }

    private void OnLeaveClicked()
    {
        if (UIManager.Instance == null) return;

        // 探索完毕：不弹风险提示，直接返回房间选择界面
        if (finished)
        {
            if (!TryLeaveCompletedLayer())
                BackToRoomChoose();
            return;
        }

        var gm = GameManager.Instance;
        int noise = gm == null ? 0 : gm.exploreNoise;
        string tip;
        if (noise <= 30) tip = "当前噪音低，撤离时不会引起丧尸注意，是否确定中途撤离？";
        else if (noise <= 60) tip = "当前噪音较高，撤离时可能会引起丧尸注意，是否确定中途撤离？";
        else tip = "当前噪音值高，撤离时会引发丧尸暴动，是否确定中途撤离？";

        CommonTips tips = UIManager.Instance.ShowCommonTips("撤离提示", tip);
        tips.OnConfirm = () =>
        {
            // 低噪音不触发；中噪音按 噪音/100 概率；高噪音必定触发
            bool fight = noise > 60 || (noise > 30 && GD.RandRange(1, 100) <= noise);
            if (!fight || !TriggerBattle(BackToRoomChoose))
                BackToRoomChoose();
        };
    }

    // 中断或离开单个房间时，返回选房。只有整层探索完毕才推进楼层。
    private void BackToRoomChoose()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        gm.exploreState = 1;
        UIManager.Instance.DeleteUI(this);
        UIManager.Instance.CreateUI(RoomChoosePath);
    }

    // 专属建筑背景优先，网咖使用确认稿里的内景，其余建筑使用通用走廊。
    private void ShowBuildingBg(Building building)
    {
        string path = $"res://Assets/Images/BuildingBg/{building.Image}.png";
        if (!ResourceLoader.Exists(path))
            path = building.Image == "building_netbar"
                ? "res://Assets/Images/UI/Explore/Strategy/strategy_netbar.webp"
                : "res://Assets/Images/UI/Explore/RoomChoose/room_choose_corridor.webp";
        bgImage.Texture = GD.Load<Texture2D>(path);
    }

    // F6 单跑预览用的假数据（不读项目单例）
    private void ShowPreview()
    {
        if (previewFinished)
            roomHeader.SetProgress(0, 8);
        desLabel.Text = "网吧大厅一片寂静，电脑屏幕早已熄灭。";

        // 单跑预览：勾哪个开关就看哪种禁用样式
        if (previewFinished)
        {
            finished = true;
            ApplyFinishedLook(true);
            SetSearchAvailability(false, false);
        }
        else if (previewNoStamina)
        {
            roomHeader.SetStamina(0);
            SetSearchAvailability(false, false);
        }
    }
}
