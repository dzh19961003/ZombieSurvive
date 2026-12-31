using System;
using Godot;
using Godot.Collections;
using MyProject;
using System.Linq;
using System.Text.Json;
using DeckMap = System.Collections.Generic.Dictionary<int, RoomDeck>;
using CarefulHistory = System.Collections.Generic.Dictionary<int, System.Collections.Generic.HashSet<int>>;

public partial class GameManager : Node2D,ISaveable
{
    /*当前探索环节
    选择房间 = 1,
    选择事件 = 2，
    探索完毕 = 3 */
    public int exploreState = 1;

    //当前建筑ID
    public int currentBuildingID = 1;

    //当前事件ID
    public int currentEventID = 1;

    //当前探索层级，与房间所在层级相同
    public int exploreLayer = 1;

    //当前房间ID
    public int roomID=1;

    //已完成的支线
    public Array<int> finishedEvent = new Array<int>();

    //各建筑探索进度
    public Dictionary<int, int> exploreProgress = new Dictionary<int, int>();

    // 当前剧本ID（游戏开始前随机 1~4，随存档保存/读取）
    public int currentScriptID = 0;

    // 保留旧版关键支线的存档字段，普通支线跟随房间卡牌保存。
    private readonly Dictionary<int, Array<int>> completedKeySubTasks = new();

    // 建筑探索噪音，以格为单位。
    public float exploreNoise;

    // 返回回卷前的噪音，探索卡与事件据此判断是否触发遭遇。
    internal float ChangeExplorationNoise(float amount)
    {
        float before = exploreNoise;
        float target = Mathf.Max(0f, before + amount);
        exploreNoise = target % Consts.ExploreNoiseCapacity;
        UIManager.Instance?.ShowStatusChange(ExplorationNoticeKind.Noise, target - before);
        return target;
    }

    internal void ApplyEventNoise(Room room, float amount)
    {
        if (ChangeExplorationNoise(amount) < Consts.ExploreNoiseCapacity) return;
        if (FindDeck(room.ID) == null) EnterDeck(room);
        RefreshDeck(room, -1, noisy: true);
    }
    private DeckMap decks = new();
    // 按房间保存本轮已经出现的仔细探索主题，跨天和重进建筑时保留。
    private CarefulHistory seenCarefulThemes = new();

    internal int DrawCarefulEvent(Room room)
    {
        seenCarefulThemes.TryGetValue(room.ID, out var seen);
        seen ??= new();
        int entryId = Rolls.DrawCarefulEvent(room, seen);
        if (entryId != 0) seenCarefulThemes[room.ID] = seen;
        return entryId;
    }

    internal int SafeHouseChance { get; private set; }

    private string runId = Guid.NewGuid().ToString("N");
    // 按局记录实际获得的物品。开局预置库存、换装和仓库转移不算获得。
    private readonly System.Collections.Generic.HashSet<int> obtainedItemIds = new();
    internal bool RecordPickup(int itemId) => obtainedItemIds.Add(itemId);

    private void ResetPickups()
    {
        obtainedItemIds.Clear();
        UIManager.Instance?.ResetPickupNotices();
    }
    internal string SummaryKey => $"{runId}-{dayCount}";
    internal int RadioPlaylistSeed => Guid.TryParse(runId, out var id) ? id.GetHashCode() : currentScriptID;
    internal DailyResults Today { get; private set; } = new();
    internal RadioChannel SelectedRadioChannel { get; private set; }
    internal bool RadioOverridesDayMusic { get; private set; }
    internal int RadioLastOpenedDay { get; set; }

    internal void SelectRadioChannel(RadioChannel channel)
    {
        SelectedRadioChannel = channel;
        // 当天切回广播后，拨到“关闭”即可恢复背景乐。
        if (channel != RadioChannel.Broadcast)
            RadioOverridesDayMusic = channel == RadioChannel.Music;
    }

    private void ResetRadioForMorning()
    {
        SelectedRadioChannel = RadioChannel.Broadcast;
        RadioOverridesDayMusic = false;
    }

    private int _lastClosedDiaryDay;
    private int _lastDefendedDay;
    internal int MorningBreachEnemy => currentTimePeriod == 0 && _lastDefendedDay != dayCount
        && Consts.ZombieBreachDays.TryGetValue(dayCount, out int enemyId) ? enemyId : 0;

    internal void MarkBaseDefended()
    {
        _lastDefendedDay = dayCount;
        // 胜利后更新早晨存档，保留战斗消耗，继续游戏时不重复破门。
        SaveManager.Instance.Save();
    }
    internal bool HasClosedCurrentDiary => _lastClosedDiaryDay == dayCount;
    internal event Action<int> DiaryClosed;

    internal void MarkCurrentDiaryClosed(string entryKey)
    {
        if (entryKey == SummaryKey)
        {
            _lastClosedDiaryDay = dayCount;
            DiaryClosed?.Invoke(dayCount);
        }
    }

    internal void BeginBuildingExploration()
    {
        SafeHouseChance = 0;
        Today.Buildings.TryGetValue(currentBuildingID, out int visits);
        Today.Buildings[currentBuildingID] = visits + 1;
    }

