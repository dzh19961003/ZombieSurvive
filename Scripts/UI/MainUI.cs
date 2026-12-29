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
        private const string SweepShaderPath = "res://Assets/Images/UI/Explore/weather_badge_sweep.gdshader";
        private static readonly Vector2I FacilityIconSize = new(52, 48);
        private static readonly Color LockedFacilityText = new(0.81f, 0.81f, 0.81f);
        private readonly List<(TextureButton Button, Marker2D Anchor)> _entries = new();
        private readonly List<Action> _refreshFacilityLocks = new();
        private readonly List<(string TaskId, ColorRect Overlay)> _tutorialSweeps = new();
        private Control _entryLayer;
        private List<Control> _fixedHud;
        private ColorRect _lightningFlash;
        private Tween _lightningTween;

        // Called when the node enters the scene tree for the first time.
        public override void _Ready()
        {
            _lightningFlash = GetNode<ColorRect>("LightningFlash");
            Hidden += StopLightningFlash;
            CreateFacilityEntries();
            if (OS.IsDebugBuild())
            {
                var menu = new GmMenu { Name = "GmMenu" };
                AddChild(menu);
                _fixedHud.Add(menu.Toggle);
                _fixedHud.Add(menu.Dropdown);
            }
            ButtonPressScale.AttachButtonsWithClick(propertyBtn, sleepBtn);
            propertyBtn.Pressed += EnterPro;
            sleepBtn.Pressed += () =>
            {
                CommonTips tips;
                if (PlayerManager.Instance.Hunger != 1)
                {
                    tips = UIManager.Instance.ShowCommonTips("上床休息", "是否确定上床休息并结束今天？");
                }
                else
                {
                    tips = UIManager.Instance.ShowCommonTips("上床休息", "你非常饥饿！现在睡觉可能就见不到明天的太阳了，是否确定睡觉？");
                }
                tips.EnableButtonFeedback();
                tips.OnConfirm = () =>
                    {
                        double tentHealing = UIManager.Instance.CompleteSleep();
                        if (GameManager.Instance.RunFailed) return;

                        // 跨天到早晨后，弹出当天日记（逐字打印）
                        StartMenu.OpenDiary(tentHealing);

                        // 睡觉即存档：把当前天数+剧本写进存档
                        // 这样"继续游戏"就能恢复到这一天的早上
                        SaveManager.Instance.Save();
                    };
            };
        }

        internal void PlayLightningFlash()
        {
            if (!IsVisibleInTree() || UIManager.Instance.IsSceneClickBlocked()) return;

            StopLightningFlash();
            _lightningFlash.Color = new Color(1, 1, 1, 0.85f);
            _lightningTween = CreateTween();
            _lightningTween.TweenProperty(_lightningFlash, "color:a", 0f, 0.08);
            _lightningTween.TweenInterval(0.07);
            _lightningTween.TweenProperty(_lightningFlash, "color:a", 0.65f, 0.0);
            _lightningTween.TweenProperty(_lightningFlash, "color:a", 0f, 0.16);
        }

        internal void StopLightningFlash()
        {
            _lightningTween?.Kill();
            _lightningTween = null;
            _lightningFlash.Color = new Color(1, 1, 1, 0);
        }

        private void CreateFacilityEntries()
        {
            _entryLayer = GetNode<Control>("FacilityEntries");
            _fixedHud =
            [
                propertyBtn, sleepBtn,
                GetNode<Control>("Sta_Hun/Hunger"), GetNode<Control>("Sta_Hun/Stamina"), GetNode<Control>("Sta_Hun/Clock")
            ];
            var rooftop = GetTree().GetFirstNodeInGroup("base_facility_anchors");
            if (rooftop == null) return;

            var entryScene = GD.Load<PackedScene>("res://UI/FacilityEntry.tscn");
            var icons = GD.Load<Texture2D>(FacilityAssets + "facility_entry_icons.png");
            var lockedIcons = GD.Load<Texture2D>(FacilityAssets + "facility_entry_locked_icons.png");
            var lockedPlate = GD.Load<Texture2D>(FacilityAssets + "facility_entry_locked.png");
            using var plate = GD.Load<Texture2D>(FacilityAssets + "facility_entry.png").GetImage();
            var hitArea = new Bitmap();
            hitArea.CreateFromImageAlpha(plate);

            var warehouse = rooftop.GetNode<Warehouse>("Warehouse");
            var tent = rooftop.GetNode<Tent>("Tent");
            var workstation = rooftop.GetNode<Workstation>("Workstation");
            var plant = rooftop.GetNode<Plant>("Plant");
            var train = rooftop.GetNode<Train>("Train");
            var warehouseEntry = AddEntry(warehouse, "仓库", GetAtlasIcon(icons, 0), warehouse.OpenWarehouse);
            AddTutorialSweep(warehouseEntry, TaskManager.TaskDay1EatAtWarehouse);
            AddEntry(tent, "帐篷", GetAtlasIcon(icons, 1), tent.OpenTentUI);
            AddLockableEntry(workstation, "工作台", 2, workstation.OpenWorkstation,
                () => PlayerManager.Instance?.WorkstationUnlocked == true);
            AddLockableEntry(plant, "种植区", 3, plant.OpenPlantUI,
                () => PlantManager.Instance?.PlantUnlocked == true);
            AddLockableEntry(train, "自律区", 4, train.OpenTrainUI,
                () => PlayerManager.Instance?.TrainUnlocked == true);
            var radio = rooftop.GetNode<global::Radio>("Radio");
            var radioEntry = AddEntry(radio, "收音机",
                GD.Load<Texture2D>(FacilityAssets + "facility_radio.png"), radio.OpenRadioUI);
            AddTutorialSweep(radioEntry, TaskManager.TaskDay1CheckRadio);

            var door = rooftop.GetNode<Door>("Door");
            var exploreEntry = AddEntry(door, "外出探索",
                GD.Load<Texture2D>("res://Assets/Images/UI/Explore/RoomChoose/enter.png"), door.OpenDoor);
            exploreEntry.TextureNormal = GD.Load<Texture2D>(FacilityAssets + "facility_explore_plate.png");
            exploreEntry.Size = new Vector2(260, exploreEntry.Size.Y);
            AddTutorialSweep(exploreEntry, TaskManager.TaskFindResources);

            static AtlasTexture GetAtlasIcon(Texture2D atlas, int index) => new()
            {
                Atlas = atlas,
                Region = new Rect2(index * FacilityIconSize.X, 0, FacilityIconSize.X, FacilityIconSize.Y),
                FilterClip = true,
            };

            void AddLockableEntry(Node2D facility, string label, int iconIndex, Action open, Func<bool> isUnlocked)
            {
                var unlockedIcon = GetAtlasIcon(icons, iconIndex);
                var lockedIcon = GetAtlasIcon(lockedIcons, iconIndex);
                var button = AddEntry(facility, label, unlockedIcon, open);
                var unlockedPlate = button.TextureNormal;
                var icon = button.GetNode<TextureRect>("Icon");
                var title = button.GetNode<Label>("Label");
                var unlockedText = title.GetThemeColor("font_color");
                var arrow = button.GetNode<TextureRect>("Arrow");
                var lockIndicator = button.GetNode<TextureRect>("Lock");

                _refreshFacilityLocks.Add(RefreshStyle);
                RefreshStyle();

                void RefreshStyle()
                {
                    bool locked = !isUnlocked();
                    if (locked == lockIndicator.Visible) return;

                    button.TextureNormal = locked ? lockedPlate : unlockedPlate;
                    icon.Texture = locked ? lockedIcon : unlockedIcon;
                    title.AddThemeColorOverride("font_color", locked ? LockedFacilityText : unlockedText);
                    arrow.Visible = !locked;
                    lockIndicator.Visible = locked;
                }
            }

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
                    ButtonPressScale.AttachWithClick(button);
                    button.Pressed += open;
                }
                _entryLayer.AddChild(button);
                _entries.Add((button, facility.GetNode<Marker2D>("EntryAnchor")));
                return button;
            }
        }

        private void AddTutorialSweep(TextureButton button, string taskId)
        {
            var material = new ShaderMaterial { Shader = GD.Load<Shader>(SweepShaderPath) };
            material.SetShaderParameter("use_plate_mask", true);
            material.SetShaderParameter("plate_mask", button.TextureNormal);
            var overlay = new ColorRect
            {
                Name = "TutorialSweep",
                Material = material,
                MouseFilter = MouseFilterEnum.Ignore,
                Visible = false,
            };
            button.AddChild(overlay);
            button.MoveChild(overlay, 0);
            overlay.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            _tutorialSweeps.Add((taskId, overlay));

            Tween sweep = null;
            overlay.VisibilityChanged += () =>
            {
                sweep?.Kill();
                sweep = null;
                if (!overlay.IsVisibleInTree()) return;

                material.SetShaderParameter("progress", 0f);
                sweep = overlay.CreateTween().SetLoops();
                sweep.TweenProperty(material, "shader_parameter/progress", 1f, 0.85).From(0f);
                sweep.TweenInterval(2.0);
            };
        }

        public override void _Process(double delta)
        {
            foreach (var (taskId, overlay) in _tutorialSweeps)
                overlay.Visible = TaskManager.Instance?.IsTaskActive(taskId) == true;

            if (_entries.Count == 0 || !IsVisibleInTree()) return;

            _entryLayer.Visible = !UIManager.Instance.IsSceneClickBlocked();
            if (!_entryLayer.Visible) return;

            foreach (var refresh in _refreshFacilityLocks)
                refresh();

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
