using Godot;
using MyProject;
using System.Collections.Generic;
using System.Linq;

internal sealed class DailyResults
{
    public readonly Dictionary<int, int> Buildings = new();
    public readonly Dictionary<int, int> EpicItems = new();
    public readonly List<int> Talents = new();
    public readonly int[] AttributeGains = new int[3];
    public int Flips;
    public int Zombies;
    public int Elites;
    public int ItemCount { get; private set; }
    public int EpicCount => EpicItems.Values.Sum();
    public int SearchXp => Flips * 10;
    public int ItemXp => EpicCount * 10;
    public int BattleXp => Zombies * 50 + Elites * 200;
    public int TotalXp => SearchXp + ItemXp + BattleXp;

    public void RecordItem(int id, int count)
    {
        if (count <= 0 || !ConfigManager.Instance.itemDic.TryGetValue(id, out var item)) return;
        ItemCount += count;
        if (item.Rarity == 4)
            EpicItems[id] = EpicItems.GetValueOrDefault(id) + count;
    }

    // 局外余额独立于早晨存档，统一交由 GlobalExperienceProfile 管理。
    public (long Balance, bool Awarded) Settle(string dayKey) =>
        GlobalExperienceProfile.SettleDailyReward(dayKey, TotalXp);
}