    internal void RecordExplorationCardFlip()
    {
        Today.Flips++;
        SafeHouseChance = Mathf.Min(100, SafeHouseChance + Consts.SafeHouseChancePerFlip);
    }

    internal void RecordExplorationVictory(bool elite)
    {
        if (elite) Today.Elites++;
        else Today.Zombies++;
    }

    internal RoomDeck FindDeck(int id) => decks.TryGetValue(id, out var deck) ? deck : null;

    internal bool HasUndefeatedRoomElite(Room room) =>
        room.BossPool > 0 && FindDeck(room.ID)?.EliteDefeated != true && UIManager.HasBattleEnemies(room.BossPool);

    internal RoomDeck EnterDeck(Room room)
    {
        if (!decks.TryGetValue(room.ID, out var deck))
        {
            bool firstRoom = decks.Count == 0;
            decks[room.ID] = deck = new RoomDeck();
            if (firstRoom)
            {
                // 首次进房固定给出两种搜索选择，翻牌后再按普通规则发牌。
                deck.Slots[0] = new(CardKind.Quick);
                deck.Slots[1] = new(CardKind.Careful);
                return deck;
            }
            deck.Slots[1] = RoomDeck.Ordinary(GD.RandRange(0, 99));
        }
        RefreshDeck(room, -1);
        return deck;
    }

    internal void RefreshDeck(Room room, int slot, bool noisy = false, bool search = false, bool afterFlip = false)
    {
        var deck = decks[room.ID];
        int left = GetRoomExploreNum(room.ID, room.ExploreNum);
        var due = new System.Collections.Generic.List<int>();
        var pending = new System.Collections.Generic.List<(int id, int threshold)>();
        for (int i = 0; i < (room.SubTask?.Count ?? 0); i++)
        {
            int id = room.SubTask[i];
            if (!ConfigManager.Instance.exploreEventDic.ContainsKey(id) ||
                IsRoomSubTaskDone(room.ID, id)) continue;
            int threshold = i < (room.TriggerProgress?.Count ?? 0) ? room.TriggerProgress[i] : 0;
            if (threshold > 0 || IsKeySubTask(id)) pending.Add((id, threshold));
        }
        foreach (var task in pending)
        {
            if (left > 0 && (left <= pending.Count || task.threshold > 0 &&
                (room.ExploreNum - left) * 100 >= room.ExploreNum * task.threshold))
                due.Add(task.id);
        }
        bool elite = left == 0 && HasUndefeatedRoomElite(room);
        bool canSpawnEnemy = (noisy || search && left > 0) && room.EnemyPool > 0 &&
            UIManager.HasBattleEnemies(room.EnemyPool);
        bool zombie = noisy && canSpawnEnemy;
        bool bag = search && Rolls.HasBackpack && GD.RandRange(0, 99) < Consts.GoldenBackpackChance;
        int roll = GD.RandRange(0, 99);
        bool wandering = search && left > 0 && canSpawnEnemy && deck.CanSpawnWandering
            && GD.RandRange(0, 99) < Consts.WanderingZombieChance;
        int expirationRoll = deck.Slots.Any(card => card.Wandering && card.Id <= 0) ? GD.RandRange(0, 99) : 0;
        bool safeHouse = slot >= 0 && afterFlip && SafeHouseChance > 0 &&
            !deck.Waiting.Any(card => card.Kind == CardKind.SafeHouse) &&
            GD.RandRange(0, 99) < SafeHouseChance;
        if (deck.Deal(slot, left, due, elite, zombie, bag, roll, wandering, expirationRoll, safeHouse))
            SafeHouseChance = 0;
    }

    //局内探索背包物品（不接入存档，只在一次外出探索中使用）
    //key=物品ID，value=数量；一格放一种，数量不限
    public Dictionary<int, int> BagItemDic = new Dictionary<int, int>();
    public event Action BagItemsChanged;

    //各房间剩余可探索次数（key=房间ID），接入存档
    //房间第一次被读到时会初始化成 room 表里的 exploreNum
    public Dictionary<int, int> roomExploreNum = new Dictionary<int, int>();

    internal ExploreRolls Rolls { get; private set; }

    //怪物ID
    public int enemyID=0;
    public static GameManager Instance { get; private set; }
    public BattleSession ExplorationBattle { get; private set; }

    public void BeginExplorationBattleSession()
    {
        if (ExplorationBattle != null)
            return;

        var player = PlayerManager.Instance;
        ExplorationBattle = new BattleSession(player);
        player.FillExplorationArmor();
    }

    public void EndExplorationBattleSession()
    {
        ExplorationBattle = null;
        SafeHouseChance = 0;
        UIManager.Instance?.SetInsideExplorationBuilding(false);
        exploreNoise = 0;
    }

    #region 存档相关
    // 保存剧本、天数、房间剩余次数、卡牌队列和支线进度。
    public string SaveKey => GetPath();

