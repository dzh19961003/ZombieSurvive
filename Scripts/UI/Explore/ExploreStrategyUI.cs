using System;
using System.Collections.Generic;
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
    private const double SearchPlaybackSeconds = 2.0;
    private const double IconAppearDuration = 0.09;
    private const double IconFlightDuration = 0.32;
    private const double NoiseIconStagger = 0.03;
    private const double CardDissolveSeconds = 0.48;
    private const double CardRevealSeconds = 0.72;
    private const double CardRevealStagger = 0.07;

    private Room currentRoom;
    private RoomDeck deck;
    private readonly RandomNumberGenerator iconRandom = new();
    private readonly HashSet<CardKind> shownCardKinds = new();
    private bool searchInProgress;
    private Control searchPlayback;
    private AnimatedSprite2D searchSprite;
    private ProgressBar searchProgress;
    private AudioStreamPlayer quickSearchSound;
    private AudioStreamPlayer carefulSearchSound;
    private AudioStreamPlayer zombieAppearSound;
    private AudioStreamPlayer bagAppearSound;
    private int eventSlot = -1;
    private int Left => GameManager.Instance.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);

    public override void _Ready()
    {
        searchPlayback = GetNode<Control>("SearchPlayback");
        searchSprite = searchPlayback.GetNode<AnimatedSprite2D>("Panel/Animation");
        searchProgress = searchPlayback.GetNode<ProgressBar>("Panel/Progress");
        quickSearchSound = searchPlayback.GetNode<AudioStreamPlayer>("QuickSound");
        carefulSearchSound = searchPlayback.GetNode<AudioStreamPlayer>("CarefulSound");
        zombieAppearSound = GetNode<AudioStreamPlayer>("ZombieAppearSound");
        bagAppearSound = GetNode<AudioStreamPlayer>("BagAppearSound");
        quickBtn.action.Pressed += () => SelectCard(0);
        carefulBtn.action.Pressed += () => SelectCard(1);
        leaveBtn.Pressed += OnLeaveClicked;
        if (GameManager.Instance == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            quickBtn.Display(new(CardKind.Quick), 1, previewFinished, previewNoStamina, previewFinished ? 0 : 8);
            carefulBtn.Display(new(CardKind.Careful), 2, previewFinished, previewNoStamina, previewFinished ? 0 : 8);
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
        quickBtn.SetDissolve(1f);
        carefulBtn.SetDissolve(1f);
    }

    private void RefreshCards()
    {
        if (deck == null || searchInProgress || !IsVisibleInTree()) return;
        for (int i = 0; i < 2; i++)
        {
            var card = deck.Slots[i];
            var button = i == 0 ? quickBtn : carefulBtn;
            button.Display(card, deck.Noise(card), card.Search && !deck.CanSearch(Left),
                card.Search && !PlayerManager.Instance.CanAffordExploreStamina(card.Cost), Left);
            if (!deck.ConsumeCardAppearance(i)) continue;
            if (card.Kind == CardKind.Zombie) zombieAppearSound.Play();
            else if (card.Kind == CardKind.Bag) bagAppearSound.Play();
        }
    }

    public void RefreshAll()
    {
        bool finished = Left == 0 && deck.Empty;
        heading.Text = finished ? "本房间已搜完" : "选择探索策略";
        done.Visible = finished;
        leaveBtn.Text = deck.Blocked ? "敌人阻拦" : "离开区域";
        desLabel.Text = finished ? FinishedTip : deck.Waiting.Any(c => c.BlocksRetreat)
            ? "附近还有敌人，清除全部敌人后才能撤离。" : currentRoom.Des;
        roomHeader.ResetDescription();
        RefreshNoise();
        RefreshRoomProgress();
        RefreshNumbers();
    }

    public void ReturnFromSearch() => RestoreStrategy(revealCards: true);

    private void RestoreStrategy(bool revealCards)
    {
        var gm = GameManager.Instance;
        if (eventSlot >= 0)
        {
            var card = deck.Slots[eventSlot];
            if (card.Kind == CardKind.Quest && gm.IsRoomSubTaskDone(currentRoom.ID, card.Id))
            {
                gm.RefreshDeck(currentRoom, eventSlot, afterFlip: true);
            }
        }
        eventSlot = -1;
        Show();
        SetSearchInProgress(false);
        RefreshAll();
        if (revealCards)
            RevealCards();
    }

    internal void RevealCards()
    {
        var leftKind = deck.Slots[0].Kind;
        var rightKind = deck.Slots[1].Kind;
        bool revealLeft = !shownCardKinds.Contains(leftKind);
        bool revealRight = !shownCardKinds.Contains(rightKind);
        shownCardKinds.Add(leftKind);
        shownCardKinds.Add(rightKind);
        if (!revealLeft) quickBtn.SetDissolve(0f);
        if (!revealRight) carefulBtn.SetDissolve(0f);
        if (!revealLeft && !revealRight) return;

        SetSearchInProgress(true);
        var animation = CreateTween().SetParallel();
        if (revealLeft)
            AppendCardReveal(animation, quickBtn, 0);
        if (revealRight)
            AppendCardReveal(animation, carefulBtn, revealLeft ? CardRevealStagger : 0);
        animation.Chain().TweenCallback(Callable.From(() =>
        {
            SetSearchInProgress(false);
            RefreshCards();
        }));
    }

    private static void AppendCardReveal(Tween animation, ExploreStrategyButton card, double delay)
    {
        card.SetDissolve(1f);
        animation.TweenMethod(Callable.From<float>(card.SetDissolve), 1f, 0f, CardRevealSeconds)
            .SetDelay(delay);
    }

    private Tween DissolveCard(int slot)
    {
        SetSearchInProgress(true);
        var button = slot == 0 ? quickBtn : carefulBtn;
        var animation = CreateTween();
        animation.TweenMethod(Callable.From<float>(button.SetDissolve), 0f, 1f, CardDissolveSeconds);
        return animation;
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
            if (ui.OpenBattleFromPool(pool, this, bgImage.Texture, () =>
            {
                if (card.Kind == CardKind.Elite) deck.EliteDefeated = true;
                gm.RefreshDeck(currentRoom, slot, afterFlip: true);
                ReturnFromSearch();
            }, () =>
            {
                if (card.Wandering && deck.Slots[slot].Id <= 0)
                    gm.RefreshDeck(currentRoom, -1);
                Defeat();
            }, warningDelay: CardDissolveSeconds))
            {
                gm.RecordExplorationCardFlip();
                DissolveCard(slot);
                bool expired = deck.AdvanceWandering();
                if (expired && !card.Wandering)
                    gm.RefreshDeck(currentRoom, -1);
            }
            else
            {
                SetSearchInProgress(false);
                ui.ShowCommonTips2("无法开始战斗，请检查敌人配置。");
            }
            return;
        }
        if (card.Kind is CardKind.Bag or CardKind.SafeHouse)
        {
            int rewardItem = 0;
            if (card.Kind == CardKind.Bag)
            {
                if (!ConfigManager.Instance.itemPoolDic.TryGetValue(RewardPool, out var pool) ||
                    pool.Item == null || pool.Item.Count == 0)
                {
                    ui.ShowCommonTips2("奖励池为空");
                    return;
                }
                rewardItem = Tools.GetRandomNumber(pool.Item);
            }

            var animation = DissolveCard(slot);
            if (card.Kind == CardKind.Bag)
                gm.CollectExplorationLoot(rewardItem, 1);
            else
                PlayerManager.Instance.RestInSafeHouse();
            gm.RecordExplorationCardFlip();
            deck.AdvanceWandering();
            gm.RefreshDeck(currentRoom, slot, afterFlip: true);
            animation.TweenCallback(Callable.From(() =>
            {
                SetSearchInProgress(false);
                RefreshAll();
                RevealCards();
            }));
            return;
        }
        if (card.Kind == CardKind.Quest)
        {
            if (Left <= 0) return;
            gm.RecordExplorationCardFlip();
            if (deck.AdvanceWandering())
                gm.RefreshDeck(currentRoom, -1);
            eventSlot = slot;
            DissolveCard(slot).TweenCallback(Callable.From(() => ContinueSearch(0, card.Id)));
            return;
        }
        if (!deck.CanSearch(Left) || !PlayerManager.Instance.CostExploreStamina(card.Cost)) return;
        gm.RecordExplorationCardFlip();
        gm.CostRoomExploreNum(currentRoom.ID);
        float targetNoise = gm.ChangeExplorationNoise(deck.Noise(card));
        bool quick = card.Kind == CardKind.Quick;
        bool miss = quick && deck.Miss(GD.RandRange(0, 99));
        deck.AdvanceWandering();
        gm.RefreshDeck(currentRoom, slot, targetNoise >= Consts.ExploreNoiseCapacity, search: true, afterFlip: true);
        var searchAnimation = DissolveCard(slot).SetParallel();
        AppendSearchIcons(searchAnimation, slot == 0, targetNoise);
        roomHeader.AppendSearchGain(searchAnimation, Left, currentRoom.ExploreNum, targetNoise,
            IconFlightDuration, CardDissolveSeconds - IconFlightDuration);
        searchAnimation.Chain().TweenCallback(Callable.From(() => PlaySearch(quick, FinishSearch)));
        RefreshNumbers();

        void FinishSearch()
        {
            if (miss)
            {
                ReturnFromSearch();
                ui.ShowCommonTips2("翻找了一圈，没找到有用的东西。");
            }
            else ContinueSearch(quick ? 1 : 2, 0);
        }
    }

    private void PlaySearch(bool quick, Action onComplete)
    {
        searchProgress.Value = 0;
        searchPlayback.Show();
        searchSprite.Play(quick ? "quick" : "careful");
        var sound = quick ? quickSearchSound : carefulSearchSound;
        sound.Play();

        var playback = CreateTween();
        playback.TweenProperty(searchProgress, "value", searchProgress.MaxValue, SearchPlaybackSeconds);
        playback.TweenCallback(Callable.From(() =>
        {
            searchPlayback.Hide();
            searchSprite.Stop();
            sound.Stop();
            onComplete();
        }));
    }

    private void SetSearchInProgress(bool active)
    {
        searchInProgress = active;
        stage.MouseBehaviorRecursive = active ? MouseBehaviorRecursiveEnum.Disabled : MouseBehaviorRecursiveEnum.Inherited;
        stage.FocusBehaviorRecursive = active ? FocusBehaviorRecursiveEnum.Disabled : FocusBehaviorRecursiveEnum.Inherited;
    }

    private void AppendSearchIcons(Tween animation, bool leftSlot, float targetNoise)
    {
        Transform2D toStage = stage.GetGlobalTransformWithCanvas().AffineInverse();
        var card = leftSlot ? quickBtn : carefulBtn;
        Marker2D route = card.origin;
        var (progressTexture, progressEnd) = roomHeader.GetProgressIconTarget();
        Vector2 progressStart = toStage * route.GetGlobalTransformWithCanvas().Origin;
        AddFlyingIcon(animation, progressTexture, 68, progressStart, toStage * progressEnd, 0);

        var (noiseTexture, noiseEnd) = roomHeader.GetNoiseIconTarget(targetNoise);
        for (int i = 0; i < card.NoiseMarkers.GetChildCount(); i++)
        {
            var marker = card.NoiseMarkers.GetChild<Control>(i);
            if (!marker.Visible) continue;
            Vector2 jitter = new(iconRandom.RandfRange(-8, 8), iconRandom.RandfRange(-12, 12));
            Vector2 start = toStage * (marker.GetGlobalTransformWithCanvas() * (marker.Size / 2 + jitter));
            float fraction = marker.CustomMinimumSize.X / ExploreStrategyButton.NoiseMarkerWidth;
            AddFlyingIcon(animation, noiseTexture, 44, start, toStage * noiseEnd, i * NoiseIconStagger, fraction);
        }

    }

    private void AddFlyingIcon(Tween animation, Texture2D texture, float width, Vector2 start, Vector2 end,
        double delay, float fraction = 1)
    {
        Vector2 scale = Vector2.One * (width / texture.GetWidth());
        var icon = new Sprite2D
        {
            Texture = texture,
            RegionEnabled = fraction < 1,
            RegionRect = new Rect2(0, 0, texture.GetWidth() * fraction, texture.GetHeight()),
            Position = start,
            Scale = scale,
            Modulate = new Color(1, 1, 1, 0),
        };
        stage.AddChild(icon);

        double arrival = delay + IconFlightDuration;
        animation.TweenProperty(icon, "modulate:a", 1f, IconAppearDuration).SetDelay(delay);
        animation.TweenProperty(icon, "position", end, IconFlightDuration).SetDelay(delay)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
        animation.TweenProperty(icon, "scale", scale * 0.55f, IconFlightDuration).SetDelay(delay);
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
        RestoreStrategy(revealCards: false);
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
