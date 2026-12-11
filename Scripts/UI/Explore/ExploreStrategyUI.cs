using System;
using Godot;
using MyProject;
using System.Collections.Generic;
using System.Linq;

public partial class ExploreStrategyUI : Control
{
    [Export] public ExploreRoomHeader roomHeader;

    [Export] public Label desLabel;
    [Export] public ExploreStrategyButton quickBtn;
    [Export] public ExploreStrategyButton carefulBtn;
    [Export] public Button leaveBtn;
    [Export] public ExploreBackdrop bgImage;
    [Export] private Control stage;
    [Export] private Marker2D quickRoute;
    [Export] private Marker2D carefulRoute;
    [Export] private Label quickNoise;
    [Export] private Label carefulNoise;

    // 完成房间后仍允许点击搜索区域以提示已探索完毕。
    [Export] public Button quickMaskBtn;
    [Export] public Button carefulMaskBtn;

    // F6 单跑这个场景时，勾选其中一个可以看对应的禁用样式
    [Export] public bool previewFinished = false;
    [Export] public bool previewNoStamina = false;

    private const string RoomChoosePath = "res://UI/Explore/RoomChooseUI.tscn";
    private const string ExploreChoosePath = "res://UI/Explore/ExploreChooseUI.tscn";
    private const string FinishedTip = "这里已经没有什么好探索的了。";
    private const string VisitExhaustedTip = "本次搜索已结束，离开区域后可继续未完成的关键支线。";
    private const int QuickCost = 1;
    private const int CarefulCost = 2;
    private const double SearchDuration = 2.0;
    private const double IconAppearDuration = 0.12;
    private const double IconFlightDelay = 0.19;
    private const double IconFlightDuration = 0.42;
    private const double NoiseIconStagger = 0.06;

    private static readonly Color NormalColor = new("#f4e7cd");

    private Room currentRoom;
    private readonly HashSet<int> skippedKeySubTasks = new();
    private readonly RandomNumberGenerator iconRandom = new();
    private bool desTyped = false;
    private bool finished;
    private bool visitExhausted;
    private bool searchInProgress;
    private Control searchPlayback;
    private AnimatedSprite2D searchSprite;
    private ProgressBar searchProgress;

    internal void SkipKeySubTask(int id) => skippedKeySubTasks.Add(id);

    public override void _Ready()
    {
        searchPlayback = GetNode<Control>("SearchPlayback");
        searchSprite = searchPlayback.GetNode<AnimatedSprite2D>("Panel/Animation");
        searchProgress = searchPlayback.GetNode<ProgressBar>("Panel/Progress");
        quickBtn.SetCost(QuickCost);
        carefulBtn.SetCost(CarefulCost);
        quickNoise.Text = FormatNoiseRange(Consts.quickNoiseProgress);
        carefulNoise.Text = FormatNoiseRange(Consts.carefulNoiseProgress);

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

    private static string FormatNoiseRange(List<int> values)
    {
        int min = values.Min();
        int max = values.Max();
        return min == max ? $"+{min}%" : $"+{min}–{max}%";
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
        bgImage.ShowRoom(building.Image, currentRoom.Image);

        RefreshBlockState();
        RefreshNumbers();

        // 描述只在进界面时打印一次，后面刷新不重复打字；探索完毕时显示固定文案，不打印房间描述
        if (!finished && !visitExhausted && !desTyped)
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

        if (gm.GetBuildingExploreProgress(building.ID) == 100)
            PlayerManager.Instance.FillExplorationArmor();

        if (gm.exploreLayer < building.LayerNum)
            gm.exploreLayer++;
        BackToRoomChoose();
        return true;
    }

    private void RefreshBlockState()
    {
        var gm = GameManager.Instance;
        if (gm == null || currentRoom == null) return;
        int remaining = gm.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);
        bool nowFinished = remaining <= 0;
        bool nowVisitExhausted = !nowFinished && remaining <= skippedKeySubTasks.Count;
        if (nowFinished != finished || nowVisitExhausted != visitExhausted)
        {
            finished = nowFinished;
            visitExhausted = nowVisitExhausted;
            ApplyFinishedLook();
        }
    }

