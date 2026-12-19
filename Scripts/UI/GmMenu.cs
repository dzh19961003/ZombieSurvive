using Godot;
using System;
using System.Collections.Generic;
using Weather = GameManager.Weather;

namespace MyProject;

public partial class GmMenu : Control
{
    internal Button Toggle { get; } = new() { Name = "Toggle", Text = "GM", ToggleMode = true };
    internal PanelContainer Dropdown { get; } = new() { Name = "Panel" };
    private readonly Dictionary<Weather, Button> _weather = new();
    private readonly List<Button> _periods = new();
    private readonly StyleBoxFlat _normal = Box("#102e43", "#376482");
    private readonly StyleBoxFlat _hover = Box("#1b435d", "#75abc8");
    private readonly StyleBoxFlat _selected = Box("#634224", "#edbb70");

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(Toggle);
        Toggle.SetAnchorsPreset(LayoutPreset.TopRight);
        Toggle.OffsetLeft = -154;
        Toggle.OffsetRight = -28;
        Toggle.OffsetTop = 180;
        Toggle.OffsetBottom = 246;
        Style(Toggle);
        Toggle.Toggled += SetOpen;

        AddChild(Dropdown);
        Dropdown.SetAnchorsPreset(LayoutPreset.TopRight);
        Dropdown.OffsetLeft = -758;
        Dropdown.OffsetRight = -28;
        Dropdown.OffsetTop = 258;
        Dropdown.GrowHorizontal = GrowDirection.Begin;
        var frame = Box("#071c2bf7", "#467997");
        frame.SetContentMarginAll(20);
        frame.ShadowColor = new Color(0, 0, 0, 0.42f);
        frame.ShadowSize = 10;
        Dropdown.AddThemeStyleboxOverride("panel", frame);
        var rows = new VBoxContainer { Name = "Rows" };
        rows.AddThemeConstantOverride("separation", 16);
        Dropdown.AddChild(rows);

        var game = GameManager.Instance;
        var hud = GetParent().GetNode<StaHunUi>("Sta_Hun");
        var weatherRow = AddRow(rows, "Weather", "天气");
        foreach (var weather in Enum.GetValues<Weather>())
        {
            var button = AddOption(weatherRow, GameManager.GetWeatherName(weather), () => game.SetDebugWeather(weather));
            button.Icon = hud.GetWeatherIcon(weather);
            button.AddThemeConstantOverride("h_separation", 12);
            _weather.Add(weather, button);
        }

        var periodRow = AddRow(rows, "Period", "时段");
        for (int i = 0; i <= GameManager.MaxTimePeriod; i++)
        {
            int period = i;
            var button = AddOption(periodRow, game.GetTimePeriodName(period), () => game.SetDebugTimePeriod(period));
            _periods.Add(button);
        }

        var inventoryRow = AddRow(rows, "Inventory", "仓库");
        var grant = AddOption(inventoryRow, "所有物品各 +10", () =>
        {
            PlayerManager.Instance.GrantAllItems(10);
            UIManager.Instance.ShowCommonTips2("所有物品已各增加 10 个", allowClickThrough: true);
        });
        grant.ToggleMode = false;

        Hidden += Close;
        SetOpen(false);
    }

    private static StyleBoxFlat Box(string fill, string border)
    {
        var box = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(border) };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(14);
        box.ContentMarginLeft = box.ContentMarginRight = 24;
        return box;
    }

    private void Style(Button button)
    {
        button.FocusMode = FocusModeEnum.None;
        button.MouseDefaultCursorShape = CursorShape.PointingHand;
        button.AddThemeFontSizeOverride("font_size", 32);
        button.AddThemeStyleboxOverride("normal", _normal);
        button.AddThemeStyleboxOverride("hover", _hover);
        button.AddThemeStyleboxOverride("pressed", _selected);
        button.AddThemeStyleboxOverride("hover_pressed", _selected);
        button.AddThemeColorOverride("font_color", new Color("#e5f1fa"));
        button.AddThemeColorOverride("font_pressed_color", new Color("#ffe3a8"));
        button.AddThemeColorOverride("font_hover_pressed_color", new Color("#ffe3a8"));
    }

    private static HBoxContainer AddRow(Control parent, string name, string title)
    {
        var row = new HBoxContainer { Name = name };
        row.AddThemeConstantOverride("separation", 12);
        parent.AddChild(row);
        var label = new Label
        {
            Text = title, CustomMinimumSize = new Vector2(92, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        label.AddThemeColorOverride("font_color", new Color("#9ebed4"));
        row.AddChild(label);
        return row;
    }

    private Button AddOption(Control row, string text, Action select)
    {
        var button = new Button
        {
            Name = text, Text = text, ToggleMode = true,
            CustomMinimumSize = new Vector2(0, 80),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        Style(button);
        button.Pressed += () =>
        {
            select();
            RefreshSelection();
        };
        row.AddChild(button);
        return button;
    }

    private void SetOpen(bool open)
    {
        Dropdown.Visible = open;
        MouseFilter = open ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (open) RefreshSelection();
    }

    private void RefreshSelection()
    {
        var game = GameManager.Instance;
        foreach (var (weather, button) in _weather)
            button.SetPressedNoSignal(weather == game.CurrentWeather);
        for (int i = 0; i < _periods.Count; i++)
            _periods[i].SetPressedNoSignal(i == game.CurrentTimePeriod);
    }

    private void Close() => Toggle.ButtonPressed = false;

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }
            or InputEventScreenTouch { Pressed: false })
            Close();
    }
}
