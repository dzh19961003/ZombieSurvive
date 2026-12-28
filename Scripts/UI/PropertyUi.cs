using Godot;
using Godot.Collections;
using System;

namespace MyProject
{
    public partial class PropertyUi : Control
    {
        [Export] public Button close_button;
        [Export] public GridContainer StateAreas;
        [Export] public GridContainer TalentAreas;

        private static readonly PackedScene StateCard = GD.Load<PackedScene>("res://UI/States.tscn");
        private static readonly PackedScene TalentCard = GD.Load<PackedScene>("res://UI/Talents.tscn");
        private static readonly Color EmptySlotTextColor = new(0.56f, 0.72f, 0.83f, 1f);
        private static readonly Color EquippedSlotTextColor = new(0.988f, 0.969f, 0.902f, 1f);
        private static readonly Color DefaultWellBg = new(0.012f, 0.067f, 0.114f, 0.96f);
        private static readonly Color DefaultWellBorder = new(0.157f, 0.365f, 0.498f, 0.88f);

        private PlayerManager _player;
        private Label _emptyStates;
        private Label _emptyTraits;
        private Label _emptyImportantItems;
        private GridContainer _importantItemSlots;
        private Panel _importantItemCard;
        private (ProgressBar Bar, Label Text) _health;
        private (ProgressBar Bar, Label Text) _armor;
        private PropertyAttributeCard _strength;
        private PropertyAttributeCard _agility;
        private PropertyAttributeCard _intelligence;
        private WarehouseDetails _equipmentDetails;
        private (EquipmentSlot Slot, string DefaultTitle, Panel Well, Button HitArea, TextureRect Icon, TextureRect Plus, Label Name)[] _equipmentSlots;

        public override void _Ready()
        {
            _emptyStates = GetNode<Label>("%EmptyStates");
            _emptyTraits = GetNode<Label>("%EmptyTraits");
            _emptyImportantItems = GetNode<Label>("%EmptyImportantItems");
            _importantItemSlots = GetNode<GridContainer>("%ImportantItemSlots");
            _importantItemCard = GetNode<Panel>("%ImportantItemCard");
            _health = (GetNode<ProgressBar>("%HealthBar"), GetNode<Label>("%HealthText"));
            _armor = (GetNode<ProgressBar>("%ArmorBar"), GetNode<Label>("%ArmorText"));
            var attributes = GetNode<Control>("%Attributes");
            _strength = attributes.GetNode<PropertyAttributeCard>("Strength");
            _agility = attributes.GetNode<PropertyAttributeCard>("Agility");
            _intelligence = attributes.GetNode<PropertyAttributeCard>("Intelligence");
            _equipmentDetails = GetNode<WarehouseDetails>("WarehouseDetails");
            _equipmentDetails.EnableButtonFeedback();

            ButtonPressScale.AttachWithClick(close_button);
            close_button.Pressed += Hide;

            _player = PlayerManager.Instance;
            if (_player == null) return;

            BindEquipmentSlots();
            VisibilityChanged += RefreshWhenVisible;
            _player.GetItem += RefreshAttributes;
            _player.ImportantItemsChanged += RefreshImportantItems;
            _player.GetItem2 += SpawnStateList;
            _player.GetTalent += SpawnTalentList;
            _player.EquipmentChanged += RefreshEquipmentSlots;

            RefreshPanel();
        }

        public override void _ExitTree()
        {
            close_button.Pressed -= Hide;
            if (!GodotObject.IsInstanceValid(_player)) return;

            VisibilityChanged -= RefreshWhenVisible;
            _player.GetItem -= RefreshAttributes;
            _player.ImportantItemsChanged -= RefreshImportantItems;
            _player.GetItem2 -= SpawnStateList;
            _player.GetTalent -= SpawnTalentList;
            _player.EquipmentChanged -= RefreshEquipmentSlots;
        }

        private void RefreshWhenVisible()
        {
            if (IsVisibleInTree()) RefreshPanel();
            else _equipmentDetails.Hide();
        }

        private void RefreshPanel()
        {
            RefreshAttributes();
            RefreshEquipmentSlots();
            RefreshImportantItems();
            SpawnStateList(_player.GetStateArray());
            SpawnTalentList(_player.GetTalentID());
        }

        private void RefreshImportantItems()
        {
            foreach (Node card in _importantItemSlots.GetChildren())
            {
                if (card == _importantItemCard) continue;
                _importantItemSlots.RemoveChild(card);
                card.QueueFree();
            }

            var items = ConfigManager.Instance.itemDic;
            foreach (int id in _player.GetImportantItemIds())
            {
                if (!items.TryGetValue(id, out var item)) continue;
                var card = (Panel)_importantItemCard.Duplicate();
                card.UniqueNameInOwner = false;
                card.TooltipText = item.Name;
                var name = card.GetNode<Label>("Name");
                name.Text = global::Item.IsTool(item) ? item.Name[global::Item.ToolNamePrefix.Length..] : item.Name;
                if (item.Rarity is >= 1 and <= 4)
                {
                    var accent = WarehouseItem.GetRarityStyle(item.Rarity).Accent;
                    name.AddThemeColorOverride("font_color", accent);
                    card.AddThemeStyleboxOverride("panel", MakeSlotWellStyle(accent, 0.72f));
                }
                card.GetNode<TextureRect>("Icon").Texture = global::Item.GetIcon(item);
                _importantItemSlots.AddChild(card);
                card.Show();
            }

            bool isEmpty = _importantItemSlots.GetChildCount() == 1;
            _importantItemSlots.Visible = !isEmpty;
            _emptyImportantItems.Visible = isEmpty;
        }

