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
    private Control detailsPopup;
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
        Refresh();
    }

    // 刷新背包物品格子（4列一行，格子数读取 BagNum）
    public void Refresh()
    {
        CloseDetails();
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

        // 先放满空格子
        PackedScene slotScene = GD.Load<PackedScene>("res://UI/Explore/bagItemSlot.tscn");
        for (int i = 0; i < totalSlots; i++)
        {
            BagItemSlot slot = slotScene.Instantiate<BagItemSlot>();
            itemList.AddChild(slot);
            slot.SetEmpty();
            slot.OnSlotClicked = OnSlotClicked;
        }

        // 再把实际物品填进前 N 格（按ID排序保证稳定）
        for (int i = 0; i < ids.Count && i < totalSlots; i++)
        {
            if (itemList.GetChild(i) is BagItemSlot slot)
            {
                int id = ids[i];
                int count = GameManager.Instance.GetBagItemCount(id) + (id == TemporaryMedicineId ? 1 : 0);
                slot.SetItem(id, count);
            }
        }
    }

    private void OnSlotClicked(BagItemSlot slot)
    {
        string path = UIManager.GetItemDetailsPath(slot.ItemID);
        if (path == null) return;
        CloseDetails();
        var popup = GD.Load<PackedScene>(path).Instantiate<Control>();
        detailsPopup = popup;
        selectedSlot = slot;
        slot.SetSelected(true);
        AddChild(popup);
        popup.VisibilityChanged += () =>
        {
            if (detailsPopup == popup && !popup.Visible) CloseDetails();
        };

        switch (popup)
        {
            case DetailsFood consumable:
                consumable.InitialTips(slot.ItemID);
                var medicine = onBattleItemUsed != null ? FindMedicine(slot.ItemID) : null;
                var useButton = consumable.GetNode<TextureButton>("EatButton");
                useButton.Visible = medicine != null;
                if (medicine != null)
                {
                    var player = PlayerManager.Instance;
                    useButton.Disabled = player.Hp >= player.MaxHp;
                    useButton.Pressed += () =>
                    {
                        if (detailsPopup == popup) UseMedicine(medicine);
                    };
                }
                break;
            case DetailsMaterial material:
                material.InitialTips(slot.ItemID);
                break;
            case EquipmentDetails equipment:
                equipment.InitializeReadOnly(slot.ItemID);
                break;
        }

        Vector2 slotPosition = (GetGlobalTransformWithCanvas().AffineInverse() * slot.GetGlobalTransformWithCanvas()).Origin;
        Vector2 popupSize = popup.Size * popup.Scale;
        float slotRight = slotPosition.X + slot.Size.X;
        float x = slotRight + popupSize.X <= Size.X ? slotRight : slotPosition.X - popupSize.X;
        popup.Position = new Vector2(UIManager.ClampDetailX(x, popupSize.X, Size.X),
            Mathf.Clamp(slotPosition.Y, 0, Mathf.Max(0, Size.Y - popupSize.Y)));
    }

    private void CloseDetails()
    {
        if (IsInstanceValid(selectedSlot)) selectedSlot.SetSelected(false);
        selectedSlot = null;
        if (detailsPopup == null) return;
        var popup = detailsPopup;
        detailsPopup = null;
        popup.Hide();
        popup.QueueFree();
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

        CloseDetails();
        player.AddItem(medicine.EffectType, medicine.Num);
        onBattleItemUsed();
    }
}
