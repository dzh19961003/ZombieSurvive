using Godot;
using System.Linq;
using MyProject;

public partial class PlantCropPicker : Control
{
    [Export] private ShaderMaterial _disabledActionMaterial;

    private VBoxContainer _rows;
    private Label _heading;
    private int _slot;

    private StyleBoxTexture _rowStyle;
    private StyleBoxFlat _tileStyle;
    private StyleBoxTexture _actionNormal;
    private StyleBoxTexture _actionHover;
    private StyleBoxTexture _actionPressed;

    public override void _Ready()
    {
        _rows = GetNode<VBoxContainer>("Card/Scroll/Rows");
        _heading = GetNode<Label>("Card/Heading");
        var close = GetNode<Button>("Card/Close");
        ButtonPressScale.AttachWithClick(close);
        close.Pressed += Hide;
        GetNode<Control>("Mask").GuiInput += OnMaskInput;

        var insetTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/inset.png");
        var primaryTex = ResourceLoader.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/primary.png");

        _rowStyle = MakeNineStyle(insetTex, 22);
        _tileStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.012f, 0.071f, 0.118f, 0.88f),
            BorderColor = new Color("#357599"),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 12,
            CornerRadiusTopRight = 12,
            CornerRadiusBottomLeft = 12,
            CornerRadiusBottomRight = 12
        };

        _actionNormal = MakeNineStyle(primaryTex, 28);
        _actionHover = MakeNineStyle(primaryTex, 28);
        _actionHover.ModulateColor = new Color(1.07f, 1.07f, 1.09f, 1f);
        _actionPressed = MakeNineStyle(primaryTex, 28);
        _actionPressed.ModulateColor = new Color(0.85f, 0.85f, 0.88f, 1f);
    }

    private void OnMaskInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            Hide();
    }

    public void Open(int slot)
    {
        if (PlantManager.Instance?.IsSlotAvailable(slot) != true) return;
        _slot = slot;
        _heading.Text = $"选择作物 · 地块 {slot + 1:00}";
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

            var panel = new Panel { CustomMinimumSize = new Vector2(0, 154) };
            panel.AddThemeStyleboxOverride("panel", _rowStyle);
            _rows.AddChild(panel);

            var tile = new Panel
            {
                Position = new Vector2(22, 25),
                Size = new Vector2(104, 104),
                MouseFilter = MouseFilterEnum.Ignore
            };
            tile.AddThemeStyleboxOverride("panel", _tileStyle);
            panel.AddChild(tile);

            var icon = MakeIcon(new Vector2(13, 13), new Vector2(78, 78));
            icon.Texture = GetCropIcon(crop.ItemID);
            tile.AddChild(icon);

            var nameRow = new HBoxContainer
            {
                Position = new Vector2(148, 24),
                MouseFilter = MouseFilterEnum.Ignore
            };
            nameRow.AddThemeConstantOverride("separation", 10);
            panel.AddChild(nameRow);
            AddInlineLabel(nameRow, GetCropName(crop.ItemID), 36, new Color("#fcf7e6"));
            AddInlineLabel(nameRow, $"×{crop.Num}", 34, new Color("#7ee39b"));

            string time = manager.GetRemainingDays(crop.Progress) is int days ? $"预计 {days} 天" : "升级后可种植";
            bool canPlant = PlayerManager.Instance is { } player && player.BaseStamina >= crop.Stamina;
            AddLabel(panel, $"{time}  ·  建设体力 ×{crop.Stamina}", new Vector2(148, 84), 26,
                canPlant ? new Color("#9ecce3") : new Color("#ff8e82"));

            var button = new Button
            {
                Name = $"Plant{id}",
                Text = "种植",
                Size = new Vector2(168, 78),
                Position = new Vector2(566, 38),
                Disabled = !canPlant,
                Material = canPlant ? null : _disabledActionMaterial,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            button.AddThemeFontSizeOverride("font_size", 33);
            button.AddThemeColorOverride("font_color", new Color("#fcf7e6"));
            button.AddThemeColorOverride("font_hover_color", Colors.White);
            button.AddThemeColorOverride("font_pressed_color", new Color("#fcf7e6"));
            button.AddThemeColorOverride("font_disabled_color", new Color(0.84f, 0.88f, 0.94f, 1f));
            button.AddThemeStyleboxOverride("normal", _actionNormal);
            button.AddThemeStyleboxOverride("hover", _actionHover);
            button.AddThemeStyleboxOverride("pressed", _actionPressed);
            button.AddThemeStyleboxOverride("disabled", _actionNormal);
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            ButtonPressScale.AttachWithClick(button);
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
        Position = position,
        Size = size,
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

    private static void AddInlineLabel(Control parent, string text, int fontSize, Color color)
    {
        var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
    }

    private static StyleBoxTexture MakeNineStyle(Texture2D texture, int margin) => new()
    {
        Texture = texture,
        TextureMarginLeft = margin,
        TextureMarginTop = margin,
        TextureMarginRight = margin,
        TextureMarginBottom = margin
    };
}
