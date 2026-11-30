using Godot;
using MyProject;
using System;
using System.Globalization;

public partial class WarehouseDetails : Control
{
    internal int ItemId { get; private set; }

    private static readonly Color RecoveryColor = Color.FromHtml("#A2E5B1");
    private static readonly Color NegativeStateColor = Color.FromHtml("#FFABA0");
    private static readonly Color PrimaryTextColor = Color.FromHtml("#F2F7FC");

    private ScrollContainer _scroll;
    private Button _close;
    private Button _action;
    private Action _onAction;
    private Label _stock;
    private EquipmentSlot? _equipmentSlot;

    public override void _Ready()
    {
        _scroll = GetNode<ScrollContainer>("%DetailScroll");
        _close = GetNode<Button>("%Close");
        _action = GetNode<Button>("%ItemAction");
        _stock = GetNode<Label>("%Stock");
        GetNode<Button>("Dismiss").Pressed += Hide;
        _close.Pressed += Hide;
        _action.Pressed += () => _onAction?.Invoke();
    }

    public override void _Input(InputEvent input)
    {
        if (!IsVisibleInTree() || !input.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Hide();
    }

    internal bool Open(WarehouseItem cell, bool inBag = false, Action useItem = null, bool canUseItem = false)
    {
        var config = ConfigManager.Instance;
        if (!config.itemDic.TryGetValue(cell.ID, out var item)) return false;
        PlayerManager.TryGetEquipment(cell.ID, out var equipment);
        if (item.Type == 3 && equipment == null) return false;

        ItemId = cell.ID;
        _equipmentSlot = equipment == null ? null : (EquipmentSlot)equipment.Type;
        var (rarity, accent) = cell.RarityStyle;
        GetNode<Label>("%Category").Text = $"{GetCategory(item.Type, _equipmentSlot)}详情";
        GetNode<TextureRect>("%CategoryIcon").Texture = cell.itemType.Texture;
        GetNode<TextureRect>("%Art").Texture = cell.itemIcon.Texture;
        GetNode<ColorRect>("%Accent").Color = accent;
        GetNode<Label>("%ItemName").Text = item.Name;

        var badge = GetNode<Label>("%RarityBadge");
        badge.Text = rarity;
        SetAccent(GetNode<PanelContainer>("%ArtFrame"), "panel", accent, 0.91f);
        SetAccent(badge, "normal", accent, 0.06f);

        var stats = GetNode<Control>("%Stats");
        var baseStat = GetNode<Control>("%BaseStat");
        var modifiers = GetNode<Control>("%Modifiers");
        var description = GetNode<Control>("%Description");
        bool consumable = item.Type is 1 or 2;
        bool hasEquipmentStats = _equipmentSlot.HasValue && _equipmentSlot != EquipmentSlot.Accessory;
        stats.Visible = consumable || hasEquipmentStats;
        baseStat.Visible = hasEquipmentStats;
        modifiers.Visible = hasEquipmentStats;

        var value = GetNode<Label>("%StatValue");
        if (consumable)
        {
            GetNode<Label>("%StatLabel").Text = item.Type == 1 ? "饱食度回复" : "生命值回复";
            value.Text = item.Num.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);
            value.AddThemeColorOverride("font_color", item.Num >= 0 ? RecoveryColor : NegativeStateColor);
        }
        else if (hasEquipmentStats)
        {
            var player = PlayerManager.Instance;
            bool weapon = _equipmentSlot == EquipmentSlot.Weapon;
            GetNode<Label>("%StatLabel").Text = weapon ? "总伤害" : "总护甲";
            GetNode<Label>("%BaseLabel").Text = weapon ? "基础伤害" : "基础护甲";
            value.Text = Number(weapon ? player.GetWeaponDamage(equipment) : player.GetEquipmentDefence(equipment));
            value.AddThemeColorOverride("font_color", PrimaryTextColor);
            GetNode<Label>("%BaseValue").Text = Number(weapon ? equipment.Damage : equipment.Defence);
            GetNode<Label>("%Strength").Text = $"×{equipment.StrongAdd}";
            GetNode<Label>("%Agility").Text = $"×{equipment.SpeedAdd}";
            GetNode<Label>("%Intelligence").Text = $"×{equipment.BrainAdd}";
        }

        var battleStatus = EquipmentDetails.FindBattleStatus(equipment);
        State state = null;
        if (consumable) config.stateDic.TryGetValue(item.BuffID, out state);
        bool showsState = battleStatus != null || state != null;
        description.Visible = !consumable || !showsState;
        if (description.Visible)
        {
            GetNode<Label>("%DescriptionTitle").Text = item.Type switch
            {
                1 or 2 => "附加状态",
                4 => "材料用途",
                5 => "道具用途",
                _ => "特殊效果",
            };
            GetNode<Label>("%DescriptionText").Text = item.Type switch
            {
                1 or 2 => "无",
                4 => "用于工作台制作物品或升级家具",
                5 => "用于探索任务",
                _ => string.IsNullOrWhiteSpace(equipment?.EffectDes) ? "无特殊效果" : equipment.EffectDes,
            };
        }

        GetNode<Control>("%State").Visible = showsState;
        if (showsState)
        {
            bool isBattleStatus = battleStatus != null;
            GetNode<Label>("%StateCaption").Text = isBattleStatus ? "效果说明" : "获得状态";
            var stateName = GetNode<Label>("%StateName");
            stateName.Text = isBattleStatus ? BattleDescription.StatusName(battleStatus) : state.Name;
            stateName.AddThemeColorOverride("font_color", isBattleStatus ? PrimaryTextColor
                : state.Positive == 0 ? NegativeStateColor : RecoveryColor);
            var duration = GetNode<Label>("%StateDuration");
            duration.Visible = !isBattleStatus;
            duration.Text = state == null || state.EffctType == 0 ? "" : $"持续 {state.Time} 天";
            GetNode<Label>("%StateEffect").Text = isBattleStatus ? battleStatus.Des : state.Effect;
        }

        _onAction = inBag ? useItem : _equipmentSlot.HasValue ? EquipItem : null;
        _action.Visible = _onAction != null;
        _action.Text = inBag ? "使用" : "装备";
        _action.Disabled = inBag && !canUseItem;
        if (inBag) _stock.Text = $"背包 {cell.num.ToString("N0", CultureInfo.InvariantCulture)}";

        _scroll.ScrollVertical = 0;
        Show();
        if (!inBag) RefreshInventory();
        if (Visible) _close.GrabFocus();
        return Visible;
    }

