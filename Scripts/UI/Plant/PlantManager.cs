
using System;
using Godot;
using Godot.Collections;
using MyProject;

public partial class PlantManager : Node, ISaveable
{
    public static PlantManager Instance { get; private set; }
    public string SaveKey => GetPath();

    private int _plantLevel = 1;
    private bool _plantUnlocked = false;
    //种植区槽位
    private Dictionary<int, int> plantSlotDic = new Dictionary<int, int>();
    //种植进度
    private Dictionary<int, int> plantProgressDic = new Dictionary<int, int>();
    private readonly Array<int> _ripeSlots = new();

    public int PlantLevel => _plantLevel;
    public bool PlantUnlocked => _plantUnlocked;

    public void SetPlantLevel(int level)
    {
        _plantLevel = Math.Max(_plantUnlocked ? 2 : 1, level);
        NotifyChanged();
    }
    public void SetPlantUnlocked(bool value)
    {
        _plantUnlocked = value;
        if (value) _plantLevel = Math.Max(2, _plantLevel);
        NotifyChanged();
    }

    //当前等级可种植数量
    public int GetPlantSlotCount()
    {
        var cfg = ConfigManager.Instance?.roofPlantsList?.Find(p => p.Level == _plantLevel);
        return cfg?.GrowNum ?? 0;
    }

    //当前等级生长速度
    public int GetPlantGrowSpeed()
    {
        var cfg = ConfigManager.Instance?.roofPlantsList?.Find(p => p.Level == _plantLevel);
        return cfg?.GrowSpeed ?? 0;
    }

    //已种植数量
    public int GetPlantedCount() => plantSlotDic.Count;

    //已种植是否已满
    public bool IsPlantSlotFull() => plantSlotDic.Count >= GetPlantSlotCount();

    //查询槽位
    public int GetPlantSlot(int slot, out int progress)
    {
        progress = 0;
        if (!plantSlotDic.ContainsKey(slot)) return -1;
        progress = plantProgressDic.ContainsKey(slot) ? plantProgressDic[slot] : 0;
        return plantSlotDic[slot];
    }

    //该植物是否已种
    public bool HasPlant(int cfgID)
    {
        foreach (var kv in plantSlotDic)
        {
            if (kv.Value == cfgID) return true;
        }
        return false;
    }

    //该植物是否成熟
    public bool HasRipePlant(int cfgID)
    {
        var dic = ConfigManager.Instance?.roofPlantsItemDic;
        if (dic == null || !dic.ContainsKey(cfgID)) return false;
        int totalProgress = dic[cfgID].Progress;
        foreach (var kv in plantSlotDic)
        {
            if (kv.Value == cfgID && plantProgressDic.ContainsKey(kv.Key) && plantProgressDic[kv.Key] >= totalProgress)
            {
                return true;
            }
        }
        return false;
    }

    public int GetLatestRipeCropId()
    {
        for (int i = _ripeSlots.Count - 1; i >= 0; i--)
        {
            int slot = _ripeSlots[i];
            if (IsRipeSlot(slot)) return plantSlotDic[slot];
        }
        return -1;
    }

    private bool IsRipeSlot(int slot)
    {
        int cfgID = GetPlantSlot(slot, out int progress);
        return slot >= 0 && slot < GetPlantSlotCount()
            && ConfigManager.Instance?.roofPlantsItemDic?.TryGetValue(cfgID, out var crop) == true
            && progress >= crop.Progress;
    }

    //种植
    public bool IsSlotAvailable(int slot) =>
        slot >= 0 && slot < GetPlantSlotCount() && !plantSlotDic.ContainsKey(slot);

    public int? GetRemainingDays(int remainingProgress)
    {
        int speed = GetPlantGrowSpeed();
        return speed > 0 ? Mathf.CeilToInt(Math.Max(0, remainingProgress) / (float)speed) : null;
    }

    public bool TryPlant(int slot, int cfgID)
    {
        if (!IsSlotAvailable(slot)) return false;
        var dic = ConfigManager.Instance?.roofPlantsItemDic;
        if (dic == null || !dic.TryGetValue(cfgID, out var cfg)) return false;
        var player = PlayerManager.Instance;
        if (player == null || player.BaseStamina < cfg.Stamina) return false;

        plantSlotDic[slot] = cfgID;
        plantProgressDic[slot] = 0;
        if (cfg.Progress <= 0) _ripeSlots.Add(slot);
        player.AddItem(10015, -cfg.Stamina);
        GameManager.Instance?.RecordHeroActivity(GameManager.HeroActivity.Watering);
        return true;
    }