    private void RefreshSearchAvailability()
    {
        var player = PlayerManager.Instance;
        SetSearchAvailability(player.CanAffordExploreStamina(QuickCost), player.CanAffordExploreStamina(CarefulCost));
    }

    private void SetSearchAvailability(bool canSearchQuickly, bool canSearchCarefully)
    {
        bool blocked = finished || visitExhausted;
        quickBtn.Disabled = blocked || !canSearchQuickly;
        carefulBtn.Disabled = blocked || !canSearchCarefully;
        quickMaskBtn.Visible = blocked;
        carefulMaskBtn.Visible = blocked;
    }

    private void ApplyFinishedLook()
    {
        bool blocked = finished || visitExhausted;
        desLabel.Text = blocked ? (finished ? FinishedTip : VisitExhaustedTip) : (currentRoom?.Des ?? "");
        desLabel.AddThemeColorOverride("font_color", blocked ? Colors.White : NormalColor);
        desLabel.AddThemeFontSizeOverride("font_size", blocked ? 36 : 30);
        if (blocked) desTyped = true;
        leaveBtn.Text = blocked ? "离开区域" : "中断探索";
    }

    private void OnMaskClicked() => UIManager.Instance?.ShowCommonTips2(finished ? FinishedTip : VisitExhaustedTip);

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
        if (searchInProgress) return;

        var pm = PlayerManager.Instance;
        var gm = GameManager.Instance;
        if (pm == null || gm == null || ConfigManager.Instance == null)
        {
            PlaySearch(type == 1, () => SetSearchInProgress(false));
            return;
        }

        if (finished || visitExhausted)
        {
            OnMaskClicked();
            return;
        }

