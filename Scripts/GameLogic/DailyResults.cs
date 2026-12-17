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

    // 局外余额独立于早晨存档。余额和领取标记一起写入，读回同一天不会再发奖。
    private const string Profile = "user://experience.cfg";
    public (long Balance, bool Awarded) Settle(string dayKey)
    {
        using var profile = new ConfigFile();
        if (FileAccess.FileExists(Profile) && profile.Load(Profile) != Error.Ok)
            throw new System.IO.IOException("无法读取局外经验");
        long balance = profile.GetValue("experience", "balance", 0).AsInt64();
        if (TotalXp == 0 || profile.GetValue("experience", "claimed", "").AsString() == dayKey)
            return (balance, false);

        profile.SetValue("experience", "balance", balance + TotalXp);
        profile.SetValue("experience", "claimed", dayKey);
        if (profile.Save(Profile + ".tmp") != Error.Ok ||
            DirAccess.RenameAbsolute(Profile + ".tmp", Profile) != Error.Ok)
            throw new System.IO.IOException("无法保存局外经验");
        return (balance, true);
    }
}