    //收获
    public int HarvestSlot(int slot)
    {
        if (slot < 0 || slot >= GetPlantSlotCount()) return 0;
        int cfgID = GetPlantSlot(slot, out int progress);
        var dic = ConfigManager.Instance?.roofPlantsItemDic;
        var player = PlayerManager.Instance;
        if (dic == null || !dic.TryGetValue(cfgID, out var cfg) || player == null ||
            progress < cfg.Progress || cfg.Num <= 0) return 0;

        plantSlotDic.Remove(slot);
        plantProgressDic.Remove(slot);
        _ripeSlots.Remove(slot);
        player.AddItem(cfg.ItemID, cfg.Num);
        return cfg.Num;
    }

    //每日生长
    public void GrowPlants()
    {
        if (plantSlotDic.Count == 0) return;
        int growSpeed = GetPlantGrowSpeed();
        var crops = ConfigManager.Instance?.roofPlantsItemDic;
        if (growSpeed <= 0 || crops == null) return;

        bool changed = false;
        // Slots that ripen on the same day are appended in grid order.
        int slotCount = GetPlantSlotCount();
        for (int slot = 0; slot < slotCount; slot++)
        {
            if (!plantSlotDic.TryGetValue(slot, out int cfgID) || !crops.TryGetValue(cfgID, out var crop)) continue;
            int progress = plantProgressDic.TryGetValue(slot, out var saved) ? saved : 0;
            if (progress >= crop.Progress) continue;
            plantProgressDic[slot] = progress + Math.Min(growSpeed, crop.Progress - progress);
            if (plantProgressDic[slot] >= crop.Progress) _ripeSlots.Add(slot);
            changed = true;
        }
        if (changed) NotifyChanged();
    }

    //事件通知UI刷新
    private void NotifyChanged()
    {
        PlayerManager.Instance?.NotifyChanged();
    }

    public override void _Ready()
    {
        if (Instance != null)
        {
            GD.PrintErr("[PlantManager] 单例已存在，重复创建！");
            QueueFree();
            return;
        }
        Instance = this;
        AddToGroup("Save");
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    #region 存档相关
    public Dictionary GetSaveData()
    {
        return new Dictionary
        {
            {"plantLevel", _plantLevel},
            {"plantUnlocked", _plantUnlocked},
            {"plantSlotDic", plantSlotDic},
            {"plantProgressDic", plantProgressDic},
            {"ripeSlots", _ripeSlots}
        };
    }
    public void LoadSaveData(Dictionary data)
    {
        _plantUnlocked = data.ContainsKey("plantUnlocked") && (bool)data["plantUnlocked"];
        _plantLevel = Math.Max(_plantUnlocked ? 2 : 1,
            data.TryGetValue("plantLevel", out var savedLevel) ? savedLevel.AsInt32() : 1);

        // 注意：JSON 序列化后字典 key 会变成 string，需要手动转回 int
        plantSlotDic = new Dictionary<int, int>();
        plantProgressDic = new Dictionary<int, int>();

        if (data.ContainsKey("plantSlotDic"))
        {
            var rawSlotDic = data["plantSlotDic"].AsGodotDictionary();
            foreach (var key in rawSlotDic.Keys)
            {
                int slotKey = key.VariantType == Variant.Type.Int ? key.AsInt32() : int.Parse(key.AsString());
                plantSlotDic[slotKey] = (int)rawSlotDic[key];
            }
        }

        if (data.ContainsKey("plantProgressDic"))
        {
            var rawProgressDic = data["plantProgressDic"].AsGodotDictionary();
            foreach (var key in rawProgressDic.Keys)
            {
                int slotKey = key.VariantType == Variant.Type.Int ? key.AsInt32() : int.Parse(key.AsString());
                plantProgressDic[slotKey] = (int)rawProgressDic[key];
            }
        }

        RestoreRipeSlots(data);
        NotifyChanged();
        GD.Print($"[PlantManager] 数据恢复完成：Level={_plantLevel}, Unlocked={_plantUnlocked}, Slots={plantSlotDic.Count}");
    }

    private void RestoreRipeSlots(Dictionary data)
    {
        _ripeSlots.Clear();
        var savedOrder = data.TryGetValue("ripeSlots", out var saved) && saved.VariantType == Variant.Type.Array
            ? saved.AsGodotArray()
            : new Godot.Collections.Array();

        // Older saves lack maturity order. Keep these crops before any known newer ones.
        for (int slot = 0; slot < GetPlantSlotCount(); slot++)
        {
            if (!IsRipeSlot(slot)) continue;
            bool ordered = false;
            foreach (var entry in savedOrder)
            {
                if (entry.AsInt32() != slot) continue;
                ordered = true;
                break;
            }
            if (!ordered) _ripeSlots.Add(slot);
        }
        foreach (var entry in savedOrder)
        {
            int slot = entry.AsInt32();
            if (IsRipeSlot(slot) && !_ripeSlots.Contains(slot)) _ripeSlots.Add(slot);
        }
    }
    #endregion
}