        private void BindEquipmentSlots()
        {
            var slots = GetNode<Control>("%Slots");
            var types = Enum.GetValues<EquipmentSlot>();
            _equipmentSlots = new (EquipmentSlot, string, Panel, Button, TextureRect, TextureRect, Label)[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var slot = types[i];
                var card = slots.GetNode<Control>(slot.ToString());
                var well = card.GetNode<Panel>("Well");
                var button = card.GetNode<Button>("HitArea");
                var label = card.GetNode<Label>("Name");
                string defaultTitle = label.Text;
                _equipmentSlots[i] = (slot, defaultTitle, well, button, card.GetNode<TextureRect>("Icon"),
                    card.GetNode<TextureRect>("Plus"), label);
                ButtonPressScale.AttachWithClick(button, card);
                button.Pressed += () => OnEquipmentSlotPressed(slot, defaultTitle);
            }
        }

        private void OnEquipmentSlotPressed(EquipmentSlot slot, string slotName)
        {
            int itemId = _player.GetEquippedItem(slot);
            if (itemId != 0)
            {
                _equipmentDetails.OpenEquipped(slot, itemId);
            }
            else if (UIManager.Instance.ShowUI(Paths.WarehouseUI) is WarehouseUI warehouse)
            {
                warehouse.OpenEquipmentPicker(slot, slotName);
            }
        }

        private void RefreshEquipmentSlots()
        {
            var items = ConfigManager.Instance?.itemDic;
            foreach (var (slot, defaultTitle, well, button, icon, plus, label) in _equipmentSlots)
            {
                int itemId = _player.GetEquippedItem(slot);
                bool equipped = itemId != 0 && items != null && items.TryGetValue(itemId, out _);
                icon.Visible = equipped;
                plus.Visible = !equipped;
                icon.Texture = equipped ? UIManager.Instance.GetItemIcon(itemId) : null;

                if (equipped && items.TryGetValue(itemId, out var item))
                {
                    label.Text = item.Name;
                    label.AddThemeColorOverride("font_color", EquippedSlotTextColor);
                    button.TooltipText = item.Name;
                    Color border = item.Rarity is >= 1 and <= 4
                        ? WarehouseItem.GetRarityStyle(item.Rarity).Accent
                        : DefaultWellBorder;
                    well.AddThemeStyleboxOverride("panel", MakeSlotWellStyle(border, 0.90f));
                }
                else
                {
                    label.Text = defaultTitle;
                    label.AddThemeColorOverride("font_color", EmptySlotTextColor);
                    button.TooltipText = $"选择{defaultTitle}";
                    well.AddThemeStyleboxOverride("panel", MakeSlotWellStyle(DefaultWellBorder, 0.88f, isDefault: true));
                }
            }

            if (_equipmentDetails.Visible) _equipmentDetails.RefreshInventory();
        }

        private static StyleBoxFlat MakeSlotWellStyle(Color border, float borderAlpha, bool isDefault = false)
        {
            var c = border;
            c.A = borderAlpha;
            var bg = isDefault ? DefaultWellBg : DefaultWellBg.Lerp(border, 0.08f);
            return new StyleBoxFlat
            {
                BgColor = bg,
                BorderColor = c,
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 14,
                CornerRadiusTopRight = 14,
                CornerRadiusBottomLeft = 14,
                CornerRadiusBottomRight = 14
            };
        }

        public void RefreshAttributes()
        {
            if (_player == null) return;

            UpdateVital(_health, _player.Hp, _player.MaxHp);
            UpdateVital(_armor, _player.Armor, _player.MaxArmor);
            _armor.Bar.Visible = _player.Armor > 0;
            var original = _player.BaseAttributes;
            _strength.UpdateValues(original.Strength, _player.Strength, _player.Strength_exp);
            _agility.UpdateValues(original.Agility, _player.Agility, _player.Agility_exp);
            _intelligence.UpdateValues(original.Intelligence, _player.Intelligence, _player.Intelligence_exp);
        }

        private static void UpdateVital((ProgressBar Bar, Label Text) vital, double value, double maximum)
        {
            vital.Bar.MaxValue = Math.Max(0, maximum);
            vital.Bar.Value = Math.Clamp(value, 0, vital.Bar.MaxValue);
            vital.Text.Text = $"{value:0.#} / {maximum:0.#}";
        }

        public void SpawnStateList(Array<int> states)
        {
            ClearCards(StateAreas);
            foreach (int id in states)
            {
                var card = StateCard.Instantiate<States>();
                card.ID = id;
                ButtonPressScale.AttachWithClick(card.HitArea, card);
                StateAreas.AddChild(card);
            }
            bool isEmpty = StateAreas.GetChildCount() == 0;
            StateAreas.Visible = !isEmpty;
            _emptyStates.Visible = isEmpty;
        }

        public void SpawnTalentList(Array<int> talents)
        {
            ClearCards(TalentAreas);
            foreach (int id in talents)
            {
                var card = TalentCard.Instantiate<Talents>();
                ButtonPressScale.AttachWithClick(card.HitArea, card);
                TalentAreas.AddChild(card);
                card.Setup(id);
            }
            bool isEmpty = TalentAreas.GetChildCount() == 0;
            TalentAreas.Visible = !isEmpty;
            _emptyTraits.Visible = isEmpty;
        }

        private static void ClearCards(GridContainer grid)
        {
            foreach (Node child in grid.GetChildren())
            {
                grid.RemoveChild(child);
                child.QueueFree();
            }
        }
    }
}
