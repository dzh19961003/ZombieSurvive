using MyProject;

internal enum InventoryItemSource
{
    Warehouse,
    ExplorationBag,
    BattleBag
}

internal sealed class InventoryItemActions
{
    private readonly InventoryItemSource source;
    internal int TemporaryMedicineId { get; private set; }
    internal string StockLabel => source == InventoryItemSource.Warehouse ? "库存" : "背包";

    internal InventoryItemActions(InventoryItemSource source, int temporaryMedicineId = 0)
    {
        this.source = source;
        if (source == InventoryItemSource.BattleBag && temporaryMedicineId > 0
            && ConfigManager.Instance.itemDic.TryGetValue(temporaryMedicineId, out var item)
            && IsHealingMedicine(item))
            TemporaryMedicineId = temporaryMedicineId;
    }

    internal int GetCount(int itemId)
    {
        if (source == InventoryItemSource.Warehouse)
            return PlayerManager.Instance.GetItemCount(itemId);

        return GameManager.Instance.GetBagItemCount(itemId) + (itemId == TemporaryMedicineId ? 1 : 0);
    }

    internal bool CanUse(MyProject.Item item)
    {
        if (GetCount(item.ID) <= 0)
            return false;

        var player = PlayerManager.Instance;
        return item.Type switch
        {
            1 => source != InventoryItemSource.BattleBag
                && (item.Num == 0 || (IsFillingFood(item) && player.Hunger < PlayerManager.MaxHunger)),
            2 => IsHealingMedicine(item) && player.Hp < player.MaxHp,
            3 => source == InventoryItemSource.Warehouse
                && PlayerManager.TryGetEquipment(item.ID, out var equipment)
                && player.CanEquipItem(item.ID, (EquipmentSlot)equipment.Type),
            _ => false
        };
    }

    internal bool IsWarehouseFoodBlockedByFullness(MyProject.Item item) =>
        source == InventoryItemSource.Warehouse && IsFillingFood(item)
        && PlayerManager.Instance.Hunger >= PlayerManager.MaxHunger && GetCount(item.ID) > 0;

    internal bool TryUse(MyProject.Item item)
    {
        if (!CanUse(item)) return false;

        var player = PlayerManager.Instance;
        if (item.Type == 3)
            return PlayerManager.TryGetEquipment(item.ID, out var equipment)
                && player.TryEquipItem(item.ID, (EquipmentSlot)equipment.Type);

        if (source == InventoryItemSource.Warehouse)
            player.RemoveItem(item.ID, 1);
        else if (item.ID == TemporaryMedicineId)
            TemporaryMedicineId = 0;
        else if (GameManager.Instance.RemoveBagItem(item.ID, 1) != 1)
            return false;

        // 咖啡、茶等只施加状态，配置中没有直接回复效果。
        if (item.Num != 0)
            player.AddItem(item.EffectType, item.Num);
        if (source != InventoryItemSource.BattleBag && item.BuffID > 0
            && ConfigManager.Instance.stateDic.ContainsKey(item.BuffID))
            player.GetState(item.BuffID);
        if (item.Type == 1)
            UIManager.Instance?.PlayFoodChewSound();
        return true;
    }

    private static bool IsFillingFood(MyProject.Item item) =>
        item.Type == 1 && item.EffectType == 10019 && item.Num > 0;

    private static bool IsHealingMedicine(MyProject.Item item)
    {
        return item.Type == 2 && item.EffectType == 10001 && item.Num > 0;
    }
}
