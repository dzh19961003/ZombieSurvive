using Godot;
using MyProject;
using System.Linq;

public partial class WarehouseUI : Control
{
    [Export] public GridContainer ItemList;
    [Export] public Button closeBtn;
    [Export] public Button[] tabButton;

    private const int FoodTab = 1;
    private const int EquipmentTab = 3;
    private const int MinimumCells = 35;
    private const string TabSelectedPath = "res://Assets/Images/UI/building/warehouse/tabSelectedl.png";
    private const string TabInsetPath = "res://Assets/Images/UI/Explore/Expedition/inset.png";
    private const string TabIconDirectory = "res://Assets/Images/UI/building/warehouse/";
    private static readonly string[] TabIcons = { "all", "food", "medicine", "equip", "tools" };
    private static readonly Color ActiveTabTextColor = new(0.988235f, 0.968627f, 0.901961f, 1f);
    private static readonly Color InactiveTabTextColor = new(0.47451f, 0.67451f, 0.788235f, 1f);
    private static readonly PackedScene ItemScene = GD.Load<PackedScene>("res://UI/WarehouseItem.tscn");
    private readonly InventoryItemActions _actions = new(InventoryItemSource.Warehouse);

    private PlayerManager _player;
    private ScrollContainer _scroll;
    private Label _heading;
    private Label _emptyPicker;
    private WarehouseDetails _details;
    private StyleBoxTexture _tabActiveStyle;
    private StyleBoxTexture _tabInactiveStyle;
    private int _normalTab;
    private EquipmentSlot? _pickerSlot;
    private string _pickerSlotName;

    public override void _Ready()
    {
        _scroll = GetNode<ScrollContainer>("Frame/ListShell/ScrollContainer");
        _heading = GetNode<Label>("Frame/Label");
        _emptyPicker = GetNode<Label>("Frame/EmptyEquipment");
        _details = GetNode<WarehouseDetails>("WarehouseDetails");
        _details.EnableButtonFeedback();
        _details.VisibilityChanged += UpdateDetailSelection;

        _tabActiveStyle = BuildNinePatchStyle(TabSelectedPath, 18);
        _tabInactiveStyle = BuildNinePatchStyle(TabInsetPath, 22);

        ButtonPressScale.AttachWithClick(closeBtn);
        closeBtn.Pressed += Hide;
        for (int i = 0; i < tabButton.Length; i++)
        {
            int index = i;
            ButtonPressScale.AttachWithClick(tabButton[i]);
            tabButton[i].Pressed += () => SwitchTab(index);
        }
        VisibilityChanged += OnVisibilityChanged;

        // 也支持在 PlayerManager 就绪前实例化仓库。
        CallDeferred(nameof(InitializeInventory));
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_player)) _player.GetItem -= OnPlayerDataChanged;
    }

    private static StyleBoxTexture BuildNinePatchStyle(string path, int margin)
    {
        return new StyleBoxTexture
        {
            Texture = GD.Load<Texture2D>(path),
            TextureMarginLeft = margin,
            TextureMarginTop = margin,
            TextureMarginRight = margin,
            TextureMarginBottom = margin
        };
    }

    private void InitializeInventory()
    {
        _player = PlayerManager.Instance;
        if (_player == null) return;

        _player.GetItem += OnPlayerDataChanged;
        UpdateMode();
    }

    public void OpenEquipmentPicker(EquipmentSlot slot, string slotName)
    {
        _details.Hide();
        _pickerSlot = slot;
        _pickerSlotName = slotName;
        _scroll.ScrollVertical = 0;
        UpdateMode();
    }

    internal void OpenFoodTab() => SwitchTab(FoodTab);

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree())
        {
            UpdateMode();
        }
        else
        {
            _details.Hide();
            _pickerSlot = null;
            if (!Visible) TaskManager.Instance?.OnWarehouseClosed();
        }
    }

    private void SwitchTab(int index)
    {
        if (_pickerSlot.HasValue) return;

        _normalTab = index;
        _scroll.ScrollVertical = 0;
        UpdateMode();
    }

    private void UpdateMode()
    {
        bool picking = _pickerSlot.HasValue;
        int activeTab = picking ? EquipmentTab : _normalTab;
        _heading.Text = picking ? $"选择{_pickerSlotName}" : "物品仓库";
        for (int i = 0; i < tabButton.Length; i++)
        {
            bool selected = i == activeTab;
            var button = tabButton[i];
            button.Disabled = picking;
            button.Modulate = picking && !selected ? new Color(1, 1, 1, 0.45f) : Colors.White;

            var style = selected ? _tabActiveStyle : _tabInactiveStyle;
            button.AddThemeStyleboxOverride("normal", style);
            button.AddThemeStyleboxOverride("hover", style);
            button.AddThemeStyleboxOverride("pressed", style);
            button.AddThemeStyleboxOverride("disabled", style);

            button.GetNode<TextureRect>("type").Texture =
                GD.Load<Texture2D>($"{TabIconDirectory}{TabIcons[i]}_{(selected ? 2 : 1)}.png");
            button.GetNode<Label>("Label").AddThemeColorOverride("font_color",
                selected ? ActiveTabTextColor : InactiveTabTextColor);
        }
        RefreshWarehouse();
    }

    private void OnPlayerDataChanged()
    {
        if (IsVisibleInTree()) CallDeferred(nameof(RefreshWarehouse));
    }

    private void RefreshWarehouse()
    {
        var player = PlayerManager.Instance;
        if (!IsVisibleInTree() || player == null) return;

        var configs = ConfigManager.Instance.itemDic;
        var itemIds = player.GetAllItemIDs()
            .Where(id => player.GetItemCount(id) > 0 && configs.ContainsKey(id))
            .Where(id => _pickerSlot is EquipmentSlot slot
                ? player.CanEquipItem(id, slot)
                : _normalTab == 0 || configs[id].Type == _normalTab)
            .OrderBy(id => configs[id].Type)
            .ThenByDescending(id => configs[id].Rarity)
            .ThenBy(id => id)
            .ToList();

        foreach (Node child in ItemList.GetChildren())
        {
            ItemList.RemoveChild(child);
            child.QueueFree();
        }
        foreach (int id in itemIds)
            AddCell(id, player.GetItemCount(id));

        if (_details.Visible) _details.RefreshInventory();

        _emptyPicker.Visible = _pickerSlot.HasValue && itemIds.Count == 0;
        _emptyPicker.Text = $"没有可穿戴的{_pickerSlotName}";
        if (!_pickerSlot.HasValue)
        {
            int columns = ItemList.Columns;
            int cellCount = Mathf.Max(MinimumCells, (itemIds.Count + columns - 1) / columns * columns);
            for (int i = itemIds.Count; i < cellCount; i++)
                AddCell(0, 0);
        }
    }

    private void AddCell(int itemId, int count)
    {
        var item = ItemScene.Instantiate<WarehouseItem>();
        item.ID = itemId;
        item.num = count;
        item.OnClickOverride = selected =>
            _details.Open((WarehouseItem)selected, _actions, _pickerSlot.HasValue ? Hide : null);
        if (itemId != 0) ButtonPressScale.AttachWithClick(item.BG);
        ItemList.AddChild(item);
        item.edge.Visible = _details.Visible && itemId == _details.ItemId;
    }

    private void UpdateDetailSelection()
    {
        foreach (WarehouseItem cell in ItemList.GetChildren())
            cell.edge.Visible = _details.IsVisibleInTree() && cell.ID == _details.ItemId;
    }
}
