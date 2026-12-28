using Godot;
using MyProject;
using System;
using System.Globalization;

public partial class WarehouseDetails : Control
{
    [Export] private bool journalPreview;
    internal int ItemId => _item?.ID ?? 0;

    private static readonly Color RecoveryColor = Color.FromHtml("#A2E5B1");
    private static readonly Color NegativeStateColor = Color.FromHtml("#FFABA0");
    private static readonly Color PrimaryTextColor = Color.FromHtml("#F2F7FC");

    private ScrollContainer _scroll;
    private Button _close;
    private Button _action;
    private MyProject.Item _item;
    private InventoryItemActions _actions;
    private Action _onUsed;
    private EquipmentSlot? _equippedSlot;
    private Label _stock;

    public override void _Ready()
    {
        _scroll = GetNode<ScrollContainer>("%DetailScroll");
        _close = GetNode<Button>("%Close");
        _action = GetNode<Button>("%ItemAction");
        _stock = GetNode<Label>("%Stock");
        if (journalPreview)
        {
            var disabled = (StyleBoxFlat)_action.GetThemeStylebox("disabled").Duplicate();
            disabled.BgColor = new Color("#343d46");
            disabled.BorderColor = new Color("#646e78");
            _action.AddThemeStyleboxOverride("disabled", disabled);
            _action.AddThemeColorOverride("font_disabled_color", new Color("#aeb6bf"));
            _action.Disabled = true;
        }
        GetNode<Button>("Dismiss").Pressed += Hide;
        _close.Pressed += Hide;
        _action.Pressed += UseItem;
    }

    public override void _Input(InputEvent input)
    {
        if (!IsVisibleInTree() || !input.IsActionPressed("ui_cancel")) return;
        GetViewport().SetInputAsHandled();
        Hide();
    }

    internal void EnableButtonFeedback()
    {
        ButtonPressScale.AttachButtonsWithClick(_close, _action);
        ButtonPressScale.AttachWithClick(GetNode<Button>("Dismiss"), GetNode<Control>("Center"));
    }

    internal bool Open(WarehouseItem cell, InventoryItemActions actions, Action onUsed = null) =>
        Open(cell.ID, actions, onUsed);

    internal bool OpenPreview(int itemId) => Open(itemId, null, null);

    internal void OpenEquipped(EquipmentSlot slot, int itemId) => Open(itemId, null, null, slot);

    private bool Open(int itemId, InventoryItemActions actions, Action onUsed, EquipmentSlot? equippedSlot = null)
    {
        var config = ConfigManager.Instance;
        if (!config.itemDic.TryGetValue(itemId, out var item)) return false;
        PlayerManager.TryGetEquipment(itemId, out var equipment);
        if (item.Type == 3 && equipment == null) return false;

        EquipmentSlot? equipmentSlot = equipment == null ? null : (EquipmentSlot)equipment.Type;
        if (equippedSlot.HasValue && equippedSlot != equipmentSlot) return false;

        _item = item;
        _actions = actions;
        _onUsed = onUsed;
        _equippedSlot = equippedSlot;
        var (rarity, accent) = WarehouseItem.GetRarityStyle(item.Rarity);
        GetNode<Label>("%Category").Text = $"{GetCategory(item.Type, equipmentSlot)}详情";
        GetNode<TextureRect>("%CategoryIcon").Texture = Item.GetTypeIcon(item.Type);
        GetNode<TextureRect>("%Art").Texture = WarehouseItem.GetFittedIcon(Item.GetIcon(item));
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
        bool hasEquipmentStats = equipmentSlot.HasValue && equipmentSlot != EquipmentSlot.Accessory;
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
            bool weapon = equipmentSlot == EquipmentSlot.Weapon;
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
            duration.Text = state is { Time: > 0 } ? $"持续 {state.Time} 天" : "";
            GetNode<Label>("%StateEffect").Text = isBattleStatus ? battleStatus.Des : state.Effect;
        }

        _action.Text = equippedSlot.HasValue ? "脱下装备" : item.Type switch
        {
            1 => "食用",
            2 => "使用",
            3 => "装备",
            _ => ""
        };
        _action.Visible = (journalPreview || equippedSlot.HasValue || actions != null) && _action.Text.Length > 0;

        _scroll.ScrollVertical = 0;
        Show();
        RefreshInventory();
        if (Visible) _close.GrabFocus();
        return Visible;
    }

    internal void RefreshInventory()
    {
        if (journalPreview)
        {
            _stock.Text = _item.IsImportant == 1 ? $"库存 {PlayerManager.Instance.GetItemCount(ItemId)}"
                : $"背包 {GameManager.Instance.GetBagItemCount(ItemId)}";
            return;
        }
        if (_equippedSlot is EquipmentSlot slot)
        {
            if (PlayerManager.Instance?.GetEquippedItem(slot) != ItemId)
            {
                Hide();
                return;
            }

            _stock.Text = "已装备";
            _action.Disabled = false;
            return;
        }

        if (_actions == null)
        {
            _stock.Text = $"库存 {PlayerManager.Instance.GetItemCount(ItemId)}";
            return;
        }

        int count = _actions.GetCount(ItemId);
        if (count <= 0)
        {
            Hide();
            return;
        }

        _stock.Text = $"{_actions.StockLabel} {count.ToString("N0", CultureInfo.InvariantCulture)}";
        _action.Disabled = !_actions.CanUse(_item) && !_actions.IsWarehouseFoodBlockedByFullness(_item);
    }

    private void UseItem()
    {
        if (journalPreview || !IsVisibleInTree() || _item == null) return;
        bool changed = _equippedSlot is EquipmentSlot slot
            ? PlayerManager.Instance?.TryUnequipItem(slot, ItemId) == true
            : _actions.TryUse(_item);
        if (!changed)
        {
            if (_actions?.IsWarehouseFoodBlockedByFullness(_item) == true)
                UIManager.Instance?.ShowCommonTips2("已经吃不下东西了");
            RefreshInventory();
            return;
        }

        Hide();
        _onUsed?.Invoke();
    }

    internal static string Number(double value) => value.ToString("#,0.#", CultureInfo.InvariantCulture);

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
