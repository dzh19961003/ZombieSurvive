using Godot;
using MyProject;
using System;

public partial class FirstItemPopup : CanvasLayer
{
    internal event Action Confirmed;
    private CommonTips notice;
    private WarehouseItem slot;
    private WarehouseDetails details;
    private Label itemName;

    public override void _Ready()
    {
        notice = GetNode<CommonTips>("Notice");
        details = GetNode<WarehouseDetails>("Details");
        slot = notice.GetNode<WarehouseItem>("ItemCenter/Content/Item");
        // 名字单独放在格子下方，图标使用整格的中心区域。
        slot.itemIcon.OffsetTop = 30;
        slot.itemIcon.OffsetBottom = 140;
        itemName = notice.GetNode<Label>("ItemCenter/Content/Name");
        // 物品和名称随面板以同一个中心缩放。
        notice.GetNode<Control>("ItemCenter").Reparent(notice.popupPanel, false);
        notice.closeBtn.Hide();
        notice.cancelBtn.Hide();
        notice.bodyScroll.Hide();
        notice.SetProcessUnhandledInput(false);
        var actions = notice.confirmBtn.GetParent<HBoxContainer>();
        actions.Alignment = BoxContainer.AlignmentMode.Center;
        notice.confirmBtn.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        notice.confirmBtn.CustomMinimumSize = new Vector2(392, 104);
        slot.OnClickOverride = cell =>
        {
            if (details.OpenPreview(cell.ID))
            {
                notice.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Disabled;
                details.GetNode<Label>("%Stock").Text = $"本次获得 ×{cell.num}";
            }
        };
        details.VisibilityChanged += () =>
        {
            if (details.Visible || !Visible) return;
            notice.FocusBehaviorRecursive = Control.FocusBehaviorRecursiveEnum.Inherited;
            notice.confirmBtn.GrabFocus();
        };
    }

    internal void Present(int id, int count, bool luckyBag = false)
    {
        var item = ConfigManager.Instance.itemDic[id];
        slot.ID = id;
        slot.num = count;
        slot.InitialItem();
        slot.QuantityBadge.Hide();
        slot.ItemName.Hide();
        slot.RarityLine.Hide();
        slot.BG.TooltipText = "";
        var caption = luckyBag ? $"你在遗落的背包里找到了一个{item.Name.Trim()}！" : $"{item.Name}x{count}";
        itemName.CustomMinimumSize = new Vector2(luckyBag ? 700 : 520, 52);
        WarehouseItem.SetFittedText(itemName, caption, itemName.CustomMinimumSize.X, 36, 24);
        itemName.AddThemeColorOverride("font_color", WarehouseItem.GetRarityStyle(item.Rarity).Accent);
        notice.Show();
        notice.SpawnTips(luckyBag ? "幸运背包" : "首次获得", "");
        notice.OnConfirm = () =>
        {
            Hide();
            Confirmed?.Invoke();
        };
        Show();
        GetNode<AudioStreamPlayer>("DiscoveryChime").Play();
    }

    public override void _Input(InputEvent input)
    {
        if (Visible && !details.Visible && input.IsActionPressed("ui_cancel"))
            GetViewport().SetInputAsHandled();
    }
}
