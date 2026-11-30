using System;

public partial class BagItemSlot : WarehouseItem
{
    public int ItemID => ID;
    public Action<BagItemSlot> OnSlotClicked;

    public override void _Ready()
    {
        OnClickOverride = _ => OnSlotClicked?.Invoke(this);
        base._Ready();
    }

    public void SetItem(int itemID, int count)
    {
        ID = itemID;
        num = count;
        SetSelected(false);
        if (IsNodeReady()) InitialItem();
    }

    public void SetSelected(bool selected) => edge.Visible = selected;
}
