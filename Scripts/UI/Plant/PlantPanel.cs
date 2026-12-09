using Godot;
using System.Collections.Generic;
using MyProject;

public partial class PlantPanel : Control
{
    private const int Columns = 2;
    private const float PlotHeight = 293;
    private const float SoilInset = 65;
    private const float BedTop = 543;
    private const float BedAreaHeight = 1065;
    private const string ArtPath = "res://Assets/Images/UI/building/plant/";
    private static readonly string[] GrowthStages = { "seed", "sprout", "growing", "ripe" };

    private sealed record Plot(Button HitArea, Panel Shovel, TextureRect Crop, Panel Badge, TextureRect Icon,
        Panel Track, ProgressBar Progress, Label Days);

    private readonly List<Plot> _plots = new();
    private readonly Dictionary<int, Texture2D[]> _growthArt = new();
    private readonly StyleBoxFlat _growingFill = BarStyle(new Color("#4b895e"), 18);
    private readonly StyleBoxFlat _ripeFill = BarStyle(new Color("#40974f"), 18);
    private NinePatchRect _bed;
    private PlantCropPicker _picker;
    private Label _levelValue;
    private Label _plantedValue;
    private int _slotCount = -1;

    public override void _Ready()
    {
        LoadGrowthArt(11, "carrot");
        LoadGrowthArt(12, "chili");
        LoadGrowthArt(13, "potato");
        _bed = GetNode<NinePatchRect>("Bed");
        _picker = GetNode<PlantCropPicker>("CropPicker");
        _levelValue = GetNode<Label>("Summary/Pad/Row/LeftPart/LevelValue");
        _plantedValue = GetNode<Label>("Summary/Pad/Row/RightPart/PlantedValue");
        VisibilityChanged += OnVisibilityChanged;
        _picker.VisibilityChanged += OnPickerVisibilityChanged;
        CallDeferred(nameof(DeferredInit));
    }

    private void DeferredInit()
    {
        if (PlayerManager.Instance is { } player) player.GetItem += OnPlayerDataChanged;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (PlayerManager.Instance is { } player) player.GetItem -= OnPlayerDataChanged;
    }

