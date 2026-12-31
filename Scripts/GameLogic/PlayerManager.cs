// ============================================================
//  PlayerManager — 玩家数据管理（使用 SaveManager 的完整示例）
//
//  要参与存档只需要做三件事：
//   1. 实现 ISaveable 接口
//   2. 在 _Ready() 里 AddToGroup("Persist")
//   3. 写 GetSaveData() 和 LoadSaveData()
// ============================================================

using System;
using Godot;
using Godot.Collections;
using MyProject;

public partial class PlayerManager : Node, ISaveable
{  
    public static PlayerManager Instance { get; private set; }
    public string SaveKey => GetPath();
    public event Action GetItem;
    public event Action ImportantItemsChanged;
    public event Action<Array<int>> GetItem2;
    
    public event Action<Array<int>> GetTalent;
    public event Action EquipmentChanged;
    internal event Action<TrainStatType, int, int> BaseAttributeChanged;
    internal event Action<TrainStatType, int, int, int, int> ExperienceGained;
    internal event Action<int, int> HungerChanged;
    internal event Action<int> StateAcquired;

    // 三项属性对应的经验值。满 ExpMax 时，对应属性 +1 并清零。
    public const int ExpMax = 100;
    public const int MaxHunger = 3;
    internal const int SleepHungerCost = 1;
    private const int InitialHunger = 1;
   
    private static readonly int[] HungerStateIDs = new int[] { 5, 6, 7, 8 };
    //仓库
    private Dictionary<int, int> ItemDic = new Dictionary<int, int>();
    private readonly System.Collections.Generic.SortedSet<int> _importantItemIds = new();
   //天赋列表
    private Array<int> talentID = new Array<int>() {};
    private Dictionary<int,int> ItemArray=new Dictionary<int, int>() { };
   //测试数据
    private Array<int> stateArray = new Array<int>() { };
    //状态剩余天数表：key=状态ID，value=剩余天数（每日结算-1，归0移除）
    private Dictionary<int, int> StateTimeDic = new Dictionary<int, int>();
    // 槽位存储物品 ID，0 表示空槽。
    public int weaponID { get; private set; }
    public int clothesID { get; private set; }
    public int helmetID { get; private set; }
    public int ringID { get; private set; }

    private double hpBase = 100;
    private double maxHpBase = 100;
    private int strengthBase = 10;
    private int agilityBase = 10;
    private int intelligenceBase = 10;
    private int strength_exp = 0;
    private int agility_exp = 0;
    private int intelligence_exp = 0;
    private double exp_acq_rate = 1.0;
    private double _strengthExpBonusPercent;
    private double _agilityExpBonusPercent;
    private double _intelligenceExpBonusPercent;
    private double armor = 0;
    private double armorCapacityBonus;
    private int attack_limb_weight = 100;
    private int attack_head_weight = 100;
    private int attack_body_weight = 100;
    private int baseStamina = 10;
    private int exploreStamina = 10;
    private int maxBaseStamina = 10;
    private int maxexploreStamina = 10;
    // 背包装载能力（最大可携带物品种类数），需要接入存档
    private int bagNum = 20;
    private int hunger = InitialHunger;
    private int dmg = 0;
    private int armTime = 3;
    private int bodyTime = 2;
    private int headTime = 6;
    //各家具等级
    private int _workStationLevel = 1;
    private int _trainLevel = 1;
    private int _tentLevel = 1;
    private bool _workstationUnlocked = false;
    private bool _trainUnlocked = false;
    // 每次锻炼消耗的基地体力
    private const int TrainStaminaCost = 5;
    //玩家体力基础满值
    private const int PlayerStaminaBaseFull = 5;
    //各家具今日已锻炼次数
    private Dictionary<int, int> trainTimesDic = new Dictionary<int, int>();
    //制作等级
    private int playerMakeLevel=0;
    private int playerstaminacost=5;
    public double Hp {get{return Math.Min(hpBase + GetAddition(10001), MaxHp);}private set{}}
    public double MaxHp {get{return Math.Max(1, maxHpBase + GetAddition(10002));}private set{}}
    public int Strength {get{return strengthBase + GetAddition(10003);}private set{}}
    public int Agility {get{return agilityBase + GetAddition(10004);}private set{}}
    public int Intelligence {get{return intelligenceBase + GetAddition(10005);}private set{}}
    internal (int Strength, int Agility, int Intelligence) BaseAttributes =>
        (strengthBase, agilityBase, intelligenceBase);
    public int Strength_exp => GetDisplayedExperience(TrainStatType.Strength, strength_exp);
    public int Agility_exp => GetDisplayedExperience(TrainStatType.Agility, agility_exp);
    public int Intelligence_exp => GetDisplayedExperience(TrainStatType.Intelligence, intelligence_exp);
    public double Exp_acq_rate => 1.0 + GetSharedExperienceBonusPercent() / 100.0;
    public double Armor => Math.Clamp(armor + GetAddition(10010), 0, MaxArmor);
    public double MaxArmor => Math.Max(0, Math.Round(
        GetEquippedDefence(clothesID) + GetEquippedDefence(helmetID) + armorCapacityBonus + GetAddition(10011), 1));
    public int Attack_limb_weight {get{return attack_limb_weight + GetAddition(10012);}private set{}}
    public int Attack_head_weight {get{return attack_head_weight + GetAddition(10013);}private set{}}
    public int Attack_body_weight {get{return attack_body_weight + GetAddition(10014);}private set{}}
    public int BaseStamina {get{return baseStamina + GetAddition(10015);}private set{}}
    public int ExploreStamina {get{return exploreStamina + GetAddition(10016);}private set{}}
    public int MaxBaseStamina {get{return maxBaseStamina + GetAddition(10017);}private set{}}
    public int MaxexploreStamina {get{return maxexploreStamina + GetAddition(10018);}private set{}}
    public int BagNum {get{return bagNum;}private set{}}
    public int Hunger {get{return hunger + GetAddition(10019);}private set{}}
    public int IntelligenceMakeLevel => Intelligence / 10;
    public int MakeLevelBonus => playerMakeLevel + GetAddition(10020);
    public int PlayerMakeLevel => IntelligenceMakeLevel + MakeLevelBonus;
    public int TotalMakeLevel => WorkStationLevel + PlayerMakeLevel;
    public int ArmDmg { get { return dmg + GetAddition(10021); } private set { } }
    public int BodyDmg { get { return dmg + GetAddition(10022); } private set { } }
    public int HeadDmg { get { return dmg + GetAddition(10023); } private set { } }
    public int ArmTime { get { return armTime + GetAddition(10024); } private set { } }
    public int BodyTime { get { return bodyTime + GetAddition(10025); } private set { } }
    public int HeadTime { get { return headTime + GetAddition(10026); } private set { } }
    [Export] public int PrecisionChargeCapacity { get; set; } = 2;
    public int Playerstaminacost { get { return playerstaminacost + GetAddition(10027); } private set { } }

