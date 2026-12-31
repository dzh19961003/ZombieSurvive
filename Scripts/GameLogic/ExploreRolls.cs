using System;
using System.Collections.Generic;
using System.Linq;
using MyProject;

// 导表生成类只存原始字符串。探索开始前解析一次，按选项和奖励栏保留各自的下标。
internal sealed class ExploreRolls
{
    private readonly int[] backpackItems;
    private readonly record struct Entry(int Id, int Weight);
    private readonly Dictionary<int, Entry[]> events = new();
    private readonly Dictionary<int, Entry[]> items = new();
    private readonly Dictionary<(int Event, int Slot), int[]> targets = new();
    private readonly Dictionary<(int Event, int Slot), int[]> rewards = new();
    private readonly Action<string> error;

    internal ExploreRolls(ConfigManager config, Action<string> report)
    {
        error = report;
        backpackItems = config.itemDic.Values
            .Where(item => item.IsImportant != 1 && item.Rarity is 3 or 4)
            .Select(item => item.ID).ToArray();
        foreach (var pool in config.itemPoolDic.Values)
        {
            var list = ParsePool(pool.Item, pool.Weight, $"item_pool {pool.ID}", config.itemDic.ContainsKey);
            if (list.Length > 0) items.Add(pool.ID, list);
        }
        foreach (var pool in config.eventPoolDic.Values)
        {
            var list = ParsePool(pool.Event, pool.Weight, $"event_pool {pool.ID}", config.exploreEventDic.ContainsKey);
            events[pool.ID] = list.Where(x => config.exploreEventDic[x.Id] is
                { HeadType: 1, EventType: not (102 or 103) }).ToArray();
        }
        foreach (var ev in config.exploreEventDic.Values)
        {
            for (int i = 0; i < ev.NextEvent.Count; i++)
            {
                var ids = Parse(ev.NextEvent[i]);
                if (ids.Length == 0 || ids.Any(id => id is not (9998 or 9999) && !config.exploreEventDic.ContainsKey(id)))
                    error($"explore_event {ev.ID} nextEvent[{i+1}] 跳转无效：{ev.NextEvent[i]}");
                else targets[(ev.ID, i)] = ids;
            }
            if (ev.ItemID.Count != ev.ItemNum.Count)
            {
                error($"explore_event {ev.ID} 奖励和数量不匹配，跳过该节点奖励");
                continue;
            }
            for (int i = 0; i < ev.ItemID.Count; i++)
            {
                var ids = Parse(ev.ItemID[i]);
                if (ids.Length is not (1 or 4) ||
                    ids.Any(id => !(ids.Length == 1 && id >= 10000) && !items.ContainsKey(id)))
                    error($"explore_event {ev.ID} itemID[{i+1}] 需要单个效果或物品池，或绿蓝紫橙四池：{ev.ItemID[i]}");
                else rewards[(ev.ID, i)] = ids;
            }
        }
    }

