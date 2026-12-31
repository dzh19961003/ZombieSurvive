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
    private LineEdit _itemCommand;
    private LineEdit _battleEnemyId;
    private BaseZombiePreview _zombiePreview;
    private Button _zombieToggle;
    private Button _zombieFar;
    private Button _zombieNear;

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

        var commandRow = AddRow(rows, "ItemGrant", "发物品");
        _itemCommand = new LineEdit
        {
            Name = "Command",
            PlaceholderText = "物品ID 数量（如 301 10）",
            CustomMinimumSize = new Vector2(0, 80),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            KeepEditingOnTextSubmit = true
        };
        _itemCommand.AddThemeFontSizeOverride("font_size", 26);
        _itemCommand.AddThemeStyleboxOverride("normal", _normal);
        _itemCommand.AddThemeStyleboxOverride("focus", _hover);
        _itemCommand.TextSubmitted += GrantItem;
        commandRow.AddChild(_itemCommand);

        var execute = AddOption(commandRow, "执行", () => GrantItem(_itemCommand.Text));
        execute.ToggleMode = false;
        execute.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;

        var battleRow = AddRow(rows, "BattleDebug", "战斗调试");
        _battleEnemyId = new LineEdit
        {
            Name = "EnemyId",
            PlaceholderText = "怪物ID（如 3）",
            CustomMinimumSize = new Vector2(0, 80),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number
        };
        _battleEnemyId.AddThemeFontSizeOverride("font_size", 26);
        _battleEnemyId.AddThemeStyleboxOverride("normal", _normal);
        _battleEnemyId.AddThemeStyleboxOverride("focus", _hover);
        _battleEnemyId.TextSubmitted += StartDebugBattle;
        battleRow.AddChild(_battleEnemyId);

        var startBattle = AddOption(battleRow, "开始战斗", () => StartDebugBattle(_battleEnemyId.Text));
        startBattle.ToggleMode = false;
        startBattle.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;

        var failureRow = AddRow(rows, "RunFailure", "生存");
        var failure = new CheckBox
        {
            Name = "Enabled",
            Text = "开启失败（生命归零或零饱食度入睡删档）",
            ButtonPressed = GameManager.FailureEnabled,
            CustomMinimumSize = new Vector2(0, 80),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        Style(failure);
        failure.AddThemeFontSizeOverride("font_size", 28);
        failure.Toggled += game.SetFailureEnabled;
        failureRow.AddChild(failure);

        _zombiePreview = GetTree().GetFirstNodeInGroup(BaseZombiePreview.Group) as BaseZombiePreview;
        if (IsInstanceValid(_zombiePreview))
        {
            var zombieRow = AddRow(rows, "ZombiePreview", "楼下丧尸");
            _zombieToggle = AddOption(zombieRow, "出现丧尸", () =>
            {
                _zombiePreview.ToggleZombies();
                Close();
            });
            _zombieToggle.ToggleMode = false;
            _zombieFar = AddOption(zombieRow, "远 · 第1天", () => _zombiePreview.SetNear(false));
            _zombieNear = AddOption(zombieRow, "近 · 第2天", () => _zombiePreview.SetNear(true));
        }

        Hidden += Close;
        SetOpen(false);
    }

    private void StartDebugBattle(string input)
    {
        if (!Dropdown.Visible)
            return;

        if (!int.TryParse(input, out int enemyId) || enemyId <= 0)
        {
            ShowTip("请输入有效的怪物 ID");
            return;
        }
        if (ConfigManager.Instance?.enemyDic?.TryGetValue(enemyId, out var enemy) != true)
        {
            ShowTip($"找不到怪物 ID {enemyId}");
            return;
        }
        if (UIManager.Instance?.OpenDebugBattle(enemy) == true)
            Close();
        else
            ShowTip("当前无法开始战斗");
    }

    private void GrantItem(string command)
    {
        if (!Dropdown.Visible) return;

        var parts = command.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || !int.TryParse(parts[0], out int id) ||
            !int.TryParse(parts[1], out int count) || id <= 0 || id >= 10000 || count <= 0)
        {
            ShowTip("请输入物品ID和正整数数量，例如 301 10");
            return;
        }

        if (ConfigManager.Instance?.itemDic?.TryGetValue(id, out var item) != true)
        {
            ShowTip($"找不到物品 ID {id}");
            return;
        }

        var player = PlayerManager.Instance;
        if (player == null) return;
        int before = player.GetItemCount(id);
        if (item.IsImportant != 1 && count > int.MaxValue - before)
        {
            ShowTip("数量超过库存上限");
            return;
        }

        player.AddItem(id, count);
        int gained = player.GetItemCount(id) - before;
        _itemCommand.Clear();
        ShowTip(gained > 0 ? $"已获得 {item.Name} ×{gained}" : $"已持有 {item.Name}");
    }

    private static void ShowTip(string message) =>
        UIManager.Instance?.ShowCommonTips2(message, allowClickThrough: true);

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
        else
        {
            _itemCommand.ReleaseFocus();
            _battleEnemyId.ReleaseFocus();
        }
    }

    private void RefreshSelection()
    {
        var game = GameManager.Instance;
        foreach (var (weather, button) in _weather)
            button.SetPressedNoSignal(weather == game.CurrentWeather);
        for (int i = 0; i < _periods.Count; i++)
            _periods[i].SetPressedNoSignal(i == game.CurrentTimePeriod);
        if (IsInstanceValid(_zombiePreview))
        {
            _zombieToggle.Text = _zombiePreview.Visible ? "消除丧尸" : "出现丧尸";
            _zombieFar.SetPressedNoSignal(!_zombiePreview.IsNear);
            _zombieNear.SetPressedNoSignal(_zombiePreview.IsNear);
        }
    }

    private void Close() => Toggle.ButtonPressed = false;

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false }
            or InputEventScreenTouch { Pressed: false })
            Close();
    }
}