    private void OnPlayerDataChanged() => CallDeferred(nameof(Refresh));

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree()) Refresh();
        else _picker.Hide();
    }

    private void OnPickerVisibilityChanged()
    {
        foreach (var plot in _plots) plot.HitArea.Disabled = _picker.Visible;
    }

    private void Refresh()
    {
        if (PlantManager.Instance is not { } manager || !IsVisibleInTree()) return;

        int count = manager.GetPlantSlotCount();
        if (_slotCount != count) BuildPlots(count);

        _levelValue.Text = $"Lv.{manager.PlantLevel}";
        _plantedValue.Text = $"{manager.GetPlantedCount()}/{count}";

        var crops = ConfigManager.Instance?.roofPlantsItemDic;
        for (int slot = 0; slot < _plots.Count; slot++)
        {
            Plot plot = _plots[slot];
            int id = manager.GetPlantSlot(slot, out int progress);
            bool planted = crops != null && crops.TryGetValue(id, out _);
            plot.Shovel.Visible = !planted;
            plot.HitArea.TooltipText = "播种";
            plot.Crop.Visible = planted;
            plot.Badge.Visible = planted;
            plot.Track.Visible = planted;
            if (!planted) continue;

            var crop = crops[id];
            Texture2D icon = PlantCropPicker.GetCropIcon(crop.ItemID);
            plot.Icon.Texture = icon;
            bool ripe = progress >= crop.Progress;
            plot.Crop.Texture = _growthArt.TryGetValue(crop.ItemID, out var stages)
                ? stages[ripe ? 3 : 5L * progress < crop.Progress ? 0 : 2L * progress < crop.Progress ? 1 : 2]
                : icon;
            plot.Progress.MaxValue = Mathf.Max(1, crop.Progress);
            plot.Progress.Value = ripe ? plot.Progress.MaxValue : progress;
            plot.Progress.AddThemeStyleboxOverride("fill", ripe ? _ripeFill : _growingFill);
            plot.Days.Text = ripe ? "可收获" :
                manager.GetRemainingDays(crop.Progress - progress) is int days ? $"预计剩余 {days} 天" : "暂未生长";
            plot.HitArea.TooltipText = PlantCropPicker.GetCropName(crop.ItemID);
        }
        _picker.Refresh();
    }

    private void LoadGrowthArt(int itemId, string crop)
    {
        var textures = new Texture2D[GrowthStages.Length];
        for (int stage = 0; stage < textures.Length; stage++)
            textures[stage] = GD.Load<Texture2D>($"{ArtPath}growth/{crop}-{GrowthStages[stage]}.png");
        _growthArt.Add(itemId, textures);
    }

    private void BuildPlots(int count)
    {
        _slotCount = count;
        _plots.Clear();
        foreach (var child in _bed.GetChildren())
        {
            _bed.RemoveChild(child);
            child.QueueFree();
        }

        _bed.Visible = count > 0;
        if (count == 0) return;

        int rows = (count + Columns - 1) / Columns;
        float height = rows * PlotHeight + SoilInset * 2;
        _bed.Position = new Vector2(_bed.Position.X, BedTop + (BedAreaHeight - height) / 2);
        _bed.Size = new Vector2(_bed.Size.X, height);
        float soilWidth = _bed.Size.X - SoilInset * 2;
        float plotWidth = soilWidth / Columns;
        for (int slot = 0; slot < count; slot++)
        {
            var position = new Vector2(SoilInset + (slot % Columns) * plotWidth, SoilInset + (slot / Columns) * PlotHeight);
            _plots.Add(CreatePlot(slot, position, plotWidth));
        }

        AddBoundary(new Vector2(SoilInset + plotWidth, SoilInset), new Vector2(0, rows * PlotHeight));
        for (int row = 1; row < rows; row++)
            AddBoundary(new Vector2(SoilInset, SoilInset + row * PlotHeight), new Vector2(soilWidth, 0));
    }

    private Plot CreatePlot(int slot, Vector2 position, float width)
    {
        var hit = new Button
        {
            Name = $"Plot{slot + 1}",
            Position = position,
            Size = new Vector2(width, PlotHeight),
            Disabled = _picker.Visible,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        hit.AddThemeFontSizeOverride("font_size", 62);
        hit.AddThemeColorOverride("font_color", new Color(0.82f, 0.88f, 0.94f, 0.84f));
        hit.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("hover", BarStyle(new Color(1, 1, 1, 0.12f)));
        hit.AddThemeStyleboxOverride("pressed", BarStyle(new Color(1, 1, 1, 0.18f)));
        hit.Pressed += () => OnPlotPressed(slot);
        _bed.AddChild(hit);

        var shovel = new Panel
        {
            Position = new Vector2((width - 104) / 2, (PlotHeight - 104) / 2),
            Size = new Vector2(104, 104), MouseFilter = MouseFilterEnum.Ignore
        };
        var shovelStyle = BarStyle(new Color(0.037f, 0.105f, 0.165f, 0.91f), 52);
        shovelStyle.BorderColor = new Color("#527991");
        shovelStyle.SetBorderWidthAll(3);
        shovel.AddThemeStyleboxOverride("panel", shovelStyle);
        hit.AddChild(shovel);
        var shovelIcon = PlantCropPicker.MakeIcon(new Vector2(13, 13), new Vector2(78, 78));
        shovelIcon.Texture = GD.Load<Texture2D>($"{ArtPath}plant-shovel.png");
        shovel.AddChild(shovelIcon);

        var crop = PlantCropPicker.MakeIcon(new Vector2((width - 206) / 2, 8), new Vector2(206, 206));
        hit.AddChild(crop);
        var badge = new Panel
        {
            Position = new Vector2(width - 82, 19), Size = new Vector2(62, 62),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var badgeStyle = BarStyle(new Color("#0c2841"));
        badgeStyle.SetBorderWidthAll(3);
        badgeStyle.BorderColor = new Color("#5382a9");
        badge.AddThemeStyleboxOverride("panel", badgeStyle);
        hit.AddChild(badge);
        var icon = PlantCropPicker.MakeIcon(new Vector2(6, 6), new Vector2(50, 50));
        badge.AddChild(icon);

        var track = new Panel
        {
            Position = new Vector2(30, PlotHeight - 68), Size = new Vector2(width - 60, 46),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var trackStyle = BarStyle(new Color("#102334"), 23);
        trackStyle.BorderColor = new Color("#6b8ba0");
        trackStyle.SetBorderWidthAll(2);
        track.AddThemeStyleboxOverride("panel", trackStyle);
        hit.AddChild(track);
        var progress = new ProgressBar
        {
            Position = new Vector2(4, 4), Size = track.Size - new Vector2(8, 8),
            ShowPercentage = false, MouseFilter = MouseFilterEnum.Ignore
        };
        progress.AddThemeStyleboxOverride("background", new StyleBoxEmpty());
        track.AddChild(progress);
        var days = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        days.AddThemeFontSizeOverride("font_size", 25);
        days.AddThemeConstantOverride("outline_size", 4);
        days.AddThemeColorOverride("font_outline_color", new Color("#132432"));
        track.AddChild(days);
        days.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var number = new Label
        {
            Text = (slot + 1).ToString(), Position = new Vector2(20, 16), Size = new Vector2(36, 34),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        number.AddThemeFontSizeOverride("font_size", 23);
        number.AddThemeColorOverride("font_color", new Color("#e6d3b8"));
        number.AddThemeColorOverride("font_outline_color", new Color("#172332"));
        number.AddThemeConstantOverride("outline_size", 5);
        hit.AddChild(number);
        return new Plot(hit, shovel, crop, badge, icon, track, progress, days);
    }

    private void AddBoundary(Vector2 origin, Vector2 direction)
    {
        var line = new Line2D { Width = 9, DefaultColor = new Color("#fff4e2"), Antialiased = true };
        Vector2 normal = direction.Orthogonal().Normalized();
        for (int i = 0; i <= 24; i++)
        {
            float t = i / 24f;
            line.AddPoint(origin + direction * t + normal * (4 * Mathf.Sin(t * Mathf.Tau)));
        }
        _bed.AddChild(line);
    }

    private void OnPlotPressed(int slot)
    {
        var manager = PlantManager.Instance;
        if (manager == null || _picker.Visible) return;
        if (manager.IsSlotAvailable(slot))
        {
            _picker.Open(slot);
            return;
        }

        int cfgID = manager.GetPlantSlot(slot, out int progress);
        if (ConfigManager.Instance?.roofPlantsItemDic?.TryGetValue(cfgID, out var crop) != true) return;
        if (progress < crop.Progress)
        {
            UIManager.Instance?.ShowCommonTips2("还没有到收获的时候");
            return;
        }

        int count = manager.HarvestSlot(slot);
        if (count > 0)
            UIManager.Instance?.ShowCommonTips2($"{PlantCropPicker.GetCropName(crop.ItemID)} ×{count} 已放入仓库", true);
    }

    private static StyleBoxFlat BarStyle(Color color, int radius = 10) => new()
    {
        BgColor = color,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius
    };
}
