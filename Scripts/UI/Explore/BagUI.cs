using Godot;
using MyProject;
using System;
using System.Collections.Generic;

public partial class BagUI : Control
{
    [Export] public Button closeBtn;
    [Export] public GridContainer itemList;
    [Export] public Label titleLabel;

    // 每行格子数
    private const int Columns = 4;
    private BagItemSlot selectedSlot;
    private WarehouseDetails detailsPopup;
    private Action onBattleItemUsed;
    internal int TemporaryMedicineId { get; private set; }

    internal void EnableBattleMedicine(int temporaryMedicineId, Action itemUsed)
    {
        onBattleItemUsed = itemUsed;
        TemporaryMedicineId = FindMedicine(temporaryMedicineId)?.ID ?? 0;
    }

    public override void _Ready()
    {
        closeBtn.Pressed += () => UIManager.Instance.DeleteUI(this);
        detailsPopup = GetNode<WarehouseDetails>("WarehouseDetails");
        detailsPopup.VisibilityChanged += OnDetailVisibilityChanged;
        Refresh();
    }

    // 刷新背包物品格子（4列一行，格子数读取 BagNum）
    public void Refresh()
    {
        detailsPopup?.Hide();
        foreach (Node child in itemList.GetChildren())
        {
            itemList.RemoveChild(child);
            child.QueueFree();
        }

        int bagNum = PlayerManager.Instance.BagNum;
        int rows = (bagNum + Columns - 1) / Columns;
        var bagItems = GameManager.Instance.BagItemDic;
        var ids = new List<int>(bagItems.Keys);
        if (TemporaryMedicineId > 0 && !bagItems.ContainsKey(TemporaryMedicineId))
            ids.Add(TemporaryMedicineId);
        ids.Sort();
        int totalSlots = System.Math.Max(rows, (ids.Count + Columns - 1) / Columns) * Columns;

        PackedScene slotScene = GD.Load<PackedScene>("res://UI/Explore/bagItemSlot.tscn");
        for (int i = 0; i < totalSlots; i++)
        {
            BagItemSlot slot = slotScene.Instantiate<BagItemSlot>();
            slot.OnSlotClicked = OnSlotClicked;
            if (i < ids.Count)
            {
                int id = ids[i];
                int count = GameManager.Instance.GetBagItemCount(id) + (id == TemporaryMedicineId ? 1 : 0);
                slot.SetItem(id, count);
            }
            itemList.AddChild(slot);
        }
    }

    private void OnSlotClicked(BagItemSlot slot)
    {
        detailsPopup.Hide();
        var medicine = onBattleItemUsed != null ? FindMedicine(slot.ItemID) : null;
        var player = PlayerManager.Instance;
        Action useItem = medicine == null ? null : () => UseMedicine(medicine);
        bool canUseItem = medicine != null && player.Hp < player.MaxHp;
        if (!detailsPopup.Open(slot, inBag: true, useItem: useItem, canUseItem: canUseItem)) return;

        selectedSlot = slot;
        slot.SetSelected(true);
    }

    private void OnDetailVisibilityChanged()
    {
        if (detailsPopup.IsVisibleInTree()) return;
        if (IsInstanceValid(selectedSlot)) selectedSlot.SetSelected(false);
        selectedSlot = null;
    }

    private static MyProject.Item FindMedicine(int id)
    {
        return id > 0 && ConfigManager.Instance.itemDic.TryGetValue(id, out var item)
            && item.Type == 2 && item.EffectType == 10001 && item.Num > 0 ? item : null;
    }

    private void UseMedicine(MyProject.Item medicine)
    {
        var player = PlayerManager.Instance;
        if (player.Hp >= player.MaxHp)
            return;

        if (medicine.ID == TemporaryMedicineId)
            TemporaryMedicineId = 0;
        else if (GameManager.Instance.RemoveBagItem(medicine.ID, 1) != 1)
            return;

        detailsPopup.Hide();
        player.AddItem(medicine.EffectType, medicine.Num);
        onBattleItemUsed();
    }
}
