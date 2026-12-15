using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

internal enum CardKind { Quick, Careful, Zombie, Elite, Quest, Bag }

internal readonly record struct RoomAction(CardKind Kind, int Id = 0)
{
    [JsonIgnore] public bool Search => Kind is CardKind.Quick or CardKind.Careful;
    [JsonIgnore] public bool Enemy => Kind is CardKind.Zombie or CardKind.Elite;
    [JsonIgnore] public int Cost => Kind switch { CardKind.Quick => 1, CardKind.Careful => 2, _ => 0 };
}

// One persistent hand per room. Only paid searches roll loot, never free actions or re-entry.
internal sealed class RoomDeck
{
    public RoomAction[] Slots { get; set; } = new RoomAction[2];
    public List<RoomAction> Waiting { get; set; } = new();
    public HashSet<int> Completed { get; set; } = new();
    public bool EliteDefeated { get; set; }
    public int Misses { get; set; }

    [JsonIgnore] public IEnumerable<RoomAction> All => Slots.Concat(Waiting);
    [JsonIgnore] public bool Blocked => All.Any(c => c.Enemy);
    [JsonIgnore] public bool HasQuest => All.Any(c => c.Kind == CardKind.Quest);
    [JsonIgnore] public bool Empty => All.All(c => c.Search);
    public int Noise(RoomAction card) => (card.Kind == CardKind.Quick ? 10 : 20)
        + 5 * Slots.Count(c => c.Kind == CardKind.Zombie);

    public static RoomAction Ordinary(int roll) => new(roll < 20 ? CardKind.Careful : CardKind.Quick);

    public bool Miss(int roll)
    {
        bool miss = Misses < 2 && roll < 30;
        Misses = miss ? Misses + 1 : 0;
        return miss;
    }

    // A quest uses one search opportunity. Reserve its last available turn even at a 100% trigger.
    public void Deal(int slot, int left, List<int> due, bool elite, bool zombie, bool bag, int roll)
    {
        if (slot >= 0) Slots[slot] = left <= 0 ? new(CardKind.Quick) : Ordinary(roll);
        int first = slot < 0 ? 0 : slot;
        if (elite && !EliteDefeated && !All.Any(c => c.Kind == CardKind.Elite))
            Waiting.Insert(0, new(CardKind.Elite));
        if (zombie && !elite) Waiting.Add(new(CardKind.Zombie));
        foreach (int id in due)
            if (!Completed.Contains(id) && !All.Contains(new RoomAction(CardKind.Quest, id)))
                Waiting.Add(new(CardKind.Quest, id));

        if (bag && Waiting.Count == 0 && slot >= 0) Slots[slot] = new(CardKind.Bag);
        // Never discard an unchosen special card. A second mandatory card may replace a search.
        foreach (int index in new[] { first, 1 - first })
        {
            if (Waiting.Count == 0 || !Slots[index].Search) continue;
            Slots[index] = Waiting[0];
            Waiting.RemoveAt(0);
        }
    }

    public bool CanSearch(int left) => left > All.Count(c => c.Kind == CardKind.Quest);
}