        int forcedSubTask = gm.GetForcedRoomSubTask(currentRoom, skippedKeySubTasks);
        bool keySearch = gm.IsKeySubTask(forcedSubTask);
        int remaining = gm.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);
        if (!keySearch && remaining <= gm.CountUnfinishedKeySubTasks(currentRoom))
            return;

        int cost = type == 1 ? QuickCost : CarefulCost;
        if (!pm.CostExploreStamina(cost))
        {
            RefreshNumbers();
            return;
        }

        // 普通搜索立即扣次数；关键支线只在 9998 结算时扣次数。
        if (!keySearch)
            gm.CostRoomExploreNum(currentRoom.ID);

        int addNoise = Tools.GetRandomNumber(type == 1 ? Consts.quickNoiseProgress : Consts.carefulNoiseProgress);
        int targetNoise = gm.exploreNoise + addNoise;
        bool triggersBattle = targetNoise >= 100;
        gm.exploreNoise = triggersBattle ? targetNoise - 100 : targetNoise;

        PlaySearch(type == 1, () =>
        {
            int remainingAfter = gm.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);
            Tween animation = AnimateSearchIcons(type == 1, addNoise, remainingAfter, targetNoise);
            roomHeader.AppendSearchGain(animation, remainingAfter, currentRoom.ExploreNum, targetNoise);
            animation.TweenCallback(Callable.From(() =>
            {
                SetSearchInProgress(false);
                if (triggersBattle && TriggerBattle(() => ContinueSearch(type, forcedSubTask)))
                    return;

                ContinueSearch(type, forcedSubTask);
            }));
        });
        RefreshNumbers();
    }

    private void PlaySearch(bool quick, Action onComplete)
    {
        SetSearchInProgress(true);
        searchProgress.Value = 0;
        searchPlayback.Show();
        searchSprite.Play(quick ? "quick" : "careful");

        Tween playback = CreateTween();
        playback.TweenProperty(searchProgress, "value", searchProgress.MaxValue, SearchDuration);
        playback.TweenCallback(Callable.From(() =>
        {
            searchPlayback.Hide();
            searchSprite.Stop();
            onComplete();
        }));
    }

    private void SetSearchInProgress(bool active)
    {
        searchInProgress = active;
        stage.MouseBehaviorRecursive = active ? MouseBehaviorRecursiveEnum.Disabled : MouseBehaviorRecursiveEnum.Inherited;
        stage.FocusBehaviorRecursive = active ? FocusBehaviorRecursiveEnum.Disabled : FocusBehaviorRecursiveEnum.Inherited;
    }

    private Tween AnimateSearchIcons(bool quick, int addNoise, int remaining, int targetNoise)
    {
        Tween animation = CreateTween().SetParallel();
        Transform2D toStage = stage.GetGlobalTransformWithCanvas().AffineInverse();
        Marker2D route = quick ? quickRoute : carefulRoute;
        var (progressTexture, progressEnd) = roomHeader.GetProgressIconTarget(remaining, currentRoom.ExploreNum);
        Vector2 progressStart = toStage * route.GetGlobalTransformWithCanvas().Origin;
        AddFlyingIcon(animation, progressTexture, 68, progressStart, toStage * progressEnd, 0);

        Label noiseSource = quick ? quickNoise : carefulNoise;
        Transform2D noiseToStage = toStage * noiseSource.GetGlobalTransformWithCanvas();
        var (noiseTexture, noiseEnd) = roomHeader.GetNoiseIconTarget(targetNoise);
        int iconCount = Mathf.CeilToInt(addNoise / 10f);
        float spacing = Mathf.Min(64, noiseSource.Size.X / Mathf.Max(1, iconCount));
        for (int i = 0; i < iconCount; i++)
        {
            float x = (i - (iconCount - 1) / 2f) * spacing + iconRandom.RandfRange(-0.2f, 0.2f) * spacing;
            float y = iconRandom.RandfRange(-32, 12);
            Vector2 start = noiseToStage * (noiseSource.Size / 2 + new Vector2(x, y));
            AddFlyingIcon(animation, noiseTexture, 44, start, toStage * noiseEnd, i * NoiseIconStagger);
        }

        return animation.SetParallel(false);
    }

    private void AddFlyingIcon(Tween animation, Texture2D texture, float width, Vector2 start, Vector2 end, double delay)
    {
        Vector2 scale = Vector2.One * (width / texture.GetWidth());
        var icon = new Sprite2D
        {
            Texture = texture,
            Position = start,
            Scale = scale,
            Modulate = new Color(1, 1, 1, 0),
        };
        stage.AddChild(icon);

        double flightStart = delay + IconFlightDelay;
        double arrival = flightStart + IconFlightDuration;
        animation.TweenProperty(icon, "modulate:a", 1f, IconAppearDuration).SetDelay(delay);
        animation.TweenProperty(icon, "position", end, IconFlightDuration).SetDelay(flightStart)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        animation.TweenProperty(icon, "scale", scale * 0.55f, IconFlightDuration).SetDelay(flightStart);
        animation.TweenCallback(Callable.From(icon.QueueFree)).SetDelay(arrival);
    }

    private void ContinueSearch(int type, int forcedSubTask)
    {
        Show();
        RefreshNumbers();
        RefreshNoise();
        RefreshRoomProgress();

        // 五、探索详情界面：抽事件、逐字打描述、发奖励、生成选项
        // 本界面不销毁，事件链走完删掉详情界面后直接露出来并 RefreshAll
        var ui = UIManager.Instance.CreateUI(ExploreChoosePath);
        if (ui is ExploreChooseUI choose) choose.Init(type, this, forcedSubTask);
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
        if (searchInProgress || UIManager.Instance == null) return;

        // 真清空才可能自动进下一层；本次预留次数用尽也可直接离开区域。
        if (finished || visitExhausted)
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
            ApplyFinishedLook();
            SetSearchAvailability(false, false);
        }
        else if (previewNoStamina)
        {
            roomHeader.SetStamina(0);
            SetSearchAvailability(false, false);
        }
    }
}