    public Dictionary GetSaveData()
    {
        // Json.Stringify 只认 Godot 的 Dictionary，所以把 int 型的 key 转成字符串再存
        var roomSave = new Godot.Collections.Dictionary();
        foreach (var kv in roomExploreNum)
        {
            roomSave[kv.Key.ToString()] = kv.Value;
        }
        var keyTaskSave = new Godot.Collections.Dictionary();
        foreach (var kv in completedKeySubTasks)
            keyTaskSave[kv.Key.ToString()] = kv.Value;

        return new Dictionary
        {
            { "dayCount", dayCount },
            { "lastDefendedDay", _lastDefendedDay },
            { "runId", runId },
            { "obtainedItemIds", new Godot.Collections.Array<int>(obtainedItemIds) },
            { "currentScriptID", currentScriptID },
            { "radioChannel", (int)SelectedRadioChannel },
            { "radioOverridesDayMusic", RadioOverridesDayMusic },
            { "radioLastOpenedDay", RadioLastOpenedDay },
            { "isRainyDay", IsRainyDay },
            { "isThunderstorm", IsThunderstorm },
            { "consecutiveSunnyDays", consecutiveSunnyDays },
            { "rainsSinceThunderstorm", rainsSinceThunderstorm },
            { "roomExploreNum", roomSave },
            { "roomDecks", JsonSerializer.Serialize(decks) },
            { "seenCarefulThemes", JsonSerializer.Serialize(seenCarefulThemes) },
            { "completedKeySubTasks", keyTaskSave }
        };
    }

    public void LoadSaveData(Dictionary data)
    {
        ResetPickups();
        if (data.TryGetValue("obtainedItemIds", out var savedIds))
            foreach (var id in savedIds.AsGodotArray())
                obtainedItemIds.Add(id.AsInt32());
        _lastClosedDiaryDay = 0;
        dayCount = data.ContainsKey("dayCount") ? (int)data["dayCount"] : 1;
        _lastDefendedDay = data.TryGetValue("lastDefendedDay", out var defended) ? defended.AsInt32() : 0;
        currentScriptID = data.ContainsKey("currentScriptID") ? (int)data["currentScriptID"] : 0;
        runId = data.TryGetValue("runId", out var savedRun) ? savedRun.AsString() : $"legacy-{currentScriptID}";
        RadioOverridesDayMusic = data.TryGetValue("radioOverridesDayMusic", out var radioOverride)
            && radioOverride.AsBool();
        SelectRadioChannel(data.TryGetValue("radioChannel", out var savedChannel)
            && Enum.IsDefined(typeof(RadioChannel), savedChannel.AsInt32())
            ? (RadioChannel)savedChannel.AsInt32() : RadioChannel.Broadcast);
        RadioLastOpenedDay = data.TryGetValue("radioLastOpenedDay", out var lastOpenedDay)
            ? lastOpenedDay.AsInt32() : 0;
        consecutiveSunnyDays = 0;
        rainsSinceThunderstorm = 0;
        if (!IsGuaranteedSunnyDay && !data.ContainsKey("isRainyDay"))
            RollDailyWeather();
        else
        {
            DailyWeather = IsGuaranteedSunnyDay || !data["isRainyDay"].AsBool() ? Weather.Sunny
                : data.TryGetValue("isThunderstorm", out var storm) && storm.AsBool() ? Weather.Thunderstorm : Weather.Rain;
            // 旧存档只知道当天的天气，开局固定晴天也可以直接恢复。
            consecutiveSunnyDays = data.TryGetValue("consecutiveSunnyDays", out var sunnyDays)
                ? Mathf.Clamp(sunnyDays.AsInt32(), 0, SunnyDaysBeforeRain)
                : IsGuaranteedSunnyDay ? dayCount : DailyWeather == Weather.Sunny ? 1 : 0;
            rainsSinceThunderstorm = data.TryGetValue("rainsSinceThunderstorm", out var rains)
                ? Mathf.Clamp(rains.AsInt32(), 0, RainsBeforeThunderstorm)
                : DailyWeather == Weather.Rain ? 1 : 0;
        }
        Today = new();

        seenCarefulThemes = data.TryGetValue("seenCarefulThemes", out Variant history)
            ? JsonSerializer.Deserialize<CarefulHistory>(history.AsString()) ?? new()
            : new();
        decks = data.TryGetValue("roomDecks", out Variant hands)
            ? JsonSerializer.Deserialize<DeckMap>(hands.AsString()) ?? new()
            : new();
        foreach (var deck in decks.Values)
        {
            // 旧档没有历史计数，但已经在场的游荡丧尸至少出现过一次。
            if (deck.WanderingAppearances == 0 && deck.Slots.Any(card => card.Wandering))
                deck.WanderingAppearances = 1;
        }
        roomExploreNum.Clear();
        if (data.ContainsKey("roomExploreNum"))
        {
            var roomSave = data["roomExploreNum"].AsGodotDictionary();
            foreach (var key in roomSave.Keys)
            {
                roomExploreNum[int.Parse(key.ToString())] = (int)roomSave[key];
            }
        }
        completedKeySubTasks.Clear();
        bool hasKeyTaskSave = data.TryGetValue("completedKeySubTasks", out Variant savedKeyTasks);
        if (hasKeyTaskSave)
        {
            var keyTaskSave = savedKeyTasks.AsGodotDictionary();
            foreach (var key in keyTaskSave.Keys)
            {
                var done = new Array<int>();
                foreach (var id in keyTaskSave[key].AsGodotArray())
                    done.Add(id.AsInt32());
                completedKeySubTasks[int.Parse(key.ToString())] = done;
            }
        }

        // 旧档没有关键支线完成 ID。保留已经清空的房间，给尚未清空的房间补足预留次数。
        var rooms = ConfigManager.Instance?.roomDic;
        if (rooms == null) return;
        foreach (int id in roomExploreNum.Keys)
        {
            if (!rooms.TryGetValue(id, out Room room) || room.SubTask == null) continue;
            if (!hasKeyTaskSave && roomExploreNum[id] <= 0)
            {
                foreach (int subID in room.SubTask)
                    if (IsKeySubTask(subID)) MarkRoomSubTaskDone(id, subID);
            }
            roomExploreNum[id] = Mathf.Max(roomExploreNum[id], CountUnfinishedKeySubTasks(room));
        }
    }
    #endregion

