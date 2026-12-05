using Godot;
using System;
using System.Collections.Generic;

namespace MyProject
{
    public partial class MainUI : Control
    {
        [Export] public Button propertyBtn;
        [Export] public TextureButton sleepBtn;

        private const string FacilityAssets = "res://Assets/Images/UI/Main/";
        private static readonly Vector2I FacilityIconSize = new(52, 48);
        private readonly List<(TextureButton Button, Marker2D Anchor)> _entries = new();
        private Control _entryLayer;
        private Control[] _fixedHud;

        // Called when the node enters the scene tree for the first time.
        public override void _Ready()
        {
            CreateFacilityEntries();
            propertyBtn.Pressed += EnterPro;
            sleepBtn.Pressed += () =>
            {
                CommonTips tips = new CommonTips();
                if (PlayerManager.Instance.Hunger != 1)
                {
                    tips = UIManager.Instance.ShowCommonTips("上床休息", "是否确定上床休息并结束今天？");
                }
                else
                {
                    tips = UIManager.Instance.ShowCommonTips("上床休息", "你非常饥饿！现在睡觉可能就见不到明天的太阳了，是否确定睡觉？");
                }
                tips.OnConfirm = () =>
                    {
                        do
                        {
                            GameManager.Instance.AdvanceTime();
                        }
                        while (GameManager.Instance.CurrentTimePeriod != 0);

                        // 睡觉补满所有体力（锻炼、基地、探索）
                        PlayerManager.Instance.SleepRefillAll();

                        // 跨天到早晨后，弹出当天日记（逐字打印）
                        StartMenu.OpenDiary();

                        // 睡觉即存档：把当前天数+剧本写进存档
                        // 这样"继续游戏"就能恢复到这一天的早上
                        SaveManager.Instance.Save();
                    };
            };
        }

        private void CreateFacilityEntries()
        {
            _entryLayer = GetNode<Control>("FacilityEntries");
            _fixedHud = [propertyBtn, sleepBtn, GetNode<Control>("Sta_Hun"), GetNode<Control>("Clock")];
            var rooftop = GetTree().GetFirstNodeInGroup("base_facility_anchors");
            if (rooftop == null) return;

            var entryScene = GD.Load<PackedScene>("res://UI/FacilityEntry.tscn");
            var icons = GD.Load<Texture2D>(FacilityAssets + "facility_entry_icons.png");
            using var plate = GD.Load<Texture2D>(FacilityAssets + "facility_entry.png").GetImage();
            var hitArea = new Bitmap();
            hitArea.CreateFromImageAlpha(plate);

            var warehouse = rooftop.GetNode<Warehouse>("Warehouse");
            var tent = rooftop.GetNode<Tent>("Tent");
            var workstation = rooftop.GetNode<Workstation>("Workstation");
            var plant = rooftop.GetNode<Plant>("Plant");
            var train = rooftop.GetNode<Train>("Train");
            AddEntry(warehouse, "仓库", GetAtlasIcon(0), warehouse.OpenWarehouse);
            AddEntry(tent, "帐篷", GetAtlasIcon(1), tent.OpenTentUI);
            AddEntry(workstation, "工作台", GetAtlasIcon(2), workstation.OpenWorkstation);
            AddEntry(plant, "种植区", GetAtlasIcon(3), plant.OpenPlantUI);
            AddEntry(train, "自律区", GetAtlasIcon(4), train.OpenTrainUI);
            AddEntry(rooftop.GetNode<Node2D>("Radio"), "收音机",
                GD.Load<Texture2D>(FacilityAssets + "facility_radio.png"));

            var door = rooftop.GetNode<Door>("Door");
            var exploreEntry = AddEntry(door, "外出探索",
                GD.Load<Texture2D>("res://Assets/Images/UI/Explore/RoomChoose/enter.png"), door.OpenDoor);
            exploreEntry.Size = new Vector2(260, exploreEntry.Size.Y);

            AtlasTexture GetAtlasIcon(int index) => new()
            {
                Atlas = icons,
                Region = new Rect2(index * FacilityIconSize.X, 0, FacilityIconSize.X, FacilityIconSize.Y),
                FilterClip = true,
            };

            TextureButton AddEntry(Node2D facility, string label, Texture2D icon, Action open = null)
            {
                var button = entryScene.Instantiate<TextureButton>();
                button.Name = facility.Name;
                var title = button.GetNode<Label>("Label");
                title.Text = label;
                button.GetNode<TextureRect>("Icon").Texture = icon;
                if (label.Length == 2 || open == null) button.Size = button.CustomMinimumSize;
                if (open == null)
                {
                    button.MouseFilter = MouseFilterEnum.Ignore;
                    button.FocusMode = FocusModeEnum.None;
                    button.GetNode<TextureRect>("Arrow").Hide();
                    title.OffsetRight = -14;
                }
                else
                {
                    button.TextureClickMask = hitArea;
                    button.Pressed += open;
                }
                _entryLayer.AddChild(button);
                _entries.Add((button, facility.GetNode<Marker2D>("EntryAnchor")));
                return button;
            }
        }

        public override void _Process(double delta)
        {
            if (_entries.Count == 0 || !IsVisibleInTree()) return;

            _entryLayer.Visible = !UIManager.Instance.IsSceneClickBlocked();
            if (!_entryLayer.Visible) return;

            var screen = new Rect2(Vector2.Zero, _entryLayer.Size);
            var toEntryLayer = _entryLayer.GetGlobalTransformWithCanvas().AffineInverse();
            foreach (var (button, anchor) in _entries)
            {
                if (!IsInstanceValid(anchor) || !anchor.IsVisibleInTree())
                {
                    button.Hide();
                    continue;
                }

                Vector2 tip = toEntryLayer * anchor.GetGlobalTransformWithCanvas().Origin;
                button.Position = (tip - new Vector2(button.Size.X / 2, button.Size.Y)).Round();
                var bounds = button.GetRect();
                button.Visible = screen.Encloses(bounds) && !OverlapsFixedHud(bounds);
            }
        }

        private bool OverlapsFixedHud(Rect2 bounds)
        {
            foreach (var panel in _fixedHud)
                if (panel.IsVisibleInTree() && panel.GetRect().Intersects(bounds)) return true;
            return false;
        }

        private void EnterPro()
        {
            UIManager.Instance?.ShowUI(Paths.PropertyUI);
        }

    }
}