    internal void RefreshInventory()
    {
        var player = PlayerManager.Instance;
        int count = player.GetItemCount(ItemId);
        if (count <= 0)
        {
            Hide();
            return;
        }

        _stock.Text = $"库存 {count.ToString("N0", CultureInfo.InvariantCulture)}";
        if (_equipmentSlot is EquipmentSlot slot)
        {
            _action.Disabled = !player.CanEquipItem(ItemId, slot);
            _action.Text = player.GetEquippedItem(slot) == ItemId ? "已装备" : "装备";
        }
    }

    private void EquipItem()
    {
        if (_equipmentSlot is EquipmentSlot slot && PlayerManager.Instance.TryEquipItem(ItemId, slot))
            Hide();
        else
            RefreshInventory();
    }

    private static string Number(double value) => value.ToString("#,0.#", CultureInfo.InvariantCulture);

    private static string GetCategory(int type, EquipmentSlot? slot) => slot switch
    {
        EquipmentSlot.Weapon => "武器",
        EquipmentSlot.Armor or EquipmentSlot.Helmet => "防具",
        EquipmentSlot.Accessory => "饰品",
        _ => type switch { 1 => "食物", 2 => "药品", 5 => "任务道具", _ => "材料" },
    };

    private static void SetAccent(Control control, string styleName, Color accent, float darken)
    {
        var style = (StyleBoxFlat)control.GetThemeStylebox(styleName).Duplicate();
        style.BorderColor = accent;
        style.BgColor = accent.Darkened(darken);
        control.AddThemeStyleboxOverride(styleName, style);
    }
}