    public override void _Ready()
	{
        if (Instance != null)
        {
            GD.PrintErr("[GameManager] 单例已存在，重复创建！");
            QueueFree();
            return;
        }
        Instance = this;
        Rolls = new ExploreRolls(ConfigManager.Instance, message => GD.PrintErr(message));

        this.AddToGroup("Save");
        if (GetNodeOrNull<TaskManager>("TaskManager") == null)
            AddChild(new TaskManager { Name = "TaskManager" });
        RollDailyWeather();
        RefreshHeroActivityForTime();
        CallDeferred(nameof(BindPlayerEvents));
    }

    private PlayerManager _boundPlayer;
    // GM 选项只在本次启动期间保留。正式版没有 GM 菜单。
    internal static bool FailureEnabled { get; private set; } = !OS.IsDebugBuild();
    internal bool RunFailed { get; private set; }

    // 饱食度存储下限为 0。只在确认睡觉时判断扣除后是否会低于 0。
    internal bool WouldStarveOnSleep =>
        FailureEnabled && PlayerManager.Instance.Hunger < PlayerManager.SleepHungerCost;

    internal void SetFailureEnabled(bool enabled)
    {
        FailureEnabled = enabled;
        CheckHealth();
    }

    // 角色初始化或读取存档完毕后才开始监听，避免主菜单和读档中间状态触发删档。
    private void BeginRun()
    {
        BindPlayerEvents();
        _boundPlayer.GetItem -= CheckHealth;
        _boundPlayer.GetItem += CheckHealth;
        CheckHealth();
    }

    private void CheckHealth()
    {
        if (_boundPlayer?.Hp <= 0) FailRun();
    }

    internal bool TryBeginSleep()
    {
        if (WouldStarveOnSleep) FailRun();
        return !RunFailed;
    }

    private void FailRun()
    {
        if (!FailureEnabled || RunFailed) return;

        RunFailed = true;
        UIManager.Instance.ShowRunFailure();
        SaveManager.Instance.DeleteSaveFile();
    }

