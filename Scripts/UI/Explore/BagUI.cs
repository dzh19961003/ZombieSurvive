using Godot;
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
    private GameManager game;
    private InventoryItemActions actions = new(InventoryItemSource.ExplorationBag);
    private Action onBattleItemUsed;
    internal event Action ConsumableUsed;
    internal int TemporaryMedicineId => actions.TemporaryMedicineId;

    internal static void OpenFor(Node owner, PackedScene scene, Action refreshStats)
    {
        foreach (Node child in owner.GetChildren())
            if (child is BagUI) return;

        var bag = scene.Instantiate<BagUI>();
        bag.ConsumableUsed += refreshStats;
        owner.AddChild(bag);
        bag.closeBtn.FocusMode = FocusModeEnum.All;
        bag.closeBtn.GrabFocus();
    }

    internal void EnableBattleMedicine(int temporaryMedicineId, Action itemUsed)
    {
        onBattleItemUsed = itemUsed;
        actions = new InventoryItemActions(InventoryItemSource.BattleBag, temporaryMedicineId);
    }

    public override void _Ready()
    {
        closeBtn.Pressed += () => UIManager.Instance.DeleteUI(this);
        detailsPopup = GetNode<WarehouseDetails>("WarehouseDetails");
        detailsPopup.VisibilityChanged += OnDetailVisibilityChanged;
        game = GameManager.Instance;
        if (onBattleItemUsed == null)
            game.BagItemsChanged += Refresh;
        Refresh();
        UIManager.Instance?.PlayBackpackOpenSound();
    }

    public override void _ExitTree()
    {
        if (game != null)
            game.BagItemsChanged -= Refresh;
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
        var bagItems = game.BagItemDic;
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
                slot.SetItem(id, actions.GetCount(id));
            }
            itemList.AddChild(slot);
        }
    }

    private void OnSlotClicked(BagItemSlot slot)
    {
        detailsPopup.Hide();
        if (!detailsPopup.Open(slot, actions, onBattleItemUsed ?? ConsumableUsed)) return;

        selectedSlot = slot;
        slot.SetSelected(true);
    }

    private void OnDetailVisibilityChanged()
    {
        if (detailsPopup.IsVisibleInTree()) return;
        if (IsInstanceValid(selectedSlot)) selectedSlot.SetSelected(false);
        selectedSlot = null;
    }
}
