using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class OverflowSuppliesUI : Control
{
    internal const string ScenePath = "res://UI/Explore/OverflowSuppliesUI.tscn";
    internal EventRewards Rewards { get; set; }
    private const int OverflowRows = 4;

    [Export] private Button closeButton;
    [Export] private Button finishButton;
    [Export] private GridContainer overflowGrid;
    [Export] private GridContainer bagGrid;
    [Export] private Label bagCountLabel;
    [Export] private CommonTips confirmDialog;

    private readonly Dictionary<int, int> excess = new();
    private readonly Dictionary<int, int> sortedBag = new();
    private PackedScene itemScene;
    private PackedScene bagSlotScene;
    private int BagCapacity => PlayerManager.Instance?.BagNum ?? 20;

    public override void _Ready()
    {
        var game = GameManager.Instance;
        if (game != null)
            foreach (var (id, count) in game.BagItemDic)
                sortedBag[id] = count;

        itemScene = GD.Load<PackedScene>("res://UI/WarehouseItem.tscn");
        bagSlotScene = GD.Load<PackedScene>("res://UI/Explore/bagItemSlot.tscn");
        closeButton.Pressed += AskToFinish;
        finishButton.Pressed += AskToFinish;
        confirmDialog.VisibilityChanged += () =>
        {
            if (!confirmDialog.Visible && IsVisibleInTree())
                finishButton.GrabFocus();
        };
        finishButton.GrabFocus();
        RefreshGrids();
    }

    private int luckyBagItem;

    internal void ReceiveLoot(int id, int count, bool luckyBag = false)
    {
        if (luckyBag) luckyBagItem = id;
        var destination = CanPack(id) ? sortedBag : excess;
        destination[id] = destination.GetValueOrDefault(id) + count;
        RefreshGrids();
    }

    private bool CanPack(int id) => sortedBag.ContainsKey(id) || sortedBag.Count < BagCapacity;

    private void PackItem(int id)
    {
        if (confirmDialog.Visible || !excess.ContainsKey(id)) return;
        if (!CanPack(id))
        {
            UIManager.Instance.ShowCommonTips2("背包已满，请先移出一种物品。", allowClickThrough: true);
            return;
        }
        MoveOne(id, excess, sortedBag);
    }

    private void UnpackItem(int id)
    {
        if (!confirmDialog.Visible && sortedBag.ContainsKey(id))
            MoveOne(id, sortedBag, excess);
    }

    private void MoveOne(int id, Dictionary<int, int> from, Dictionary<int, int> to)
    {
        if (from[id] == 1) from.Remove(id);
        else from[id]--;
        to[id] = to.GetValueOrDefault(id) + 1;
        RefreshGrids();
    }

    private void AskToFinish()
    {
        if (confirmDialog.Visible || IsQueuedForDeletion()) return;
        confirmDialog.Show();
        confirmDialog.SpawnTips("完成整理", "未收纳到背包里的物品将消失，是否确认背包已经收拾好了？");
        confirmDialog.OnConfirm = () =>
        {
            QueueFree();
            UIManager.Instance.WithEventRewards(Rewards, () => GameManager.Instance?.CommitSortedExplorationBag(sortedBag, luckyBagItem));
            Rewards?.RefreshItems?.Invoke();
        };
    }

    private void RefreshGrids()
    {
        ClearGrid(overflowGrid);
        var overflowIds = excess.Keys.OrderBy(id => id).ToArray();
        int rows = Mathf.Max(OverflowRows, (overflowIds.Length + overflowGrid.Columns - 1) / overflowGrid.Columns);
        for (int i = 0; i < rows * overflowGrid.Columns; i++)
        {
            var item = itemScene.Instantiate<WarehouseItem>();
            if (i < overflowIds.Length)
            {
                item.ID = overflowIds[i];
                item.num = excess[item.ID];
                item.OnClickOverride = slot => PackItem(slot.ID);
            }
            overflowGrid.AddChild(item);
        }

        ClearGrid(bagGrid);
        var bagIds = sortedBag.Keys.OrderBy(id => id).ToArray();
        int slotCount = Mathf.Max(BagCapacity, bagIds.Length);
        int bagRows = Mathf.Max(1, (slotCount + bagGrid.Columns - 1) / bagGrid.Columns);
        for (int i = 0; i < bagRows * bagGrid.Columns; i++)
        {
            var slot = bagSlotScene.Instantiate<BagItemSlot>();
            if (i < bagIds.Length)
            {
                int id = bagIds[i];
                slot.SetItem(id, sortedBag[id]);
                slot.OnSlotClicked = item => UnpackItem(item.ItemID);
            }
            bagGrid.AddChild(slot);
        }
        bagCountLabel.Text = $"{sortedBag.Count}/{BagCapacity}";
    }

    private static void ClearGrid(GridContainer grid)
    {
        foreach (Node child in grid.GetChildren())
        {
            grid.RemoveChild(child);
            child.QueueFree();
        }
    }
}