    private void BindPlayerEvents()
    {
        var player = PlayerManager.Instance;
        if (player == null || player == _boundPlayer) return;
        if (IsInstanceValid(_boundPlayer))
            _boundPlayer.HungerChanged -= OnPlayerHungerChanged;
        _boundPlayer = player;
        _boundPlayer.HungerChanged += OnPlayerHungerChanged;
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_boundPlayer))
        {
            _boundPlayer.HungerChanged -= OnPlayerHungerChanged;
            _boundPlayer.GetItem -= CheckHealth;
        }
        _boundPlayer = null;
        if (Instance == this) Instance = null;
    }

    private void OnPlayerHungerChanged(int before, int after)
    {
        if (CurrentTimePeriod == MaxTimePeriod) return;
        if (after <= 1)
        {
            _morningHeroActivityPending = false;
            SetHeroActivity(HeroActivity.Sick);
        }
        else if (CurrentHeroActivity == HeroActivity.Sick)
        {
            SetHeroActivity(HeroActivity.Resting);
        }
    }

    public enum HeroActivity
    {
        None, Sick, Resting, Lookout, Guitar, Watering, Workbench, Reading, Running, Dumbbell, NightReading
    }

    public HeroActivity CurrentHeroActivity { get; private set; }
    public event Action<HeroActivity> HeroActivityChanged;
    private bool _morningHeroActivityPending;
    internal bool IsMorningHeroActivityPending => _morningHeroActivityPending;

    public void RecordHeroActivity(HeroActivity activity)
    {
        if (CurrentTimePeriod == MaxTimePeriod) return;
        _morningHeroActivityPending = false;
        SetHeroActivity(activity);
    }

    private void RefreshHeroActivityForTime()
    {
        if (CurrentTimePeriod == MaxTimePeriod)
        {
            _morningHeroActivityPending = false;
            SetHeroActivity(HeroActivity.NightReading);
        }
        else if (CurrentTimePeriod == 0 || CurrentHeroActivity == HeroActivity.NightReading)
        {
            _morningHeroActivityPending = true;
            // Run after the current wake-up or save-load operation finishes.
            CallDeferred(nameof(ResolveMorningHeroActivity));
        }
    }

    private void ResolveMorningHeroActivity()
    {
        if (!_morningHeroActivityPending) return;
        _morningHeroActivityPending = false;

        var player = PlayerManager.Instance;
        var seatedActivity = GetSeatedHeroActivity();
        if (player == null || IsRainyDaytime || seatedActivity == HeroActivity.Sick)
        {
            SetHeroActivity(seatedActivity);
            return;
        }

        int hunger = player.Hunger;
        if (DayCount >= 3 && hunger == 2 && !HasNegativeState(player))
        {
            SetHeroActivity(HeroActivity.Guitar);
            return;
        }

        SetHeroActivity(GD.Randf() < 0.5f ? HeroActivity.Resting : HeroActivity.Lookout);
    }

    internal static HeroActivity GetSeatedHeroActivity() =>
        PlayerManager.Instance?.Hunger is <= 1 ? HeroActivity.Sick : HeroActivity.Resting;

    private static bool HasNegativeState(PlayerManager player)
    {
        var states = ConfigManager.Instance?.stateDic;
        if (states == null) return false;

        foreach (int id in player.GetStateArray())
        {
            if (states.TryGetValue(id, out var state) && state.Positive == 0)
                return true;
        }
        return false;
    }

    private void SetHeroActivity(HeroActivity activity)
    {
        if (CurrentHeroActivity == activity) return;
        CurrentHeroActivity = activity;
        HeroActivityChanged?.Invoke(activity);
    }

    #region 时间演化系统
    // 时段最大值
    public const int MaxTimePeriod = 3;
    // 时段中文名称数组
    private static readonly string[] TimePeriodNames = { "早晨", "上午", "黄昏", "夜晚" };
    private int currentTimePeriod = 0;
    private int dayCount = 1;
    private const int SunnyDaysBeforeRain = 3;
    private const int RainsBeforeThunderstorm = 2;
    private int consecutiveSunnyDays;
    private int rainsSinceThunderstorm;
    private bool IsGuaranteedSunnyDay => dayCount <= Consts.GuaranteedSunnyDays;
    public enum Weather { Sunny, Rain, Thunderstorm }
    public Weather DailyWeather { get; private set; }
    public bool IsRainyDay => DailyWeather != Weather.Sunny;
    public bool IsThunderstorm => DailyWeather == Weather.Thunderstorm;
    public string DailyWeatherName => GetWeatherName(DailyWeather);
    public static string GetWeatherName(Weather weather) => weather switch
    {
        Weather.Rain => "雨",
        Weather.Thunderstorm => "雷雨",
        _ => "晴"
    };

    // 当天的各时段共用同一次天气结果。
    public Weather CurrentWeather => DailyWeather;
    public bool IsRaining => IsRainyDay;
    internal bool IsRainyDaytime => currentTimePeriod < MaxTimePeriod && IsRaining;
    public event Action WeatherChanged;

    internal void SetDebugWeather(Weather weather)
    {
        DailyWeather = weather;
        WeatherChanged?.Invoke();
    }

    internal void SetDebugTimePeriod(int period)
    {
        if (period == currentTimePeriod) return;
        SetTimePeriod(period);
    }
    //当前时段
    public int CurrentTimePeriod {get { return currentTimePeriod; }}
    //当前天数
    public int DayCount {get {return dayCount;}}
    /// <summary>当前时段中文名称</summary>
    public string CurrentTimePeriodName {get {return TimePeriodNames[currentTimePeriod];}}
    public event Action<int, int> TimeChanged;
    //时间推进
    public void AdvanceTime()
    {
        bool nextDay = currentTimePeriod >= MaxTimePeriod;
        if (nextDay)
        {
            // 跨天起床：按天气历史和概率决定当天天气。
            currentTimePeriod = 0;
            dayCount++;
            ResetRadioForMorning();
            Today = new();
            RollDailyWeather();
        }
        else
        {
            currentTimePeriod++;
        }
        
        if (nextDay)
        {
            PlayerManager.Instance?.OnDayAdvanced();
            if (RunFailed) return;
            PlantManager.Instance?.GrowPlants();
        }
        RefreshHeroActivityForTime();
        TimeChanged?.Invoke(currentTimePeriod, dayCount);
        GD.Print($"[GameManager] 时间推进 → 第{dayCount}天 {CurrentTimePeriodName}");
    }
    public void SetTimePeriod(int period, int day = -1)
    {
        currentTimePeriod = Mathf.Clamp(period, 0, MaxTimePeriod);
        if (day > 0)
        {
            dayCount = day;
        }
        RefreshHeroActivityForTime();
        TimeChanged?.Invoke(currentTimePeriod, dayCount);
    }
    public string GetTimePeriodName(int period)
    {
        if (period < 0 || period > MaxTimePeriod) return "";
        return TimePeriodNames[period];
    }

    private void RollDailyWeather()
    {
        bool rainy = !IsGuaranteedSunnyDay
            && (consecutiveSunnyDays >= SunnyDaysBeforeRain || RollChance(Consts.RainyDayChance));
        if (!rainy)
        {
            DailyWeather = Weather.Sunny;
            consecutiveSunnyDays++;
            return;
        }

        consecutiveSunnyDays = 0;
        bool thunderstorm = rainsSinceThunderstorm >= RainsBeforeThunderstorm
            || RollChance(Consts.ThunderstormChance);
        DailyWeather = thunderstorm ? Weather.Thunderstorm : Weather.Rain;
        rainsSinceThunderstorm = thunderstorm ? 0 : rainsSinceThunderstorm + 1;
    }

    private static bool RollChance(int percent) =>
        percent > 0 && (percent >= 100 || GD.RandRange(1, 100) <= percent);
    #endregion

    #region 探索进度读写
    // 统一用这三个方法读写 exploreProgress，不要在别处直接 exploreProgress[房间ID]
    //（直接查的话，房间还没记录过就会报 KeyNotFoundException）

    // 取某个房间的探索进度，没记录过就当 0
    public int GetExploreProgress(int roomID)
    {
        if (exploreProgress.TryGetValue(roomID, out int value)) return value;
        return 0;
    }

    // 给某个房间加探索进度（没记录过会自动建一条），结果夹在 0~100
    public void AddExploreProgress(int roomID, int add)
    {
        exploreProgress[roomID] = Mathf.Clamp(GetExploreProgress(roomID) + add, 0, 100);
    }

    // 直接设定某个房间的探索进度，结果夹在 0~100
    public void SetExploreProgress(int roomID, int value)
    {
        exploreProgress[roomID] = Mathf.Clamp(value, 0, 100);
    }
    #endregion

    #region 房间剩余探索次数（roomExploreNum）
    // 建筑进度直接由已有房间次数计算，沿用 roomExploreNum 的存档，不另存一份百分比。
    // 只读取已记录的数据，查看建筑说明不会初始化或消耗任何房间次数。
    public int GetBuildingExploreProgress(int buildingID)
    {
        var config = ConfigManager.Instance;
        if (config == null || !config.buildingDic.TryGetValue(buildingID, out Building building)
            || building.RoomID == null) return 0;

        long total = 0;
        long remaining = 0;
        var visited = new System.Collections.Generic.HashSet<int>();
        foreach (int id in building.RoomID)
        {
            if (!visited.Add(id) || !config.roomDic.TryGetValue(id, out Room room)) continue;
            int max = Mathf.Max(0, room.ExploreNum);
            if (max == 0) continue;
            int left = roomExploreNum.TryGetValue(id, out int saved) ? Mathf.Clamp(saved, 0, max) : max;
            total += max;
            remaining += left == 0 && !IsRoomExplored(room) ? 1 : left;
        }
        // 向下取整，只有全部次数用尽时才显示 100%。
        return total == 0 ? 0 : (int)((total - remaining) * 100 / total);
    }

    // 取某房间剩余可探索次数；没记录过就按配置表的 exploreNum 初始化一条
    public int GetRoomExploreNum(int roomID, int maxNum)
    {
        if (!roomExploreNum.ContainsKey(roomID))
        {
            roomExploreNum[roomID] = maxNum;
        }
        return roomExploreNum[roomID];
    }

    // 用建筑自己的房间进度推导解锁层数，退出建筑或读取存档后也适用。
    public int GetHighestUnlockedLayer(Building building)
    {
        if (building.LayerNum < 1) return 0;
        var hasFinishedRoom = new bool[building.LayerNum];
        var rooms = ConfigManager.Instance.roomDic;
        foreach (int id in building.RoomID)
        {
            if (rooms.TryGetValue(id, out Room room)
                && room.RoomLayer >= 1 && room.RoomLayer < building.LayerNum
                && IsRoomExplored(room))
                hasFinishedRoom[room.RoomLayer - 1] = true;
        }

        int unlocked = 1;
        while (unlocked < building.LayerNum && hasFinishedRoom[unlocked - 1])
            unlocked++;
        return unlocked;
    }

    public bool IsExploreLayerFinished(Building building, int layer)
    {
        var rooms = ConfigManager.Instance.roomDic;
        bool hasRooms = false;
        foreach (int id in building.RoomID)
        {
            if (!rooms.TryGetValue(id, out Room room) || room.RoomLayer != layer) continue;
            hasRooms = true;
            if (!IsRoomExplored(room)) return false;
        }
        return hasRooms;
    }

    internal bool IsRoomExplored(Room room) =>
        FindDeck(room.ID)?.Blocked != true &&
        (roomExploreNum.TryGetValue(room.ID, out int remaining) ? remaining : room.ExploreNum) <= 0;

    // 进度只在整张探索牌结算时增加，存档仍用剩余次数，兼容旧档和支线预留逻辑。
    public int GetRoomProgress(Room room) =>
        Mathf.Clamp(room.ExploreNum - GetRoomExploreNum(room.ID, room.ExploreNum), 0, room.ExploreNum);

    public void AdvanceRoomProgress(Room room)
    {
        int completed = Mathf.Min(room.ExploreNum, GetRoomProgress(room) + 1);
        roomExploreNum[room.ID] = room.ExploreNum - completed;
    }

    // 直接设定剩余次数。
    public void SetRoomExploreNum(int roomID, int value)
    {
        roomExploreNum[roomID] = Mathf.Max(0, value);
    }

    internal bool IsKeySubTask(int id) =>
        ConfigManager.Instance.exploreEventDic.TryGetValue(id, out ExploreEvent ev) && ev.EventType == 103;

    internal bool IsRoomSubTaskDone(int roomId, int subId)
    {
        if (!IsKeySubTask(subId)) return FindDeck(roomId)?.Completed.Contains(subId) == true;
        return completedKeySubTasks.TryGetValue(roomId, out var done) && done.Contains(subId);
    }

    internal bool MarkRoomSubTaskDone(int roomId, int subId)
    {
        if (!IsKeySubTask(subId)) return decks[roomId].Completed.Add(subId);
        if (!completedKeySubTasks.TryGetValue(roomId, out var done))
            completedKeySubTasks[roomId] = done = new Array<int>();
        if (done.Contains(subId)) return false;
        done.Add(subId);
        return true;
    }

    internal int CountUnfinishedKeySubTasks(Room room)
    {
        if (room.SubTask == null) return 0;
        var pending = new System.Collections.Generic.HashSet<int>();
        foreach (int id in room.SubTask)
            if (IsKeySubTask(id) && !IsRoomSubTaskDone(room.ID, id)) pending.Add(id);
        return pending.Count;
    }

    #endregion

    #region 局内背包（BagItemDic）操作
    // 获取背包内某物品数量，没有则为 0
    public int GetBagItemCount(int itemID)
    {
        return BagItemDic.TryGetValue(itemID, out int count) ? count : 0;
    }

    // 判断背包当前是否已满（物品种类 >= BagNum）
    public bool IsBagFull()
    {
        return BagItemDic.Count >= PlayerManager.Instance.BagNum;
    }

    // 往背包加物品。返回 true=成功；false=背包已满且不是已有物品类型
    public bool AddBagItem(int itemID, int amount) => AddBagItem(itemID, amount, showPickup: true);

    // 溢出物资由整理界面确认后再统计。
    internal void CollectExplorationLoot(int itemID, int amount, bool luckyBag = false)
    {
        if (amount <= 0) return;
        var ui = UIManager.Instance;
        var sorting = ui?.ActiveOverflowSupplies;
        if (sorting == null && AddBagItem(itemID, amount, showPickup: !luckyBag))
        {
            Today.RecordItem(itemID, amount);
            if (luckyBag) RecordPickup(itemID);
        }
        else
            (sorting ?? ui?.OpenOverflowSupplies())?.ReceiveLoot(itemID, amount, luckyBag);
        if (luckyBag) ui?.ShowLuckyBag(itemID, amount);
    }

    internal void CommitSortedExplorationBag(System.Collections.Generic.IReadOnlyDictionary<int, int> sortedBag, int luckyBagItem = 0)
    {
        // 整理结束后只统计实际装入的新物品，避免丢弃或反复移动产生经验。
        foreach (var (id, count) in sortedBag)
        {
            int gained = count - GetBagItemCount(id);
            if (gained <= 0) continue;
            Today.RecordItem(id, gained);
            if (id == luckyBagItem) RecordPickup(id);
            else UIManager.Instance?.ShowItemPickup(id, gained);
        }
        BagItemDic.Clear();
        foreach (var (id, count) in sortedBag)
            BagItemDic[id] = count;
        BagItemsChanged?.Invoke();
    }

    internal bool AddBagItem(int itemID, int amount, bool showPickup)
    {
        if (amount <= 0) return true;
        // 已存在的物品类型不受容量限制，只有新种类才检查
        if (!BagItemDic.ContainsKey(itemID) && IsBagFull())
        {
            return false;
        }
        int before = GetBagItemCount(itemID);
        int after = before + amount;
        BagItemDic[itemID] = after;
        if (showPickup && after > before)
            UIManager.Instance?.ShowItemPickup(itemID, after - before);
        BagItemsChanged?.Invoke();
        return true;
    }

    // 从背包移除物品，数量不足则移除全部并返回实际移除量
    public int RemoveBagItem(int itemID, int amount)
    {
        if (amount <= 0 || !BagItemDic.TryGetValue(itemID, out int have)) return 0;
        int remove = Mathf.Min(have, amount);
        BagItemDic[itemID] = have - remove;
        if (BagItemDic[itemID] <= 0)
        {
            BagItemDic.Remove(itemID);
        }
        BagItemsChanged?.Invoke();
        return remove;
    }

    // 清空背包（探索结束把东西放回仓库前调用）
    public void ClearBag()
    {
        if (BagItemDic.Count == 0) return;
        BagItemDic.Clear();
        BagItemsChanged?.Invoke();
    }
    #endregion

    #region 剧本与日记
    /// <summary>
    /// 新游戏开始时调用：从 script 表随机一个剧本ID（当前为 1~4），
    /// 同时重置天数与探索进度，把GameManager还原到初始状态。
    /// </summary>
    public void NewGameStart() => NewGameStart(null);

    public void NewGameStart(System.Collections.Generic.IEnumerable<int> initialTalentIds)
    {
        TaskManager.Instance?.ResetForNewGame();
        runId = Guid.NewGuid().ToString("N");
        ResetPickups();
        ResetRadioForMorning();
        RadioLastOpenedDay = 0;
        _lastClosedDiaryDay = 0;
        _lastDefendedDay = 0;
        Today = new();
        var player = PlayerManager.Instance;
        player?.ResetHungerForNewGame();
        player?.ClearEquipment();
        player?.ResetTalentsForNewGame(initialTalentIds);
        player?.InitializeStartingInventory();
        player?.InitializeExploreStaminaForNewGame();

        // 从 scriptList 里取一个随机ID
        if (ConfigManager.Instance.scriptList == null || ConfigManager.Instance.scriptList.Count == 0)
        {
            GD.PrintErr("[GameManager] script表为空，无法随机剧本，默认用 1");
            currentScriptID = 1;
        }
        else
        {
            int r = GD.RandRange(0, ConfigManager.Instance.scriptList.Count - 1);
            currentScriptID = ConfigManager.Instance.scriptList[r].ID;
            GD.Print($"[GameManager] 新游戏 → 随机剧本ID = {currentScriptID}");
        }

        // 先重置天数，再按首日规则确定天气，最后通知时段变化。
        dayCount = 1;
        consecutiveSunnyDays = 0;
        rainsSinceThunderstorm = 0;
        RollDailyWeather();
        SetTimePeriod(0);

        // 清空探索进度与支线（新游戏从零开始，房间探索次数也要重置）
        exploreProgress.Clear();
        completedKeySubTasks.Clear();
        finishedEvent.Clear();
        roomExploreNum.Clear();
        decks.Clear();
        seenCarefulThemes.Clear();
        exploreNoise = 0;

        BeginRun();
        GD.Print("[GameManager] 新游戏初始化完成");
    }

    /// <summary>
    /// 继续游戏时调用：把 GameManager 重置为"当前这一天的早晨"。
    /// 只负责时间/天数回到当天早晨，并清空当天会重新跑的探索流程状态。
    /// 玩家自身的体力、饥饿、物品等由调用方（StartMenu）决定怎么处理，
    /// 这里不动 PlayerManager。
    /// </summary>
    public void RestoreToMorning()
    {
        // 时段固定回到早晨，天数保持 LoadSaveData 恢复的值
        ResetRadioForMorning();
        SetTimePeriod(0, dayCount);

        // 探索流程不保存，醒来就清空重新来
        exploreProgress.Clear();
        finishedEvent.Clear();
        exploreState = 1;
        exploreLayer = 1;
        currentBuildingID = 1;
        currentEventID = 1;
        roomID = 1;
        exploreNoise = 0;

        BeginRun();
        GD.Print($"[GameManager] 已恢复到第{dayCount}天早晨（剧本 {currentScriptID}）");
    }

    /// <summary>
    /// 取当前天数 + 当前剧本 对应的日记文本。
    /// 同一天的同一条目可能有多份（type、scriptID 不同），
    /// 会筛选出 Day == day 且 ScriptID 包含当前剧本ID 的第一条返回。
    /// 找不到返回空字符串（调用方自行决定是否弹出）。
    /// </summary>
    public string GetDiaryTextForCurrentDay()
    {
        int day = dayCount;
        int scriptID = currentScriptID;
        if (ConfigManager.Instance.diaryList == null) return "";

        foreach (var d in ConfigManager.Instance.diaryList)
        {
            if (d.Day == day && d.ScriptID != null && d.ScriptID.Contains(scriptID))
            {
                return d.Diaries ?? "";
            }
        }
        return "";
    }

    /// <summary>
    /// 指定天数的日记（按当前剧本筛选）。供非"当前天"的场景调用。
    /// </summary>
    public string GetDiaryTextForDay(int day)
    {
        if (ConfigManager.Instance.diaryList == null) return "";
        int scriptID = currentScriptID;
        foreach (var d in ConfigManager.Instance.diaryList)
        {
            if (d.Day == day && d.ScriptID != null && d.ScriptID.Contains(scriptID))
            {
                return d.Diaries ?? "";
            }
        }
        return "";
    }
    public string GetRadioTextForCurrentDay() =>
        ConfigManager.Instance?.radioList?.Find(entry =>
            entry.Day == dayCount && entry.ScriptID?.Contains(currentScriptID) == true)?.Diaries ?? "";
    #endregion

}
