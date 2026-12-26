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
    public float Noise(RoomAction card)
    {
        if (!card.Search) return 0;
        int baseNoise = card.Kind == CardKind.Quick ? 1 : 2;
        return baseNoise + Consts.ZombieExploreNoisePenalty * Slots.Count(c => c.Kind == CardKind.Zombie);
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

    // A quest uses one search opportunity. Reserve its last available turn even at a 100% trigger.
    public void Deal(int slot, int left, List<int> due, bool elite, bool zombie, bool bag, int roll,
        bool wandering = false, int expirationRoll = 0, bool safeHouse = false)
    {
        if (slot >= 0) SetSlot(slot, left <= 0 ? new(CardKind.Quick) : Ordinary(roll));
        int first = slot < 0 ? 0 : slot;
        if (elite && !EliteDefeated && !All.Any(c => c.Kind == CardKind.Elite))
            Waiting.Insert(0, new(CardKind.Elite));
        if (zombie && !elite) Waiting.Add(new(CardKind.Zombie, NoiseWarningPending: true));
        foreach (int id in due)
            if (!Completed.Contains(id) && !All.Contains(new RoomAction(CardKind.Quest, id)))
                Waiting.Add(new(CardKind.Quest, id));

        int wanderSlot = Array.FindIndex(Slots, card => card.Wandering);
        if (Waiting.Count == 0 && slot >= 0)
        {
            if (safeHouse) SetSlot(slot, new(CardKind.SafeHouse));
            else if (bag) SetSlot(slot, new(CardKind.Bag));
            else if (wandering && left > 0 && CanSpawnWandering)
            {
                SetSlot(slot, new(CardKind.WanderingZombie, Consts.WanderingZombieTurns));
                WanderingAppearances++;
            }
        }

        // 依次覆盖两张探索牌，最后才覆盖游荡丧尸。
        foreach (int index in new[] { first, 1 - first })
        {
            if (Waiting.Count == 0 || !Slots[index].Search) continue;
            SetSlot(index, Waiting[0]);
            Waiting.RemoveAt(0);
        }
        if (wanderSlot >= 0)
        {
            if (Waiting.Count > 0)
            {
                wanderingDeparturePending = true;
                SetSlot(wanderSlot, Waiting[0]);
                Waiting.RemoveAt(0);
            }
            else if (Slots[wanderSlot].Id <= 0)
            {
                wanderingDeparturePending = true;
                SetSlot(wanderSlot, left <= 0 ? new(CardKind.Quick) : Ordinary(expirationRoll));
            }
        }
    }

    public bool CanSearch(int left) => left > All.Count(c => c.Kind == CardKind.Quest);
}