    public double GetWeaponDamage(Equip weapon) =>
        GetWeaponDamage(weapon, Strength, Agility, Intelligence);

    internal double GetEquipmentDefence(Equip equipment) =>
        equipment.Defence + Strength * equipment.StrongAdd + Agility * equipment.SpeedAdd + Intelligence * equipment.BrainAdd;

    private double GetEquippedDefence(int itemId) =>
        TryGetEquipment(itemId, out var equipment) ? GetEquipmentDefence(equipment) : 0;

    private static double GetWeaponDamage(Equip weapon, int strength, int agility, int intelligence) =>
        weapon.Damage + strength * weapon.StrongAdd + agility * weapon.SpeedAdd + intelligence * weapon.BrainAdd;

    public double GetBattleAttackDamage() =>
        CalculateBattleAttackDamage(TryGetEquipment(weaponID, out var weapon) ? weapon : null, Strength, Agility, Intelligence);

    internal static double CalculateBattleAttackDamage(Equip weapon, int strength, int agility, int intelligence) =>
        Math.Max(0, weapon?.Type == (int)EquipmentSlot.Weapon
            ? GetWeaponDamage(weapon, strength, agility, intelligence)
            : strength * Consts.UnarmedDamageMultiplier);

    public static bool TryGetEquipment(int itemId, out Equip equipment)
    {
        equipment = null;
        var config = ConfigManager.Instance;
        return config?.itemDic?.TryGetValue(itemId, out var item) == true
            && item.Type == 3
            && config.equipDic?.TryGetValue(item.EquipID, out equipment) == true
            && equipment.Type >= (int)EquipmentSlot.Weapon
            && equipment.Type <= (int)EquipmentSlot.Accessory;
    }

    public int GetEquippedItem(EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.Weapon => weaponID,
        EquipmentSlot.Armor => clothesID,
        EquipmentSlot.Helmet => helmetID,
        EquipmentSlot.Accessory => ringID,
        _ => 0
    };

    public bool CanEquipItem(int itemId, EquipmentSlot slot)
    {
        return TryGetEquipment(itemId, out var equipment)
            && equipment.Type == (int)slot
            && GetItemCount(itemId) > 0
            && GetEquippedItem(slot) != itemId;
    }

    public bool TryEquipItem(int itemId, EquipmentSlot slot)
    {
        if (!CanEquipItem(itemId, slot)) return false;

        int previous = GetEquippedItem(slot);
        ChangeInventoryCount(itemId, -1);
        if (previous != 0) ChangeInventoryCount(previous, 1);
        ChangeEquippedItem(slot, itemId);
        NotifyEquipmentChanged();
        return true;
    }

    public bool TryUnequipItem(EquipmentSlot slot, int itemId)
    {
        if (itemId == 0 || GetEquippedItem(slot) != itemId) return false;

        ChangeInventoryCount(itemId, 1);
        ChangeEquippedItem(slot, 0);
        NotifyEquipmentChanged();
        return true;
    }

