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
    private const string NoiseWarningPath = "res://UI/Explore/NoiseSpawnWarning.tscn";
    private const string FinishedTip = "这里已经没有什么可探索的了。";
    private const string WanderingDepartureTip = "游荡丧尸已离开";
    private const double CardDissolveSeconds = 0.48;
    private const double SearchGainSeconds = 0.32;
    private const double CardRevealStagger = 0.07;

    private Room currentRoom;
    private RoomDeck deck;
    private readonly bool[] presentedCards = new bool[2];
    private bool revealPending;
    private bool searchInProgress;
    private Control searchPlayback;
    private AnimatedSprite2D searchSprite;
    private ProgressBar searchProgress;
    private AudioStreamPlayer quickSearchSound;
    private AudioStreamPlayer carefulSearchSound;
    private int eventSlot = -1;
    internal bool AutoAdvance { get; set; }
    private int pendingEncounters;
    private int Left => GameManager.Instance.GetRoomExploreNum(currentRoom.ID, currentRoom.ExploreNum);

    // 等正在探索的牌结算后再补敌人，避免中途噪音生成的敌人被补牌覆盖。
    internal void AddCarefulNoise(int amount)
    {
        var game = GameManager.Instance;
        float noise = amount > 0 ? amount * WeatherEffects.SearchNoiseMultiplier(game.CurrentWeather, CardKind.Careful) : amount;
        if (game.ChangeExplorationNoise(noise) >= Consts.ExploreNoiseCapacity)
            pendingEncounters++;
    }

    internal void CompleteCarefulSearch()
    {
        if (eventSlot < 0) return;
        var gm = GameManager.Instance;
        gm.AdvanceRoomProgress(currentRoom);
        gm.RefreshDeck(currentRoom, eventSlot, pendingEncounters > 0, search: true, afterFlip: true);
        if (pendingEncounters > 0) pendingEncounters--;
        eventSlot = -1;
    }

    public override void _Ready()
    {
        SetProcess(false);
        searchPlayback = GetNode<Control>("SearchPlayback");
        searchSprite = searchPlayback.GetNode<AnimatedSprite2D>("Panel/Animation");
        searchProgress = searchPlayback.GetNode<ProgressBar>("Panel/Progress");
        quickSearchSound = searchPlayback.GetNode<AudioStreamPlayer>("QuickSound");
        carefulSearchSound = searchPlayback.GetNode<AudioStreamPlayer>("CarefulSound");
        quickBtn.action.Pressed += () => SelectCard(0);
        carefulBtn.action.Pressed += () => SelectCard(1);
        leaveBtn.Pressed += OnLeaveClicked;
        if (GameManager.Instance == null || PlayerManager.Instance == null || ConfigManager.Instance == null)
        {
            quickBtn.Display(new(CardKind.Quick), 1, previewFinished, previewNoStamina, previewFinished ? 0 : 8);
            carefulBtn.Display(new(CardKind.Careful), 2, previewFinished, previewNoStamina, previewFinished ? 0 : 8);
            if (previewFinished)
            {
                roomHeader.SetProgress(8, 8);
                desLabel.Text = FinishedTip;
                done.Visible = true;
            }
            else
            {
                roomHeader.SetProgress(0, 8);
                desLabel.Text = "选择你的行动";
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
        gm.WeatherChanged += RefreshCards;
        SetSearchInProgress(true);
        RefreshAll();
        quickBtn.SetDissolve(1f);
        carefulBtn.SetDissolve(1f);
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(GameManager.Instance))
            GameManager.Instance.WeatherChanged -= RefreshCards;
    }

    private void RefreshCards()
    {
        if (deck == null || searchInProgress || !IsVisibleInTree()) return;
        for (int slot = 0; slot < presentedCards.Length; slot++)
        {
            if (!NeedsCardReveal(slot))
                DisplayCard(slot);
        }
    }

    private ExploreStrategyButton GetCardButton(int slot) => slot == 0 ? quickBtn : carefulBtn;

    private bool NeedsCardReveal(int slot) =>
        !presentedCards[slot] || deck.HasPendingCardAppearance(slot) || deck.Slots[slot].NoiseWarningPending;

    private void DisplayCard(int slot)
    {
        var card = deck.Slots[slot];
        GetCardButton(slot).Display(card, deck.Noise(card, GameManager.Instance.CurrentWeather), card.Search && !deck.CanSearch(Left),
            card.Search && !PlayerManager.Instance.CanAffordExploreStamina(card.Cost), Left);
    }

    private AudioStreamPlayer CardAppearanceSound(CardKind kind)
    {
        string sound = kind switch
        {
            CardKind.Zombie or CardKind.WanderingZombie => "ZombieAppearSound",
            CardKind.Elite => "BossAppearSound",
            CardKind.Bag => "BagAppearSound",
            CardKind.SafeHouse => "SafeHouseAppearSound",
            CardKind.Quest => "QuestAppearSound",
            _ => "SearchCardAppearSound"
        };
        return GetNode<AudioStreamPlayer>(sound);
    }

    internal void PlayEncounterSound(bool elite)
    {
        // 快速选牌时先收掉尚未播完的出场音，避免同一声吼叫叠播。
        var player = CardAppearanceSound(elite ? CardKind.Elite : CardKind.Zombie);
        player.Stop();
        player.Play();
    }

    public void RefreshAll()
    {
        bool finished = Left == 0 && deck.Empty;
        heading.Text = finished ? "本房间已搜完" : "选择探索策略";
        done.Visible = finished;
        leaveBtn.Text = deck.Blocked ? "敌人阻拦" : "离开区域";
        desLabel.Text = finished ? FinishedTip : deck.Waiting.Any(c => c.BlocksRetreat)
            ? "附近还有敌人，清除全部敌人后才能撤离。" : "选择你的行动";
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
        while (pendingEncounters > 0)
        {
            gm.RefreshDeck(currentRoom, -1, noisy: true);
            pendingEncounters--;
        }
        Show();
        if (revealCards)
            RevealCards();
        else
            SetSearchInProgress(false);
        RefreshAll();
    }

    internal void RevealCards()
    {
        if (deck == null || revealPending || IsQueuedForDeletion()) return;
        SetSearchInProgress(true);
        for (int slot = 0; slot < presentedCards.Length; slot++)
        {
            if (NeedsCardReveal(slot))
                GetCardButton(slot).SetDissolve(1f);
        }
        revealPending = true;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!revealPending || !IsVisibleInTree() || IsQueuedForDeletion() ||
            searchPlayback.Visible || UIManager.Instance?.HasExplorationPresentation(this) == true)
            return;

        if (deck.ConsumeWanderingDeparture() && UIManager.Instance is { } ui)
        {
            ui.ShowCommonTips2(WanderingDepartureTip, allowClickThrough: true);
            return;
        }

        SetProcess(false);
        RevealNextCard();
    }

    private void RevealNextCard()
    {
        if (IsQueuedForDeletion()) return;
        int slot = Enumerable.Range(0, presentedCards.Length)
            .Where(index => deck.Slots[index].NoiseWarningPending)
            .OrderBy(index => deck.Slots[index].Priority)
            .FirstOrDefault(-1);
        if (slot < 0)
        {
            RevealHand();
            return;
        }

        var warning = GD.Load<PackedScene>(NoiseWarningPath).Instantiate<NoiseSpawnWarning>();
        AddChild(warning);
        warning.Play(deck.Slots[slot].Kind, () =>
        {
            deck.Slots[slot] = deck.Slots[slot] with { NoiseWarningPending = false };
            PopCard(slot, 0).TweenCallback(Callable.From(RevealNextCard));
        });
    }

    private void RevealHand()
    {
        bool revealLeft = NeedsCardReveal(0);
        bool revealRight = NeedsCardReveal(1);
        if (!revealLeft && !revealRight)
        {
            FinishReveal();
            return;
        }

        var lastReveal = revealLeft ? PopCard(0, 0) : null;
        if (revealRight)
            lastReveal = PopCard(1, revealLeft ? CardRevealStagger : 0);
        lastReveal.TweenCallback(Callable.From(FinishReveal));
    }

    private void FinishReveal()
    {
        revealPending = false;
        SetSearchInProgress(false);
        RefreshCards();
    }

    private Tween PopCard(int slot, double delay)
    {
        var card = GetCardButton(slot);
        var animation = card.CreateTween().SetIgnoreTimeScale(true);
        if (delay > 0)
            animation.TweenInterval(delay);
        animation.TweenCallback(Callable.From(() =>
        {
            DisplayCard(slot);
            deck.MarkCardPresented(slot);
            presentedCards[slot] = true;
            card.SetDissolve(0f);
            CardAppearanceSound(deck.Slots[slot].Kind).Play();
        }));
        PopupEffect.AppendScale(animation, card);
        return animation;
    }

    private Tween DissolveCard(int slot)
    {
        SetSearchInProgress(true);
        presentedCards[slot] = false;
        var button = GetCardButton(slot);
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
        var gm = GameManager.Instance;
        roomHeader.SetProgress(gm.GetRoomProgress(currentRoom), currentRoom.ExploreNum, gm.HasUndefeatedRoomElite(currentRoom));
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
                if (deck.Slots.Any(held => held.Wandering && held.Id <= 0))
                    gm.RefreshDeck(currentRoom, -1);
                Defeat();
            }, warningDelay: CardDissolveSeconds, elite: card.Kind == CardKind.Elite))
            {
                gm.RecordExplorationCardFlip();
                DissolveCard(slot);
                // 战斗结束再补牌，排队的高级牌才能保留到这次战斗结算之后。
                deck.AdvanceWandering();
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
                rewardItem = gm.Rolls.BackpackLoot();
                if (rewardItem == 0)
                {
                    ui.ShowCommonTips2("奖励池为空");
                    return;
                }
            }

            var animation = DissolveCard(slot);
            gm.RecordExplorationCardFlip();
            deck.AdvanceWandering();
            gm.RefreshDeck(currentRoom, slot, afterFlip: true);
            void FinishCard()
            {
                if (rewardItem != 0)
                    gm.CollectExplorationLoot(rewardItem, 1, luckyBag: true);
                RevealCards();
                RefreshAll();
            }
            animation.TweenCallback(Callable.From(() =>
            {
                if (card.Kind == CardKind.SafeHouse)
                {
                    var rest = new SafeHouseRest();
                    AddChild(rest);
                    rest.Play(FinishCard);
                    return;
                }
                var reveal = new LuckyBagReveal();
                AddChild(reveal);
                reveal.Play(rewardItem, FinishCard);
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
            DissolveCard(slot).TweenCallback(Callable.From(() => OpenEvent(card.Id)));
            return;
        }
        if (!deck.CanSearch(Left)) return;
        bool quick = card.Kind == CardKind.Quick;
        int stars = ConfigManager.Instance.buildingDic[gm.currentBuildingID].Stars;
        if (quick && !gm.Rolls.CanSearchQuickly(stars))
        {
            ui.ShowCommonTips2("快速搜索配置不完整，请检查建筑星级和物品池。");
            return;
        }
        if (!quick && !gm.Rolls.CanSearchCarefully(currentRoom))
        {
            ui.ShowCommonTips2("这里暂时没有可用的探索事件。");
            return;
        }
        var costs = quick ? null : new EventRewards();
        bool paid = false;
        ui.WithEventRewards(costs, () => paid = PlayerManager.Instance.CostExploreStamina(card.Cost));
        if (!paid) return;
        var dissolve = DissolveCard(slot);
        gm.RecordExplorationCardFlip();
        if (quick) gm.AdvanceRoomProgress(currentRoom);
        float targetNoise = 0;
        ui.WithEventRewards(costs, () => targetNoise = gm.ChangeExplorationNoise(deck.Noise(card, gm.CurrentWeather)));
        bool miss = quick && deck.Miss(GD.RandRange(0, 99));
        deck.AdvanceWandering();
        if (quick)
            gm.RefreshDeck(currentRoom, slot, targetNoise >= Consts.ExploreNoiseCapacity, search: true, afterFlip: true);
        else
        {
            eventSlot = slot;
            pendingEncounters = targetNoise >= Consts.ExploreNoiseCapacity ? 1 : 0;
        }
        RefreshNumbers();
        roomHeader.AppendSearchGain(dissolve, gm.GetRoomProgress(currentRoom), currentRoom.ExploreNum,
            gm.HasUndefeatedRoomElite(currentRoom), targetNoise, SearchGainSeconds);
        PlaySearch(quick, FinishSearch);

        void FinishSearch()
        {
            if (!quick)
            {
                OpenEvent(costs: costs);
                return;
            }

            if (!miss)
            {
                var (itemId, count) = gm.Rolls.QuickLoot(currentRoom, stars);
                gm.CollectExplorationLoot(itemId, count);
                ReturnFromSearch();
                return;
            }
            string message = "翻找了一圈，没找到有用的东西。";
            if (deck.ConsumeWanderingDeparture())
                message = $"{WanderingDepartureTip}\n{message}";
            ReturnFromSearch();
            ui.ShowCommonTips2(message, allowClickThrough: true);
        }
    }

    private void PlaySearch(bool quick, Action onComplete)
    {
        searchProgress.Value = 0;
        searchPlayback.Modulate = new Color(1f, 1f, 1f, 0f);
        searchPlayback.Show();
        double duration = quick ? Consts.QuickSearchSeconds : Consts.CarefulSearchSeconds;
        // 两段原动画都是 2 秒，调整播放倍率让快速搜索也能播完全部八帧。
        searchSprite.Play(quick ? "quick" : "careful", (float)(2.0 / duration));
        var sound = quick ? quickSearchSound : carefulSearchSound;
        sound.Play();

        var playback = CreateTween();
        playback.TweenProperty(searchProgress, "value", searchProgress.MaxValue, duration);
        playback.Parallel().TweenProperty(searchPlayback, "modulate:a", 1f, CardDissolveSeconds);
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

    private void OpenEvent(int forcedSubTask = 0, EventRewards costs = null)
    {
        SetSearchInProgress(true);
        RefreshNumbers();
        RefreshNoise();
        RefreshRoomProgress();

        // 五、探索详情界面：抽事件、逐字打描述、发奖励、生成选项
        // 本界面不销毁，事件链走完删掉详情界面后直接露出来并 RefreshAll
        var ui = UIManager.Instance.CreateUI(ExploreChoosePath);
        if (ui is ExploreChooseUI choose) choose.Init(this, forcedSubTask, costs);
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
