using Godot;
using System.Linq;
using MyProject;

public partial class PlantCropPicker : Control
{
    [Export] private ShaderMaterial _disabledActionMaterial;

    private VBoxContainer _rows;
    private Label _heading;
    private int _slot;

    public override void _Ready()
    {
        _rows = GetNode<VBoxContainer>("Card/Scroll/Rows");
        _heading = GetNode<Label>("Card/Heading");
        GetNode<Button>("Card/Close").Pressed += Hide;
    }

    public void Open(int slot)
    {
        if (PlantManager.Instance?.IsSlotAvailable(slot) != true) return;
        _slot = slot;
        _heading.Text = $"选择作物 · 种植位 {slot + 1:00}";
        Show();
        Refresh();
    }

    internal void Refresh()
    {
        if (!IsVisibleInTree() || PlantManager.Instance is not { } manager) return;
        if (!manager.IsSlotAvailable(_slot))
        {
            Hide();
            return;
        }

        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }
        if (ConfigManager.Instance?.roofPlantsItemDic is not { } crops) return;

        foreach (var pair in crops.OrderBy(pair => pair.Key))
        {
            int id = pair.Key;
            var crop = pair.Value;
            var panel = new Panel { CustomMinimumSize = new Vector2(0, 174) };
            _rows.AddChild(panel);

            var tile = new Panel
            {
                Position = new Vector2(23, 27), Size = new Vector2(112, 120),
                ThemeTypeVariation = "FurnitureIconTile"
            };
            panel.AddChild(tile);
            var icon = MakeIcon(new Vector2(14, 14), new Vector2(84, 92));
            icon.Texture = GetCropIcon(crop.ItemID);
            tile.AddChild(icon);
            AddLabel(panel, $"{GetCropName(crop.ItemID)}  ×{crop.Num}", new Vector2(157, 29), 41, Colors.White);
            string time = manager.GetRemainingDays(crop.Progress) is int days ? $"预计 {days} 天" : "升级后可种植";
            bool canPlant = PlayerManager.Instance is { } player && player.BaseStamina >= crop.Stamina;
            AddLabel(panel, $"{time}  ·  体力 ×{crop.Stamina}", new Vector2(157, 94), 28,
                canPlant ? new Color("#acd3e8") : new Color("#ff8e82"));
            var button = new Button
            {
                Name = $"Plant{id}", Text = "种植", Size = new Vector2(172, 76), Position = new Vector2(636, 49),
                Disabled = !canPlant, Material = canPlant ? null : _disabledActionMaterial
            };
            button.AddThemeFontSizeOverride("font_size", 34);
            button.Pressed += () => OnPlantPressed(id);
            panel.AddChild(button);
        }
    }

    private void OnPlantPressed(int id)
    {
        if (!IsVisibleInTree() || PlantManager.Instance is not { } manager) return;
        if (manager.TryPlant(_slot, id))
        {
            Hide();
            UIManager.Instance?.ShowFurnitureActivity(GameManager.HeroActivity.Watering, "种植中...");
            return;
        }
        UIManager.Instance?.ShowCommonTips2(manager.IsSlotAvailable(_slot) ? "体力不足" : "该地块已被占用");
        Refresh();
    }

    internal static string GetCropName(int itemId) =>
        ConfigManager.Instance?.itemDic?.TryGetValue(itemId, out var item) == true ? item.Name : $"#{itemId}";

    internal static Texture2D GetCropIcon(int itemId) =>
        ConfigManager.Instance?.itemDic?.TryGetValue(itemId, out var item) == true
            ? WarehouseItem.GetFittedIcon(Item.GetIcon(item)) : null;

    internal static TextureRect MakeIcon(Vector2 position, Vector2 size) => new()
    {
        Position = position, Size = size,
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore
    };

    private static void AddLabel(Control parent, string text, Vector2 position, int fontSize, Color color)
    {
        var label = new Label { Text = text, Position = position, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
    }
}
