using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

internal enum CardKind { Quick, Careful, Zombie, Elite, Quest, Bag, WanderingZombie, SafeHouse }

internal readonly record struct RoomAction(CardKind Kind, int Id = 0, bool NoiseWarningPending = false)
{
    [JsonIgnore] public bool Search => Kind is CardKind.Quick or CardKind.Careful;
    [JsonIgnore] public bool Wandering => Kind == CardKind.WanderingZombie;
    [JsonIgnore] public bool BlocksRetreat => Kind is CardKind.Zombie or CardKind.Elite;
    [JsonIgnore] public bool Enemy => BlocksRetreat || Wandering;
    [JsonIgnore] public int Cost => Kind switch { CardKind.Quick => 1, CardKind.Careful => 2, _ => 0 };
    [JsonIgnore] public int Priority => Kind switch
    {
        CardKind.Elite or CardKind.Quest => 1,
        CardKind.Zombie => 2,
        CardKind.Bag or CardKind.SafeHouse or CardKind.WanderingZombie => 3,
        CardKind.Careful => 4,
        _ => 5
    };
}

// 房间手牌持久保存。黄金背包和游荡丧尸仍只在消耗体力搜索时抽取。
internal sealed class RoomDeck
{
    public RoomAction[] Slots { get; set; } = new RoomAction[2];
    public List<RoomAction> Waiting { get; set; } = new();
    public HashSet<int> Completed { get; set; } = new();
    public bool EliteDefeated { get; set; }
    public int Misses { get; set; }
    public int WanderingAppearances { get; set; }
    private readonly HashSet<int> unannouncedSlots = new();
    private bool wanderingDeparturePending;

    [JsonIgnore] public IEnumerable<RoomAction> All => Slots.Concat(Waiting);
    [JsonIgnore] public bool Blocked => All.Any(c => c.BlocksRetreat);
    [JsonIgnore] public bool HasQuest => All.Any(c => c.Kind == CardKind.Quest);
    [JsonIgnore] public bool Empty => All.All(c => c.Search || c.Wandering);
    [JsonIgnore] public bool CanSpawnWandering =>
        WanderingAppearances < Consts.WanderingZombieMaxPerRoom && !All.Any(card => card.Wandering);
    public float Noise(RoomAction card, GameManager.Weather weather = GameManager.Weather.Sunny)
    {
        if (!card.Search) return 0;
        int baseNoise = card.Kind == CardKind.Quick ? 1 : 2;
        float noise = baseNoise + Consts.ZombieExploreNoisePenalty * Slots.Count(c => c.Kind == CardKind.Zombie);
        return noise * WeatherEffects.SearchNoiseMultiplier(weather, card.Kind);
    }

    public static RoomAction Ordinary(int roll) =>
        new(roll < Consts.CarefulExploreChance ? CardKind.Careful : CardKind.Quick);

    public bool Miss(int roll)
    {
        bool miss = Misses < Consts.QuickExploreMaxMisses && roll < Consts.QuickExploreMissChance;
        Misses = miss ? Misses + 1 : 0;
        return miss;
    }

    // 游荡牌的 Id 存剩余行动次数，沿用已有的房间手牌存档格式。
    public bool AdvanceWandering()
    {
        int index = Array.FindIndex(Slots, card => card.Wandering && card.Id > 0);
        if (index < 0) return false;
        var card = Slots[index];
        Slots[index] = card with { Id = card.Id - 1 };
        return Slots[index].Id == 0;
    }

    internal bool HasPendingCardAppearance(int slot) => unannouncedSlots.Contains(slot);

    internal void MarkCardPresented(int slot) => unannouncedSlots.Remove(slot);

    internal bool ConsumeWanderingDeparture()
    {
        bool pending = wanderingDeparturePending;
        wanderingDeparturePending = false;
        return pending;
    }

    private void SetSlot(int slot, RoomAction card)
    {
        Slots[slot] = card;
        unannouncedSlots.Add(slot);
    }

    public bool Deal(int slot, int left, List<int> due, bool elite, bool zombie, bool bag, int roll,
        bool wandering = false, int expirationRoll = 0, bool safeHouse = false)
    {
        if (slot >= 0) SetSlot(slot, left <= 0 ? new(CardKind.Quick) : Ordinary(roll));

        if (elite && !EliteDefeated && !All.Any(c => c.Kind == CardKind.Elite))
            Waiting.Add(new(CardKind.Elite));
        foreach (int id in due)
            if (!Completed.Contains(id) && !All.Contains(new RoomAction(CardKind.Quest, id)))
                Waiting.Add(new(CardKind.Quest, id));
        if (zombie) Waiting.Add(new(CardKind.Zombie));

        if (left <= 0) Waiting.RemoveAll(card => card.Wandering);
        bool canQueueWandering = left > 0 && CanSpawnWandering;
        int expired = Array.FindIndex(Slots, card => card.Wandering && card.Id <= 0);
        if (expired >= 0)
        {
            wanderingDeparturePending = true;
            SetSlot(expired, left <= 0 ? new(CardKind.Quick) : Ordinary(expirationRoll));
        }
        if (slot >= 0)
        {
            if (safeHouse && !Waiting.Any(card => card.Kind == CardKind.SafeHouse))
                Waiting.Add(new(CardKind.SafeHouse));
            if (bag) Waiting.Add(new(CardKind.Bag));
            if (wandering && canQueueWandering)
                Waiting.Add(new(CardKind.WanderingZombie, Consts.WanderingZombieTurns));
        }

        // OrderBy 保留同优先度的入队顺序，槽位同优先度时保留左侧。
        Waiting = Waiting.OrderBy(card => card.Priority).ToList();
        bool safeHousePlaced = false;
        while (Waiting.Count > 0)
        {
            var incoming = Waiting[0];
            int target = -1;
            int targetPriority = incoming.Priority;
            for (int i = 0; i < Slots.Length; i++)
            {
                if (Slots[i].Priority <= targetPriority) continue;
                target = i;
                targetPriority = Slots[i].Priority;
            }
            if (target < 0) break;

            if (Slots[target].Wandering) wanderingDeparturePending = true;
            if (incoming.Wandering) WanderingAppearances++;
            if (incoming.Kind == CardKind.SafeHouse) safeHousePlaced = true;
            SetSlot(target, incoming with { NoiseWarningPending = incoming.BlocksRetreat });
            Waiting.RemoveAt(0);
        }
        return safeHousePlaced;
    }

    public bool CanSearch(int left) => left > All.Count(c => c.Kind == CardKind.Quest);
}