    private static int[] Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var fields = text.Split(',', '，');
        int[] values = new int[fields.Length];
        for (int i = 0; i < fields.Length; i++)
            if (!int.TryParse(fields[i].Trim(), out values[i])) return [];
        return values;
    }

    private Entry[] ParsePool(string text, string weights, string source, Func<int, bool> exists)
    {
        int[] ids = Parse(text);
        int[] w = string.IsNullOrWhiteSpace(weights) ? Enumerable.Repeat(1, ids.Length).ToArray() : Parse(weights);
        if (ids.Length == 0 || ids.Length != w.Length || ids.Any(id => id <= 0 || !exists(id))
            || w.Any(x => x < 0) || !w.Any(x => x > 0))
        {
            error($"{source} 的 ID 或权重无效，跳过该池：{text} / {weights}");
            return [];
        }
        return ids.Select((id, i) => new Entry(id, w[i])).Where(x => x.Weight > 0).ToArray();
    }

    // 每次引用都贡献原始权重，不去重，也不将不同规模的池先等分。
    private IEnumerable<Entry> CarefulEntries(Room room)
    {
        var pools = room.EventPool2;
        if (pools == null) yield break;
        foreach (int id in pools)
        {
            if (!events.TryGetValue(id, out var list))
            {
                error($"room {room.ID} 找不到事件池 {id}");
                continue;
            }
            foreach (var entry in list) yield return entry;
        }
    }

    internal bool CanSearchCarefully(Room room) => CarefulEntries(room).Any();

    internal int DrawCarefulEvent(Room room, HashSet<int> seenThemes)
    {
        // 先排除已见主题，再按剩余入口的原权重抽取。预检和空池都不改记录。
        var pool = CarefulEntries(room).ToArray();
        if (pool.Length == 0) return 0;
        var candidates = pool.Where(e => !seenThemes.Contains(Consts.CarefulThemeId(e.Id))).ToArray();
        if (candidates.Length == 0)
        {
            seenThemes.Clear();
            candidates = pool;
        }

        int entryId = Draw(candidates);
        seenThemes.Add(Consts.CarefulThemeId(entryId));
        return entryId;
    }

    internal bool HasBackpack => backpackItems.Length > 0;
    internal int BackpackLoot() => HasBackpack ? backpackItems[Random.Shared.Next(backpackItems.Length)] : 0;
    internal int Item(int pool) => items.TryGetValue(pool, out var list) ? Draw(list) : 0;

    // 快速搜索不依赖房间事件。缺少导表数据时在扣体力、次数和判定保底之前拦截。
    internal bool CanSearchQuickly(int stars) =>
        Consts.QuickRarityWeightsByStars.ContainsKey(stars)
        && Consts.QuickFoodPools.All(items.ContainsKey)
        && Consts.QuickMedicinePools.All(items.ContainsKey)
        && Consts.QuickEquipmentPools.All(items.ContainsKey)
        && Consts.QuickEquipmentMaterialPools.All(items.ContainsKey)
        && Consts.QuickFurnitureMaterialPools.All(items.ContainsKey);

    internal (int ItemId, int Count) QuickLoot(Room room, int stars)
    {
        static int Weight(int level) => Consts.QuickSupplyWeights[Math.Clamp(level, 0, Consts.QuickSupplyWeights.Length - 1)];
        int category = DrawIndex([Weight(room.Food), Weight(room.Medic), Weight(room.Equip), Weight(room.Material)]);
        var (pools, counts) = category switch
        {
            0 => (Consts.QuickFoodPools, Consts.QuickFoodCounts),
            1 => (Consts.QuickMedicinePools, Consts.QuickMedicineCounts),
            2 => (Consts.QuickEquipmentPools, Consts.QuickEquipmentCounts),
            _ => (Random.Shared.Next(100) < Consts.QuickEquipmentMaterialChance
                ? Consts.QuickEquipmentMaterialPools : Consts.QuickFurnitureMaterialPools, Consts.QuickMaterialCounts)
        };
        int rarity = DrawIndex(Consts.QuickRarityWeightsByStars[stars]);
        return (Item(pools[rarity]), DrawIndex(counts) + 1);
    }

    private static int DrawIndex(ReadOnlySpan<int> weights)
    {
        Span<Entry> choices = stackalloc Entry[weights.Length];
        for (int i = 0; i < weights.Length; i++) choices[i] = new(i, weights[i]);
        return Draw(choices);
    }

    private static int Draw(ReadOnlySpan<Entry> list)
    {
        long total = 0;
        foreach (var entry in list) total += entry.Weight;
        if (total == 0) return 0;
        long roll = Random.Shared.NextInt64(total);
        foreach (var entry in list)
            if ((roll -= entry.Weight) < 0) return entry.Id;
        return 0;
    }

    // 生成选项时只检查是否退出，点击后才抽一次目标。
    internal bool IsExit(int id, int slot) => !targets.TryGetValue((id, slot), out var ids)
        || ids.All(x => x is 9998 or 9999);
    internal int Next(int id, int slot) => targets.TryGetValue((id, slot), out var ids)
        ? ids[Random.Shared.Next(ids.Length)] : 9999;

    internal int Reward(int id, int slot, int stars)
    {
        if (!rewards.TryGetValue((id, slot), out var ids)) return 0;
        if (ids.Length == 1) return ids[0];
        if (!Consts.ExploreContainerWeightsByStars.TryGetValue(stars, out var w))
        {
            error($"explore_event {id} 未配置建筑星级 {stars} 的稀有度权重");
            return 0;
        }
        return Draw([new(ids[0], w.Rarity1), new(ids[1], w.Rarity2),
                     new(ids[2], w.Rarity3), new(ids[3], w.Rarity4)]);
    }
}
