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

        private PlayerManager _player;
        private Label _emptyStates;
        private Label _emptyTraits;
        private (ProgressBar Bar, Label Text) _health;
        private (ProgressBar Bar, Label Text) _armor;
        private (Label Value, ProgressBar Bar, Label Experience) _strength;
        private (Label Value, ProgressBar Bar, Label Experience) _agility;
        private (Label Value, ProgressBar Bar, Label Experience) _intelligence;
        private WarehouseDetails _equipmentDetails;
        private (EquipmentSlot Slot, Button HitArea, TextureRect Icon, TextureRect Plus, Label Name)[] _equipmentSlots;

        public override void _Ready()
        {
            _emptyStates = GetNode<Label>("%EmptyStates");
            _emptyTraits = GetNode<Label>("%EmptyTraits");
            _health = (GetNode<ProgressBar>("%HealthBar"), GetNode<Label>("%HealthText"));
            _armor = (GetNode<ProgressBar>("%ArmorBar"), GetNode<Label>("%ArmorText"));
            _strength = FindAttribute("Strength");
            _agility = FindAttribute("Agility");
            _intelligence = FindAttribute("Intelligence");
            _equipmentDetails = GetNode<WarehouseDetails>("WarehouseDetails");

            close_button.Pressed += Hide;

            _player = PlayerManager.Instance;
            if (_player == null) return;

            BindEquipmentSlots();
            var special = GetNode<Control>("Panel/Content/Sections/SpecialItems/Slots");
            foreach (var (slot, itemId) in new[] { ("Bandage", 2), ("Tools", 9), ("Ring", 8) })
                special.GetNode<TextureRect>($"{slot}/Icon").Texture = UIManager.GetMaterialIcon(itemId);
            VisibilityChanged += RefreshWhenVisible;
            _player.GetItem += RefreshAttributes;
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
            _player.GetItem2 -= SpawnStateList;
            _player.GetTalent -= SpawnTalentList;
            _player.EquipmentChanged -= RefreshEquipmentSlots;
        }

        private (Label Value, ProgressBar Bar, Label Experience) FindAttribute(string name)
        {
            return (GetNode<Label>($"%{name}Value"), GetNode<ProgressBar>($"%{name}Bar"),
                GetNode<Label>($"%{name}Experience"));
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
            SpawnStateList(_player.GetStateArray());
            SpawnTalentList(_player.GetTalentID());
        }

        private void BindEquipmentSlots()
        {
            var slots = GetNode<Control>("Panel/Content/Sections/Equipment/Slots");
            var types = Enum.GetValues<EquipmentSlot>();
            _equipmentSlots = new (EquipmentSlot, Button, TextureRect, TextureRect, Label)[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                var slot = types[i];
                var card = slots.GetNode<Control>(slot.ToString());
                var button = card.GetNode<Button>("HitArea");
                var label = card.GetNode<Label>("Name");
                _equipmentSlots[i] = (slot, button, card.GetNode<TextureRect>("Icon"),
                    card.GetNode<TextureRect>("Plus"), label);
                button.Pressed += () => OnEquipmentSlotPressed(slot, label.Text);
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
            foreach (var (slot, button, icon, plus, label) in _equipmentSlots)
            {
                int itemId = _player.GetEquippedItem(slot);
                icon.Visible = itemId != 0;
                plus.Visible = itemId == 0;
                icon.Texture = itemId != 0 ? UIManager.Instance.GetItemIcon(itemId) : null;
                button.TooltipText = itemId != 0
                    ? ConfigManager.Instance.itemDic[itemId].Name
                    : $"选择{label.Text}";
            }

            if (_equipmentDetails.Visible) _equipmentDetails.RefreshInventory();
        }

        public void RefreshAttributes()
        {
            if (_player == null) return;

            UpdateVital(_health, _player.Hp, _player.MaxHp);
            UpdateVital(_armor, _player.Armor, _player.MaxArmor);
            _armor.Bar.Visible = _player.Armor > 0;
            UpdateAttribute(_strength, _player.Strength, _player.Strength_exp);
            UpdateAttribute(_agility, _player.Agility, _player.Agility_exp);
            UpdateAttribute(_intelligence, _player.Intelligence, _player.Intelligence_exp);
        }

        private static void UpdateVital((ProgressBar Bar, Label Text) vital, double value, double maximum)
        {
            vital.Bar.MaxValue = Math.Max(0, maximum);
            vital.Bar.Value = Math.Clamp(value, 0, vital.Bar.MaxValue);
            vital.Text.Text = $"{value:0.#} / {maximum:0.#}";
        }

        private static void UpdateAttribute((Label Value, ProgressBar Bar, Label Experience) attribute,
            int value, int experience)
        {
            attribute.Value.Text = value.ToString();
            attribute.Bar.MaxValue = PlayerManager.ExpMax;
            attribute.Bar.Value = Mathf.Clamp(experience, 0, PlayerManager.ExpMax);
            attribute.Experience.Text = $"{experience} / {PlayerManager.ExpMax}";
        }

        public void SpawnStateList(Array<int> states)
        {
            ClearCards(StateAreas);
            foreach (int id in states)
            {
                var card = StateCard.Instantiate<States>();
                card.ID = id;
                StateAreas.AddChild(card);
            }
            _emptyStates.Visible = StateAreas.GetChildCount() == 0;
        }

        public void SpawnTalentList(Array<int> talents)
        {
            ClearCards(TalentAreas);
            foreach (int id in talents)
            {
                var card = TalentCard.Instantiate<Talents>();
                TalentAreas.AddChild(card);
                card.Setup(id);
            }
            _emptyTraits.Visible = TalentAreas.GetChildCount() == 0;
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
