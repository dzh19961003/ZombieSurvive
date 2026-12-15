using System;
using Godot;
using MyProject;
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
    [Export] private Label heading;
    [Export] private TextureRect done;

    // F6 单跑这个场景时，勾选其中一个可以看对应的禁用样式
    [Export] public bool previewFinished = false;
    [Export] public bool previewNoStamina = false;

    private const string RoomChoosePath = "res://UI/Explore/RoomChooseUI.tscn";
    private const string ExploreChoosePath = "res://UI/Explore/ExploreChooseUI.tscn";
    private const string FinishedTip = "这里已经没有什么可探索的了。";
    private const int RewardPool = 5001;
    private const double SearchDuration = 2.0;
    private const double IconAppearDuration = 0.12;
    private const double IconFlightDelay = 0.19;
    private const double IconFlightDuration = 0.42;
    private const double NoiseIconStagger = 0.06;

    private Room currentRoom;
    private RoomDeck deck;
    private readonly RandomNumberGenerator iconRandom = new();
    private bool searchInProgress;
    private Control searchPlayback;
    private AnimatedSprite2D searchSprite;
    private ProgressBar searchProgress;
    private int eventSlot = -1;
    private int Left => GameManager.Instance.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);

    public override void _Ready()
    {
        searchPlayback = GetNode<Control>("SearchPlayback");
        searchSprite = searchPlayback.GetNode<AnimatedSprite2D>("Panel/Animation");
        searchProgress = searchPlayback.GetNode<ProgressBar>("Panel/Progress");
        quickBtn.action.Pressed += () => SelectCard(0);
        carefulBtn.action.Pressed += () => SelectCard(1);
        leaveBtn.Pressed += OnLeaveClicked;
        if (GameManager.Instance == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            quickBtn.Display(new(CardKind.Quick), 10, previewFinished, previewNoStamina, previewFinished ? 0 : 8);
            carefulBtn.Display(new(CardKind.Careful), 20, previewFinished, previewNoStamina, previewFinished ? 0 : 8);
            if (previewFinished)
            {
                roomHeader.SetProgress(0, 8);
                desLabel.Text = FinishedTip;
                done.Visible = true;
            }
            if (previewNoStamina) roomHeader.SetStamina(0);
            return;
        }
        var gm = GameManager.Instance;
        currentRoom = ConfigManager.Instance.roomDic[gm.roomID];
        deck = gm.EnterDeck(currentRoom);
        roomHeader.SetLocation(ConfigManager.Instance.buildingDic[gm.currentBuildingID].Name,
            currentRoom.Name, currentRoom.RoomLayer);
        bgImage.ShowRoom(currentRoom.Image);
        roomHeader.StatsRefreshed += RefreshCards;
        RefreshAll();
    }

    private void RefreshCards()
    {
        if (deck == null || searchInProgress) return;
        for (int i = 0; i < 2; i++)
        {
            var card = deck.Slots[i];
            var button = i == 0 ? quickBtn : carefulBtn;
            button.Display(card, deck.Noise(card), card.Search && !deck.CanSearch(Left),
                card.Search && !PlayerManager.Instance.CanAffordExploreStamina(card.Cost), Left);
        }
    }

    public void RefreshAll()
    {
        bool finished = Left == 0 && deck.Empty;
        heading.Text = finished ? "本房间已搜完" : "选择探索策略";
        done.Visible = finished;
        leaveBtn.Text = deck.Blocked ? "敌人阻拦" : "离开区域";
        desLabel.Text = finished ? FinishedTip : deck.Waiting.Any(c => c.Enemy)
            ? "附近还有敌人，清除全部敌人后才能撤离。" : currentRoom.Des;
        roomHeader.ResetDescription();
        RefreshNoise();
        RefreshRoomProgress();
        RefreshNumbers();
    }

    public void ReturnFromSearch()
    {
        var gm = GameManager.Instance;
        if (eventSlot >= 0)
        {
            var card = deck.Slots[eventSlot];
            if (card.Kind == CardKind.Quest && gm.IsRoomSubTaskDone(currentRoom.ID, card.Id))
            {
                gm.RefreshDeck(currentRoom, eventSlot);
            }
        }
        eventSlot = -1;
        Show();
        SetSearchInProgress(false);
        RefreshAll();
    }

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

    private void SelectCard(int slot)
    {
        if (deck == null || searchInProgress || UIManager.Instance == null) return;
        var card = deck.Slots[slot];
        var gm = GameManager.Instance;
        var ui = UIManager.Instance;
        if (card.Enemy)
        {
            int pool = card.Kind == CardKind.Elite ? currentRoom.BossPool : currentRoom.EnemyPool;
            SetSearchInProgress(true);
            if (ui.OpenBattleFromPool(pool, () =>
            {
                if (card.Kind == CardKind.Elite) deck.EliteDefeated = true;
                gm.RefreshDeck(currentRoom, slot);
                ReturnFromSearch();
            }, Defeat))
                Hide();
            else
            {
                SetSearchInProgress(false);
                ui.ShowCommonTips2("无法开始战斗，请检查敌人配置。");
            }
            return;
        }
        if (card.Kind == CardKind.Bag)
        {
            if (!ConfigManager.Instance.itemPoolDic.TryGetValue(RewardPool, out var pool) ||
                pool.Item == null || pool.Item.Count == 0) { ui.ShowCommonTips2("奖励池为空"); return; }
            if (!gm.AddBagItem(Tools.GetRandomNumber(pool.Item), 1))
            {
                ui.ShowCommonTips2("背包已满，请先整理背包。");
                return;
            }
            gm.RefreshDeck(currentRoom, slot);
            RefreshAll();
            return;
        }
        if (card.Kind == CardKind.Quest)
        {
            if (Left <= 0) return;
            eventSlot = slot;
            ContinueSearch(0, card.Id);
            return;
        }
        if (!deck.CanSearch(Left) || !PlayerManager.Instance.CostExploreStamina(card.Cost)) return;
        gm.CostRoomExploreNum(currentRoom.ID);
        int addNoise = deck.Noise(card);
        int targetNoise = gm.exploreNoise + addNoise;
        gm.exploreNoise = targetNoise % 100;
        bool quick = card.Kind == CardKind.Quick;
        bool miss = quick && deck.Miss(GD.RandRange(0, 99));
        gm.RefreshDeck(currentRoom, slot, targetNoise >= 100, true);
        PlaySearch(quick, () =>
        {
            Tween animation = AnimateSearchIcons(slot == 0, addNoise, targetNoise);
            roomHeader.AppendSearchGain(animation, Left, currentRoom.ExploreNum, targetNoise);
            animation.TweenCallback(Callable.From(() =>
            {
                if (miss)
                {
                    ReturnFromSearch();
                    ui.ShowCommonTips2("翻找了一圈，没找到有用的东西。");
                }
                else ContinueSearch(quick ? 1 : 2, 0);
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

    private Tween AnimateSearchIcons(bool leftSlot, int addNoise, int targetNoise)
    {
        Tween animation = CreateTween().SetParallel();
        Transform2D toStage = stage.GetGlobalTransformWithCanvas().AffineInverse();
        var card = leftSlot ? quickBtn : carefulBtn;
        Marker2D route = card.origin;
        var (progressTexture, progressEnd) = roomHeader.GetProgressIconTarget();
        Vector2 progressStart = toStage * route.GetGlobalTransformWithCanvas().Origin;
        AddFlyingIcon(animation, progressTexture, 68, progressStart, toStage * progressEnd, 0);

        Label noiseSource = card.noise;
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
        SetSearchInProgress(true);
        RefreshNumbers();
        RefreshNoise();
        RefreshRoomProgress();

        // 五、探索详情界面：抽事件、逐字打描述、发奖励、生成选项
        // 本界面不销毁，事件链走完删掉详情界面后直接露出来并 RefreshAll
        var ui = UIManager.Instance.CreateUI(ExploreChoosePath);
        if (ui is ExploreChooseUI choose) choose.Init(type, this, forcedSubTask);
        else ReturnFromSearch();
    }

    // 测试阶段保留存档和未击败的敌人，仅退出房间。
    internal void Defeat()
    {
        ReturnFromSearch();
        BackToRoomChoose();
    }

    private void OnLeaveClicked()
    {
        if (searchInProgress || deck == null) return;
        if (deck.Blocked)
        {
            UIManager.Instance.ShowCommonTips2("击败所有敌人后才能撤离。");
            return;
        }
        var gm = GameManager.Instance;
        if (Left == 0 && deck.Empty && gm.GetBuildingExploreProgress(gm.currentBuildingID) == 100)
            PlayerManager.Instance.FillExplorationArmor();
        BackToRoomChoose();
    }

    private void BackToRoomChoose()
    {
        var gm = GameManager.Instance;
        if (gm == null || searchInProgress) return;

        gm.exploreState = 1;
        if (UIManager.Instance.CreateUI(RoomChoosePath) is RoomChooseUI rooms)
        {
            searchInProgress = true;
            rooms.ReturnFromRoom(this);
        }
    }

}