    public void ClearEquipment()
    {
        double previousMaxArmor = MaxArmor;
        double previousArmor = Armor;
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            int itemId = GetEquippedItem(slot);
            if (itemId != 0) ChangeInventoryCount(itemId, 1);
            SetEquippedItem(slot, 0);
        }
        SetArmor(previousArmor + (MaxArmor - previousMaxArmor));
        NotifyEquipmentChanged();
    }

    private void ChangeEquippedItem(EquipmentSlot slot, int itemId)
    {
        double previousMaxArmor = MaxArmor;
        double previousArmor = Armor;
        SetEquippedItem(slot, itemId);
        SetArmor(previousArmor + (MaxArmor - previousMaxArmor));
    }

    private void SetEquippedItem(EquipmentSlot slot, int itemId)
    {
        switch (slot)
        {
            case EquipmentSlot.Weapon: weaponID = itemId; break;
            case EquipmentSlot.Armor: clothesID = itemId; break;
            case EquipmentSlot.Helmet: helmetID = itemId; break;
            case EquipmentSlot.Accessory: ringID = itemId; break;
        }
    }

    private void ChangeInventoryCount(int itemId, int change)
    {
        if (IsImportantItem(itemId))
        {
            if (change > 0 && _importantItemIds.Add(itemId))
                ImportantItemsChanged?.Invoke();
            return;
        }

        int count = GetItemCount(itemId) + change;
        if (count > 0) ItemDic[itemId] = count;
        else ItemDic.Remove(itemId);
    }

    private void NotifyEquipmentChanged()
    {
        EquipmentChanged?.Invoke();
        GetItem?.Invoke();
    }

    //增量计算：
    public void FillExplorationArmor()
    {
        SetArmor(MaxArmor);
        GetItem?.Invoke();
    }

    private void SetArmor(double value) =>
        armor = Math.Clamp(Math.Round(value, 1), 0, MaxArmor) - GetAddition(10010);

    private static bool IsCurrentStamina(int type) => type is 10015 or 10016 or 10027;

    public int GetAddition(int statetype)
        {
            int v = 0;
            //状态加成
            foreach (int id in stateArray)
            {
                if (!ConfigManager.Instance.stateDic.TryGetValue(id, out var state))
                    continue;

                var types = state.EffctType;
                var values = state.EffctNum;
                int effectCount = Math.Min(types?.Count ?? 0, values?.Count ?? 0);
                for (int i = 0; i < effectCount; i++)
                {
                    if (types[i] == statetype && (!IsCurrentStamina(statetype) || values[i] < 0))
                        v += values[i];
                }
            }
            //天赋加成
            foreach (var id in talentID)
            {
                if (!ConfigManager.Instance.talentDic.ContainsKey(id))
                {
                    GD.PrintErr($"[PlayerManager] 天赋ID不存在：{id}");
                    continue;
                }
                Talent talent = ConfigManager.Instance.talentDic[id];
                int addition = GetTalentStatAddition(talent, statetype);
                v += IsCurrentStamina(statetype) ? Math.Min(0, addition) : addition;
            }
            return v;
        }

    internal static int GetTalentStatAddition(Talent talent, int statetype) =>
        (statetype == talent.EffectType1 ? talent.EffectNum1 : 0) +
        (statetype == talent.EffectType2 ? talent.EffectNum2 : 0);

    private (double Hp, int HpBonus, double Armor, int BaseStamina, int ExploreStamina) CaptureResourceLimits() =>
        (MaxHp, GetAddition(10001), MaxArmor, MaxBaseStamina, MaxexploreStamina);

    private void ApplyResourceLimitChanges(
        (double Hp, int HpBonus, double Armor, int BaseStamina, int ExploreStamina) previous,
        bool restoringSave = false)
    {
        double maxHp = MaxHp;
        double hpChange = maxHp - previous.Hp;
        if (hpChange != 0)
        {
            double oldHp = Math.Min(hpBase + previous.HpBonus, previous.Hp);
            int hpBonus = GetAddition(10001);
            double minimum = hpChange < 0 && oldHp > 0 ? 1 : 0;
            double hpAfterLimitChange = Math.Clamp(oldHp + hpChange, minimum, maxHp);
            hpBase = Math.Clamp(hpAfterLimitChange + hpBonus - previous.HpBonus, 0, maxHp) - hpBonus;
        }

        double maxArmor = MaxArmor;
        if (maxArmor != previous.Armor)
            SetArmor(armor + GetAddition(10010) + (maxArmor - previous.Armor));

        // 状态按上限净变化结算，刷新同一状态不会再次补充体力。读档校准不发放增量。
        int baseChange = MaxBaseStamina - previous.BaseStamina;
        int exploreChange = MaxexploreStamina - previous.ExploreStamina;
        if (baseChange != 0 || exploreChange != 0)
            AdjustStaminaForLimits(restoringSave ? Math.Min(0, baseChange) : baseChange,
                restoringSave ? Math.Min(0, exploreChange) : exploreChange);
    }

    private void AdjustStaminaForLimits(int baseChange, int exploreChange)
    {
        baseStamina = Math.Clamp(BaseStamina + baseChange, 0, Math.Max(0, MaxBaseStamina)) - GetAddition(10015);
        exploreStamina = Math.Clamp(ExploreStamina + exploreChange, 0, Math.Max(0, MaxexploreStamina)) - GetAddition(10016);
    }

    //获得状态：状态唯一，重复获得时重置为初始天数而非叠加
    public void GetState(int ID)
    {
        if (IsHungerState(ID))
        {
            RefreshHungerState();
            return;
        }

        if (!ConfigManager.Instance.stateDic.TryGetValue(ID, out var state))
        {
            GD.PrintErr($"[PlayerManager] 状态ID不存在：{ID}");
            return;
        }
        if (IsStateBlocked(ID)) return;

        int previousDays = GetStateRemainingDays(ID);
        var previousLimits = CaptureResourceLimits();
        ApplyState(state);
        ApplyResourceLimitChanges(previousLimits);
        NotifyStatesChanged();
        if (GetStateRemainingDays(ID) > previousDays)
            StateAcquired?.Invoke(ID);
    }

    private void ApplyState(State state)
    {
        StateTimeDic[state.ID] = state.Time;
        if (!stateArray.Contains(state.ID))
            stateArray.Add(state.ID);

        RemoveBlockedStates(state);
    }

    private bool IsStateBlocked(int targetId)
    {
        foreach (int id in stateArray)
        {
            if (id != targetId && GetStateRemainingDays(id) > 0
                && ConfigManager.Instance.stateDic.TryGetValue(id, out var state)
                && state.RemoveState?.Contains(targetId) == true)
                return true;
        }
        return false;
    }

    private void RemoveBlockedStates(State state)
    {
        if (state.RemoveState == null) return;

        foreach (int targetId in state.RemoveState)
        {
            if (targetId != state.ID)
                RemoveActiveState(targetId);
        }
    }

    public void RemoveState(int ID)
    {
        if (IsHungerState(ID)) return;

        var previousLimits = CaptureResourceLimits();
        if (!RemoveActiveState(ID)) return;
        if (!stateArray.Contains(HungerStateIDs[hunger]))
            SyncHungerState();
        ApplyResourceLimitChanges(previousLimits);
        NotifyStatesChanged();
    }

    private bool RemoveActiveState(int id)
    {
        bool hadTimer = StateTimeDic.Remove(id);
        return stateArray.Remove(id) || hadTimer;
    }

    internal void OnDayAdvanced()
    {
        GD.Print("[PlayerManager] 完整一天结束，开始每日结算");
        // 先结算状态到期和锻炼次数，再扣饱食度并更新饱食状态。
        OnDayEnd();
        AddItem(10019, -SleepHungerCost);
    }

    //每日结算：所有状态剩余天数-1，归0时移除状态
    public void OnDayEnd()
    {
        //先拷贝keys，避免遍历时修改字典
        var keys = new Array<int>();
        foreach (var k in StateTimeDic.Keys) keys.Add(k);

        var expired = new Array<int>();
        foreach (var id in keys)
        {
            
            if (IsHungerState(id))
            {
                continue;
            }
            
            if (!StateTimeDic.ContainsKey(id))
            {
                continue;
            }
            StateTimeDic[id] -= 1;
            if (StateTimeDic[id] <= 0)
            {
                expired.Add(id);
            }
        }
        //移除过期状态
        var previousLimits = CaptureResourceLimits();
        foreach (var id in expired)
        {
            RemoveActiveState(id);

            if (ConfigManager.Instance.stateDic.ContainsKey(id))
            {
                GD.Print($"[PlayerManager] 状态到期移除：ID={id} ({ConfigManager.Instance.stateDic[id].Name})");
            }
            else
            {
                GD.PrintErr($"[PlayerManager] 状态到期移除：ID={id}（state.json 未配置，跳过名称打印）");
            }
        }

        if (expired.Count > 0 && !stateArray.Contains(HungerStateIDs[hunger]))
            SyncHungerState();
        ApplyResourceLimitChanges(previousLimits);

        //每日锻炼次数清零，新的一天从 0/x 开始
        bool trainTimesReset = trainTimesDic.Count > 0;
        if (trainTimesReset)
        {
            trainTimesDic.Clear();
            GD.Print("[PlayerManager] 每日锻炼次数已重置");
        }

        if (keys.Count > 0 || trainTimesReset)
        {
            NotifyStatesChanged();
        }

    }
    //只读访问：返回副本，外部无法修改内部数组
    public Array<int> GetStateArray()
    {
        var copy = new Array<int>();
        foreach (var id in stateArray) copy.Add(id);
        return copy;
    }
    public Array<int> GetTalentID()
    {
        var copy = new Array<int>();
        foreach (var id in talentID) copy.Add(id);
        return copy;
    }

    //获得天赋
    public void AddTalent(int ID)
    {
        if (!ConfigManager.Instance.talentDic.ContainsKey(ID))
        {
            GD.PrintErr($"[PlayerManager] 天赋ID不存在：{ID}");
            return;
        }
        if (talentID.Contains(ID))
        {
            GD.Print($"[PlayerManager] 已拥有天赋：ID={ID}，跳过重复添加");
            return;
        }
        int previousBase = MaxBaseStamina;
        int previousExplore = MaxexploreStamina;
        talentID.Add(ID);
        AdjustStaminaForLimits(Math.Max(0, MaxBaseStamina - previousBase),
            Math.Max(0, MaxexploreStamina - previousExplore));
        GameManager.Instance?.Today.Talents.Add(ID);
        
        GetItem?.Invoke();
        //通知UI重建天赋标签列表
        GetTalent?.Invoke(GetTalentID());
    }

    /// <summary>
    /// 新游戏开局重置并装配初始天赋（不计入当日探索收获列表）。
    /// </summary>
    public void ResetTalentsForNewGame(System.Collections.Generic.IEnumerable<int> initialTalentIds)
    {
        int previousBase = MaxBaseStamina;
        int previousExplore = MaxexploreStamina;
        talentID.Clear();
        var dic = ConfigManager.Instance?.talentDic;
        if (initialTalentIds != null && dic != null)
        {
            foreach (int id in initialTalentIds)
            {
                if (dic.ContainsKey(id) && !talentID.Contains(id))
                    talentID.Add(id);
            }
        }
        AdjustStaminaForLimits(Math.Max(0, MaxBaseStamina - previousBase),
            Math.Max(0, MaxexploreStamina - previousExplore));
        GetItem?.Invoke();
        GetTalent?.Invoke(GetTalentID());
    }

    
    public int GetItemCount(int id)
    {
        if (_importantItemIds.Contains(id)) return 1;
        return ItemDic.ContainsKey(id) ? ItemDic[id] : 0;
    }

    public Array<int> GetImportantItemIds() => new(_importantItemIds);

    private static bool IsImportantItem(int id) =>
        ConfigManager.Instance?.itemDic?.TryGetValue(id, out var item) == true && item.IsImportant == 1;

    //判断是否持有足够数量的物品
    public bool HasItem(int id, int amount = 1)
    {
        return GetItemCount(id) >= amount;
    }

    //移除物品：仅处理物品（id<=10000），属性增减请用 AddItem
    
    public void RemoveItem(int id, int amount)
    {
        if (id > 10000) return;
        if (amount <= 0) return;
        if (!ItemDic.ContainsKey(id)) return;
        ChangeInventoryCount(id, -amount);
        GetItem?.Invoke();
    }

    //返回当前所有物品ID的副本列表
    public Array<int> GetAllItemIDs()
    {
        var copy = new Array<int>();
        foreach (var id in ItemDic.Keys) copy.Add(id);
        return copy;
    }

    public int WorkStationLevel => _workStationLevel;
    public int TrainLevel => _trainLevel;
    public int TentLevel => _tentLevel;
    public bool WorkstationUnlocked => _workstationUnlocked;
    public bool TrainUnlocked => _trainUnlocked;
    public void SetWorkstationUnlocked(bool value)
    {
        _workstationUnlocked = value;
        if (value) _workStationLevel = Math.Max(2, _workStationLevel);
        GetItem?.Invoke();
    }
    public void SetTrainUnlocked(bool value)
    {
        _trainUnlocked = value;
        if (value) _trainLevel = Math.Max(2, _trainLevel);
        GetItem?.Invoke();
    }
    public void SetWorkStationLevel(int level)
    {
        _workStationLevel = Math.Max(_workstationUnlocked ? 2 : 1, level);
        GetItem?.Invoke();
    }
    public void SetTrainLevel(int level)
    {
        _trainLevel = Math.Max(_trainUnlocked ? 2 : 1, level);
        GetItem?.Invoke();
    }
    public void SetTentLevel(int level)
    {
        bool upgrading = level > _tentLevel;
        _tentLevel = Mathf.Max(1, level);
        UpdateTentStaminaLimits(upgrading);
        GetItem?.Invoke();
    }

    private RoofTent FindTentConfig() =>
        ConfigManager.Instance?.roofTentList?.Find(tent => tent.Level == _tentLevel);

    private void UpdateTentStaminaLimits(bool upgrading = false)
    {
        var tent = FindTentConfig();
        if (tent == null) return;

        int baseGain = upgrading ? Math.Max(0, tent.RoofStamina - maxBaseStamina) : 0;
        int exploreGain = upgrading ? Math.Max(0, tent.ExploreStamina - maxexploreStamina) : 0;
        maxBaseStamina = tent.RoofStamina;
        maxexploreStamina = tent.ExploreStamina;
        AdjustStaminaForLimits(baseGain, exploreGain);
    }
    //通知UI刷新
    public void NotifyChanged()
    {
        GetItem?.Invoke();
    }


    

    public int MaxTrainTimes => ConfigManager.Instance?.roofTrainDic?.TryGetValue(TrainLevel, out var level) == true
        ? Math.Max(0, level.MaxTrainTimes) : 0;

    //返回指定家具今日已锻炼次数
    public int GetTrainTimes(int furnitureID)
    {
        return trainTimesDic.ContainsKey(furnitureID) ? trainTimesDic[furnitureID] : 0;
    }

    //记录一次锻炼
    public void AddTrainTimes(int furnitureID)
    {
        int used = GetTrainTimes(furnitureID);
        if (used >= MaxTrainTimes) return;
        trainTimesDic[furnitureID] = used + 1;
        GetItem?.Invoke();
    }

    //锻炼体力是否充足
    public bool CanConsumeTrainStamina => BaseStamina >= TrainStaminaCost;

    public int TrainStaminaCostValue => TrainStaminaCost;

    public bool TryConsumeTrainStamina()
    {
        if (!CanConsumeTrainStamina) return false;
        baseStamina -= TrainStaminaCost;
        GetItem?.Invoke();
        return true;
    }

    //探索时扣探索体力：够扣返回true，不够返回false（快速搜索-1、仔细搜索-2）
    internal bool CanAffordExploreStamina(int cost) => ExploreStamina >= cost && exploreStamina >= cost;

    public bool CostExploreStamina(int cost)
    {
        if (!CanAffordExploreStamina(cost)) return false;
        exploreStamina -= cost;
        GetItem?.Invoke();
        return true;
    }

    internal void RestInSafeHouse()
    {
        int staminaBonus = GetAddition(10016);
        exploreStamina = Math.Min(MaxexploreStamina - staminaBonus,
            exploreStamina + Consts.SafeHouseExploreStaminaRecovery);
        double recovery = MaxHp * Consts.SafeHouseHealthRecovery;
        hpBase = Math.Min(MaxHp, Math.Round(Hp + recovery, 1)) - GetAddition(10001);
        GetItem?.Invoke();
    }

    public double SleepRefillAll()
    {
        double beforeHealing = Hp;
        playerstaminacost = Math.Max(playerstaminacost, PlayerStaminaBaseFull);

        var tent = FindTentConfig();
        if (tent != null)
        {
            maxBaseStamina = tent.RoofStamina;
            maxexploreStamina = tent.ExploreStamina;
            baseStamina = tent.RoofStamina - GetAddition(10015);
            exploreStamina = tent.ExploreStamina - GetAddition(10016);
            if (tent.HpRecover > 0)
            {
                double maximum = MaxHp;
                double recovered = Math.Round(Hp + maximum * (tent.HpRecover / 100.0), 1);
                hpBase = Math.Min(maximum, recovered) - GetAddition(10001);
            }
        }
        else
        {
            baseStamina = Math.Max(baseStamina, MaxBaseStamina);
            exploreStamina = Math.Max(exploreStamina, MaxexploreStamina);
        }
        double recoveredHp = Math.Max(0, Hp - beforeHealing);
        GetItem?.Invoke();
        return recoveredHp;
    }
    
    public enum TrainStatType
    {
        Strength = 0,
        Agility = 1,
        Intelligence = 2
    }

    private double GetSharedExperienceBonusPercent() =>
        Math.Round((exp_acq_rate - 1.0) * 100.0, 10) + GetExperienceEfficiencyAddition(10009);

    internal double GetAttributeExperienceBonusPercent(TrainStatType type) => type switch
    {
        TrainStatType.Strength => _strengthExpBonusPercent + GetExperienceEfficiencyAddition(10028),
        TrainStatType.Agility => _agilityExpBonusPercent + GetExperienceEfficiencyAddition(10029),
        TrainStatType.Intelligence => _intelligenceExpBonusPercent + GetExperienceEfficiencyAddition(10030),
        _ => 0
    };

    private int GetExperienceEfficiencyAddition(int effectId)
    {
        int bonus = GetAddition(effectId);
        foreach (var slot in Enum.GetValues<EquipmentSlot>())
        {
            if (TryGetEquipment(GetEquippedItem(slot), out var equipment) && equipment.EffectType == effectId)
                bonus += equipment.EffectNum;
        }
        return bonus;
    }

    internal double GetSharedTrainingBonusPercent(int trainLevel)
    {
        var levels = ConfigManager.Instance?.roofTrainDic;
        int facilityBonus = levels != null && levels.TryGetValue(trainLevel, out var level) ? level.ExpAdd : 0;
        return Intelligence * Consts.expPerIntellect + facilityBonus + GetSharedExperienceBonusPercent();
    }

    internal int PreviewTrainingExperience(TrainStatType type)
    {
        double bonus = GetSharedTrainingBonusPercent(TrainLevel) + GetAttributeExperienceBonusPercent(type);
        return (int)Math.Round(ScaleExperience(Consts.trainExp, bonus));
    }

    private static double ScaleExperience(double amount, double bonusPercent) =>
        amount * Math.Max(0, 100.0 + bonusPercent) / 100.0;

    private int GetDisplayedExperience(TrainStatType type, int storedExperience)
    {
        double bonus = GetSharedExperienceBonusPercent() + GetAttributeExperienceBonusPercent(type);
        return (int)(storedExperience + ScaleExperience(GetAddition(10006 + (int)type), bonus));
    }

    internal int GainExperienceFromEffect(int effectId, double amount)
    {
        if (amount <= 0) return 0;

        var type = (TrainStatType)(effectId - 10006);
        double bonus = GetSharedExperienceBonusPercent() + GetAttributeExperienceBonusPercent(type);
        int gained = (int)ScaleExperience(amount, bonus);
        GrantExperience(type, gained);
        return gained;
    }

    internal int GainTrainExp(TrainStatType type)
    {
        int gained = PreviewTrainingExperience(type);
        GrantExperience(type, gained);
        return gained;
    }

    private void LevelUpFromExperience(TrainStatType type)
    {
        if (GameManager.Instance is { } game)
            game.Today.AttributeGains[(int)type]++;
        AddItem(10003 + (int)type, 1);
    }

    private void GrantExperience(TrainStatType type, int amount)
    {
        if (amount <= 0) return;
        switch (type)
        {
            case TrainStatType.Strength:
                AddExperienceToAttribute(type, ref strength_exp, amount);
                break;
            case TrainStatType.Agility:
                AddExperienceToAttribute(type, ref agility_exp, amount);
                break;
            case TrainStatType.Intelligence:
                AddExperienceToAttribute(type, ref intelligence_exp, amount);
                break;
        }
        GetItem?.Invoke();
    }

    private void AddExperienceToAttribute(TrainStatType type, ref int experience, int amount)
    {
        int before = GetDisplayedExperience(type, experience);
        experience += amount;
        int levelUps = 0;
        while (experience >= ExpMax)
        {
            experience -= ExpMax;
            levelUps++;
            LevelUpFromExperience(type);
        }
        int after = GetDisplayedExperience(type, experience);
        ExperienceGained?.Invoke(type, before, after, amount, levelUps);
    }

    //获取指定状态的剩余天数
   
    public int GetStateRemainingDays(int stateID)
    {
        if (StateTimeDic.ContainsKey(stateID))
        {
            return StateTimeDic[stateID];
        }
        return 0;
    }
    private static bool IsHungerState(int id) => System.Array.IndexOf(HungerStateIDs, id) >= 0;

    private void SyncHungerState()
    {
        int targetId = HungerStateIDs[hunger];
        if (ConfigManager.Instance?.stateDic.TryGetValue(targetId, out var state) != true)
        {
            GD.PrintErr($"[PlayerManager] 无法同步饱食状态：状态表找不到 ID={targetId}");
            return;
        }

        // 旧档中的状态列表和计时表可能不一致，分别清理后再添加唯一的饱食状态。
        for (int i = stateArray.Count - 1; i >= 0; i--)
        {
            if (IsHungerState(stateArray[i])) stateArray.RemoveAt(i);
        }
        foreach (int id in HungerStateIDs) StateTimeDic.Remove(id);

        if (!IsStateBlocked(targetId))
            ApplyState(state);
    }

    internal void ResetHungerForNewGame()
    {
        hunger = InitialHunger;
        RefreshHungerState();
    }

    internal void InitializeExploreStaminaForNewGame()
    {
        var tent = FindTentConfig();
        if (tent == null) return;

        maxexploreStamina = tent.ExploreStamina;
        exploreStamina = tent.ExploreStamina - GetAddition(10016);
        GetItem?.Invoke();
    }

    private void RefreshHungerState()
    {
        var previousLimits = CaptureResourceLimits();
        SyncHungerState();
        ApplyResourceLimitChanges(previousLimits);
        NotifyStatesChanged();
    }

    private void NotifyStatesChanged()
    {
        GetItem?.Invoke();
        GetItem2?.Invoke(stateArray);
    }

    // 经验升级和直接加点共用此入口。状态、天赋及饱食度只影响面板总值。
    private void ChangeBaseAttribute(TrainStatType type, ref int value, int amount)
    {
        if (amount == 0) return;
        int before = value;
        value += amount;
        // 保留扣点记录，动效按同一轮结算的净增长合并显示。
        BaseAttributeChanged?.Invoke(type, before, value);
    }

    //增加基础属性值
    public void AddItem(int id, double amount) => AddItem(id, amount, showPickup: true);

    internal void AddItem(int id, double amount, bool showPickup)
    {   
        if (IsCurrentStamina(id) && amount > 0) return;

        //加属性
        if(id>10000){
        switch (id)
        {
            case 10001:
                // 保留一位小数
                hpBase = Math.Round(Math.Clamp(hpBase + amount, 0, MaxHp), 1);
                break;
            case 10002:
                maxHpBase += amount;
                // 最大生命值变化后，当前生命值不能超过新上限
                hpBase = Math.Min(hpBase, MaxHp);
                break;
            case 10003:
                ChangeBaseAttribute(TrainStatType.Strength, ref strengthBase, (int)amount);
                break;
            case 10004:
                ChangeBaseAttribute(TrainStatType.Agility, ref agilityBase, (int)amount);
                break;
            case 10005:
                ChangeBaseAttribute(TrainStatType.Intelligence, ref intelligenceBase, (int)amount);
                break;
            case 10006:
            case 10007:
            case 10008:
                GainExperienceFromEffect(id, amount);
                return;
            case 10009:
                exp_acq_rate += amount / 100.0;
                break;
            case 10010:
                SetArmor(Armor + amount);
                break;
            case 10011:
                armorCapacityBonus += amount;
                SetArmor(Armor);
                break;
            case 10012:
                attack_limb_weight += (int)amount;
                break;
            case 10013:
                attack_head_weight += (int)amount;
                break;
            case 10014:
                attack_body_weight += (int)amount;
                break;
            case 10015:
                baseStamina = Mathf.Clamp(baseStamina + (int)amount, 0, MaxBaseStamina);
                break;
            case 10016:
                exploreStamina = Mathf.Clamp(exploreStamina + (int)amount, 0, MaxexploreStamina);
                break;
            case 10017:
                maxBaseStamina += (int)amount;
                AdjustStaminaForLimits(Math.Max(0, (int)amount), 0);
                break;
            case 10018:
                maxexploreStamina += (int)amount;
                AdjustStaminaForLimits(0, Math.Max(0, (int)amount));
                break;
            case 10019:
            {
                int before = Mathf.Clamp(Hunger, 0, MaxHunger);
                hunger = Mathf.Clamp(hunger + (int)amount, 0, MaxHunger);
                RefreshHungerState();
                int after = Mathf.Clamp(Hunger, 0, MaxHunger);
                if (before != after)
                    HungerChanged?.Invoke(before, after);
                return;
            }
            case 10020:
                playerMakeLevel += (int)amount;
                break;
            case 10021:
                dmg += (int)amount;
                break;
            case 10022:
                dmg += (int)amount;
                break;
            case 10023:
                dmg += (int)amount;
                break;
            case 10024:
                armTime += (int)amount;
                break;
            case 10025:
                bodyTime += (int)amount;
                break;
            case 10026:
                headTime += (int)amount;
                break;
            case 10027:
                playerstaminacost = Mathf.Clamp(playerstaminacost + (int)amount, 0, PlayerStaminaBaseFull);
                break;
            case 10028:
                _strengthExpBonusPercent += amount;
                break;
            case 10029:
                _agilityExpBonusPercent += amount;
                break;
            case 10030:
                _intelligenceExpBonusPercent += amount;
                break;
                
            default:

                break;
            }           
        }
        // 加物品
        else
        {
            int change = (int)amount;
            int before = GetItemCount(id);
            ChangeInventoryCount(id, change);
            int gained = GetItemCount(id) - before;
            if (showPickup && gained > 0)
                UIManager.Instance?.ShowItemPickup(id, gained);
        }
        GetItem?.Invoke();
    }
    public override void _Ready()
    {
        if (Instance != null)
        {
            GD.PrintErr("[PlayerManager] 单例已存在，重复创建！");
            QueueFree();
            return;
        }
        Instance = this;
        AddToGroup("Save");
        CallDeferred(nameof(DeferredInitHungerState));
    }

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }

    internal void InitializeStartingInventory()
    {
        ItemDic.Clear();
        _importantItemIds.Clear();

        ItemDic[240] = 1;
        ItemDic[313] = 2;
        ItemDic[309] = 2;
        ItemDic[524] = 1;

        // 开局穿戴的装备单独放在装备栏。
        if (TryGetEquipment(4, out var weapon) && weapon.Type == (int)EquipmentSlot.Weapon)
            ChangeEquippedItem(EquipmentSlot.Weapon, 4);
        if (TryGetEquipment(5, out var armorItem) && armorItem.Type == (int)EquipmentSlot.Armor)
            ChangeEquippedItem(EquipmentSlot.Armor, 5);

        ImportantItemsChanged?.Invoke();
        NotifyEquipmentChanged();
    }

    internal void GrantAllItems(int amount)
    {
        foreach (int itemId in ConfigManager.Instance.itemDic.Keys)
            ChangeInventoryCount(itemId, amount);

        GetItem?.Invoke();
    }

    private void DeferredInitHungerState()
    {
        if (ConfigManager.Instance == null)
        {
            GD.PrintErr("[PlayerManager] ConfigManager 未就绪，饥饿状态初始化失败");
            return;
        }
        UpdateTentStaminaLimits();
        RefreshHungerState();
    }
    public override void _Process(double delta)
    {
        if (Input.IsActionJustPressed("ui_accept") && GetViewport().GuiGetFocusOwner() is not LineEdit
            && UIManager.Instance?.IsNightSummaryVisible != true
            && UIManager.Instance?.IsFirstItemVisible != true)
        {
            //测试
            AddItem(1,5);
            AddItem(2,5);
            AddItem(3,5);
            AddItem(4,5);
            AddItem(5,5);
            AddItem(6,5);
            AddItem(7,5);
            AddItem(8,5);
            AddItem(9,5);
            AddItem(10001, -15);
            AddItem(10002, 20);
            AddItem(10003, 10);
            // // 经验获取效率测试
            // AddItem(10009, 10);
            // GetState(2);
            AddItem(10019, -1);
            // baseStamina = Math.Min(baseStamina + 5, MaxBaseStamina);
            AddItem(10020,3);
            AddTalent(7);
            GameManager.Instance.AdvanceTime();
        }
    }
    #region 存档相关
    public Dictionary GetSaveData()
    {
        // 存私有 base 字段（基础值，不含 GetAddition 加成）。
        // 加成由 stateArray 单独存档，读档后 getter 自动重新计算，避免重复叠加。
        return new Dictionary
        {
            { "hpBase", hpBase},
            { "maxHpBase", maxHpBase},
            { "strengthBase", strengthBase},
            { "agilityBase", agilityBase},
            { "intelligenceBase", intelligenceBase},
            { "strength_exp", strength_exp},
            { "agility_exp", agility_exp},
            { "intelligence_exp", intelligence_exp},
            { "ItemArray", ItemArray},
            { "ItemDic",ItemDic},
            { "importantItemIds", GetImportantItemIds() },
            { nameof(weaponID), weaponID },
            { nameof(clothesID), clothesID },
            { nameof(helmetID), helmetID },
            { nameof(ringID), ringID },
            { "talentID", talentID },
            { "stateArray", stateArray},
            { "stateTimeDic", StateTimeDic},
            {"exp_acq_rate", exp_acq_rate},
            {nameof(_strengthExpBonusPercent), _strengthExpBonusPercent},
            {nameof(_agilityExpBonusPercent), _agilityExpBonusPercent},
            {nameof(_intelligenceExpBonusPercent), _intelligenceExpBonusPercent},
            {"armor", armor},
            {"armorCapacityBonus", armorCapacityBonus},
            {"attack_limb_weight", attack_limb_weight},
            {"attack_head_weight", attack_head_weight},
            {"attack_body_weight", attack_body_weight},
            {"baseStamina", baseStamina},
            {"exploreStamina", exploreStamina},
            {"maxBaseStamina", maxBaseStamina},
            {"maxexploreStamina", maxexploreStamina},
            {"bagNum", bagNum},
            {"hunger",hunger},
            { "dmg", dmg},
            { "armTime", armTime},
            { "bodyTime", bodyTime},
            { "headTime", headTime},
            {"playerMakeLevel",playerMakeLevel},
            {"playerstaminacost",playerstaminacost},
            { "trainTimesDic", trainTimesDic},
            { "workStationLevel", _workStationLevel},
            { "trainLevel", _trainLevel},
            { "tentLevel", _tentLevel},
            { "workstationUnlocked", _workstationUnlocked},
            { "trainUnlocked", _trainUnlocked}
        };
    }
    public void LoadSaveData(Dictionary data)
    {
        // 直接赋值私有 base 字段（属性 set 是空实现，赋给属性会失效）。
        // key 与 GetSaveData 一一对应；缺字段时回退到字段默认初始值。
        hpBase              = Tools.LoadDouble(data, "hpBase",        100);
        maxHpBase           = Tools.LoadDouble(data, "maxHpBase",     100);
        strengthBase        = data.ContainsKey("strengthBase")        ? (int)data["strengthBase"]        : 10;
        agilityBase         = data.ContainsKey("agilityBase")         ? (int)data["agilityBase"]         : 10;
        intelligenceBase    = data.ContainsKey("intelligenceBase")    ? (int)data["intelligenceBase"]    : 10;
        strength_exp        = data.ContainsKey("strength_exp")        ? (int)data["strength_exp"]        : 0;
        agility_exp         = data.ContainsKey("agility_exp")         ? (int)data["agility_exp"]         : 0;
        intelligence_exp    = data.ContainsKey("intelligence_exp")    ? (int)data["intelligence_exp"]    : 0;
        exp_acq_rate = Tools.LoadDouble(data, "exp_acq_rate", 1.0);
        _strengthExpBonusPercent = Tools.LoadDouble(data, nameof(_strengthExpBonusPercent), 0);
        _agilityExpBonusPercent = Tools.LoadDouble(data, nameof(_agilityExpBonusPercent), 0);
        _intelligenceExpBonusPercent = Tools.LoadDouble(data, nameof(_intelligenceExpBonusPercent), 0);
        armor               = Tools.LoadDouble(data, "armor",         0);
        bool legacyArmor = !data.ContainsKey("armorCapacityBonus");
        armorCapacityBonus = legacyArmor
            ? Tools.LoadDouble(data, "max_armor", 100) - 100
            : Tools.LoadDouble(data, "armorCapacityBonus", 0);
        attack_limb_weight  = data.ContainsKey("attack_limb_weight")  ? (int)data["attack_limb_weight"]  : 100;
        attack_head_weight  = data.ContainsKey("attack_head_weight")  ? (int)data["attack_head_weight"]  : 100;
        attack_body_weight  = data.ContainsKey("attack_body_weight")  ? (int)data["attack_body_weight"]  : 100;
        baseStamina         = data.ContainsKey("baseStamina")         ? (int)data["baseStamina"]         : 10;
        exploreStamina      = data.ContainsKey("exploreStamina")      ? (int)data["exploreStamina"]      : 10;
        maxBaseStamina      = data.ContainsKey("maxBaseStamina")      ? (int)data["maxBaseStamina"]      : 10;
        maxexploreStamina   = data.ContainsKey("maxexploreStamina")   ? (int)data["maxexploreStamina"]   : 10;
        bagNum              = data.ContainsKey("bagNum")              ? (int)data["bagNum"]              : 20;
        hunger = Mathf.Clamp(data.ContainsKey("hunger") ? (int)data["hunger"] : MaxHunger, 0, MaxHunger);
        dmg      = data.ContainsKey("dmg")      ? (int)data["dmg"]      : 0;
        armTime  = data.ContainsKey("armTime")  ? (int)data["armTime"]  : 3;
        bodyTime = data.ContainsKey("bodyTime") ? (int)data["bodyTime"] : 2;
        headTime = data.ContainsKey("headTime") ? (int)data["headTime"] : 6;
        // ItemArray = data.ContainsKey("ItemArray") ? (Array<int>)data["ItemArray"] : new Array<int>{1,2};
        // JSON 序列化后字典 key 会变成 string，需手动转回 int，并过滤数量为0的物品
        ItemDic = new Dictionary<int, int>();
        _importantItemIds.Clear();
        if (data.TryGetValue("importantItemIds", out var savedImportantItems))
        {
            foreach (var value in savedImportantItems.AsGodotArray())
            {
                int id = value.AsInt32();
                if (IsImportantItem(id)) _importantItemIds.Add(id);
            }
        }
        if (data.ContainsKey("ItemDic"))
        {
            var rawDic = data["ItemDic"].AsGodotDictionary();
            foreach (var key in rawDic.Keys)
            {
                int itemID = key.VariantType == Variant.Type.Int ? key.AsInt32() : int.Parse(key.AsString());
                int count = (int)rawDic[key];
                if (count <= 0) continue;
                // 兼容工具已进入普通库存的旧存档。
                if (IsImportantItem(itemID)) _importantItemIds.Add(itemID);
                else ItemDic[itemID] = count;
            }
        }

        weaponID = LoadEquippedItem(data, nameof(weaponID), EquipmentSlot.Weapon);
        clothesID = LoadEquippedItem(data, nameof(clothesID), EquipmentSlot.Armor);
        helmetID = LoadEquippedItem(data, nameof(helmetID), EquipmentSlot.Helmet);
        ringID = LoadEquippedItem(data, nameof(ringID), EquipmentSlot.Accessory);

        talentID  = data.ContainsKey("talentID")  ? (Array<int>)data["talentID"]            : new Array<int> { };
        stateArray = data.ContainsKey("stateArray") ? (Array<int>)data["stateArray"]        : new Array<int> { };

        // StateTimeDic 同样处理 key 类型问题
        StateTimeDic = new Dictionary<int, int>();
        if (data.ContainsKey("stateTimeDic"))
        {
            var rawDic = data["stateTimeDic"].AsGodotDictionary();
            foreach (var key in rawDic.Keys)
            {
                int stateID = key.VariantType == Variant.Type.Int ? key.AsInt32() : int.Parse(key.AsString());
                StateTimeDic[stateID] = (int)rawDic[key];
            }
        }
        var previousLimits = CaptureResourceLimits();
        // 读入旧档后，清掉与仍在持续的免疫状态同时存在的目标状态。
        foreach (int id in GetStateArray())
        {
            if (GetStateRemainingDays(id) > 0 && ConfigManager.Instance.stateDic.TryGetValue(id, out var state))
                RemoveBlockedStates(state);
        }

        playerstaminacost=data.ContainsKey("playerstaminacost") ? (int)data["playerstaminacost"] : 5;

        // trainTimesDic 同样处理 key 类型问题
        trainTimesDic = new Dictionary<int, int>();
        if (data.ContainsKey("trainTimesDic"))
        {
            var rawDic = data["trainTimesDic"].AsGodotDictionary();
            foreach (var key in rawDic.Keys)
            {
                int trainID = key.VariantType == Variant.Type.Int ? key.AsInt32() : int.Parse(key.AsString());
                trainTimesDic[trainID] = (int)rawDic[key];
            }
        }

        // 家具等级与解锁状态
        _workstationUnlocked = data.ContainsKey("workstationUnlocked") && (bool)data["workstationUnlocked"];
        _trainUnlocked = data.ContainsKey("trainUnlocked") && (bool)data["trainUnlocked"];
        _workStationLevel = Math.Max(_workstationUnlocked ? 2 : 1,
            data.TryGetValue("workStationLevel", out var savedWorkstationLevel) ? savedWorkstationLevel.AsInt32() : 1);
        _trainLevel = Math.Max(_trainUnlocked ? 2 : 1,
            data.TryGetValue("trainLevel", out var savedTrainLevel) ? savedTrainLevel.AsInt32() : 1);
        _tentLevel = data.ContainsKey("tentLevel") ? Mathf.Max(1, (int)data["tentLevel"]) : 1;
        UpdateTentStaminaLimits();

        SyncHungerState();
        ApplyResourceLimitChanges(previousLimits, restoringSave: true);
        SetArmor(legacyArmor ? MaxArmor : Armor);

        GD.Print($"[PlayerManager] 数据恢复完成：HP={Hp}/{MaxHp}, Str={Strength}({strength_exp}/{ExpMax}), Agi={Agility}({agility_exp}/{ExpMax}), Int={Intelligence}({intelligence_exp}/{ExpMax})");
        GD.Print($"[诊断] 读档后仓库物品种类={ItemDic.Count}，ID1数量={GetItemCount(1)}");

        // 延迟校准：确保所有加成生效后，体力值不超过上限
        CallDeferred(nameof(ClampAllStamina));
        NotifyEquipmentChanged();
        ImportantItemsChanged?.Invoke();
        GetItem2?.Invoke(stateArray);
    }

    private int LoadEquippedItem(Dictionary data, string key, EquipmentSlot slot)
    {
        int itemId = data.TryGetValue(key, out var value) ? value.AsInt32() : 0;
        if (TryGetEquipment(itemId, out var equipment) && equipment.Type == (int)slot)
            return itemId;

        // 配置调整导致旧装备不再匹配槽位时，将仍存在的物品退回仓库。
        if (itemId > 0 && ConfigManager.Instance.itemDic.ContainsKey(itemId))
            ChangeInventoryCount(itemId, 1);
        return 0;
    }

    /// <summary>校准值，确保不超过各自上限</summary>
    private void ClampAllStamina()
    {
        bool changed = false;
        int maxBase = MaxBaseStamina;
        if (baseStamina > maxBase)
        {
            baseStamina = maxBase;
            changed = true;
            GD.Print($"[PlayerManager] 读档校准：基地体力超出上限，已修正为 {maxBase}");
        }
        int maxExplore = MaxexploreStamina;
        if (exploreStamina > maxExplore)
        {
            exploreStamina = maxExplore;
            changed = true;
            GD.Print($"[PlayerManager] 读档校准：探索体力超出上限，已修正为 {maxExplore}");
        }
        if (playerstaminacost > PlayerStaminaBaseFull)
        {
            playerstaminacost = PlayerStaminaBaseFull;
            changed = true;
            GD.Print($"[PlayerManager] 读档校准：锻炼体力超出上限，已修正为 {PlayerStaminaBaseFull}");
        }
        if (changed)
        {
            GetItem?.Invoke();
        }
    }
    #endregion
}
