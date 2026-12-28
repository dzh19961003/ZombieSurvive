using Godot;
using System.Collections.Generic;
using MyProject;

public partial class PlantPanel : Control
{
    private const int Columns = 2;
    private const int PlotCapacity = 6;
    private const float PlotWidth = 361f;
    private const float PlotHeight = 244f;
    private const float PlotRowStride = 266f;
    private const string ArtPath = "res://Assets/Images/UI/building/plant/";
    private static readonly Vector2 FirstPlotPosition = new(61f, 50f);
    private static readonly string[] GrowthStages = { "seed", "sprout", "growing", "ripe" };

    private sealed record Plot(Button HitArea, Control EmptyState, TextureRect Crop, TextureRect Marker,
        Panel Track, ProgressBar Progress, Label Days);
    private sealed record CropArt(Texture2D[] Stages, Texture2D Marker);

    private readonly List<Plot> _plots = new();
    private readonly Dictionary<int, CropArt> _growthArt = new();
    private readonly StyleBoxFlat _growingFill = BarStyle(new Color("#4b895e"), 18);
    private readonly StyleBoxFlat _ripeFill = BarStyle(new Color("#40974f"), 18);
    private StyleBoxFlat _growingTrackStyle;
    private StyleBoxFlat _ripeTrackStyle;

    private Control _bedClip;
    private Control _plotsRoot;
    private TextureRect _damagedMiddle;
    private TextureRect _repairedBottom;
    private Control _lockedMidHint;
    private Control _lockedBotHint;
    private PlantCropPicker _picker;
    private int _slotCount = -1;

    public override void _Ready()
    {
        LoadGrowthArt(11, "carrot");
        LoadGrowthArt(12, "chili");
        LoadGrowthArt(13, "potato");

        _growingTrackStyle = BarStyle(new Color("#0c1f30"), 22);
        _growingTrackStyle.BorderColor = new Color("#6b93ad");
        _growingTrackStyle.SetBorderWidthAll(2);

        _ripeTrackStyle = BarStyle(new Color("#0c1f30"), 22);
        _ripeTrackStyle.BorderColor = new Color("#8bf09c");
        _ripeTrackStyle.SetBorderWidthAll(2);

        _bedClip = GetNode<Control>("BedShell/BedClip");
        _plotsRoot = _bedClip.GetNode<Control>("PlotsRoot");
        _damagedMiddle = _bedClip.GetNode<TextureRect>("BedVisual/DamagedMiddle");
        _repairedBottom = _bedClip.GetNode<TextureRect>("BedVisual/RepairedBottom");
        _lockedMidHint = _bedClip.GetNode<Control>("LockedMidHint");
        _lockedBotHint = _bedClip.GetNode<Control>("LockedBotHint");
        _picker = GetNode<PlantCropPicker>("CropPicker");

        VisibilityChanged += OnVisibilityChanged;
        _picker.VisibilityChanged += OnPickerVisibilityChanged;
        CallDeferred(nameof(DeferredInit));
    }

    private void DeferredInit()
    {
        if (PlayerManager.Instance is { } player)
            player.GetItem += OnPlayerDataChanged;
        Refresh();
    }

    public override void _ExitTree()
    {
        if (PlayerManager.Instance is { } player)
            player.GetItem -= OnPlayerDataChanged;
    }

    private void OnPlayerDataChanged() => CallDeferred(nameof(Refresh));

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree()) Refresh();
        else _picker.Hide();
    }

    private void OnPickerVisibilityChanged()
    {
        foreach (var plot in _plots)
            plot.HitArea.Disabled = _picker.Visible;
    }

    private void Refresh()
    {
        if (PlantManager.Instance is not { } manager || !IsVisibleInTree()) return;

        int count = manager.GetPlantSlotCount();
        if (_slotCount != count) BuildPlots(count);

        var crops = ConfigManager.Instance?.roofPlantsItemDic;
        for (int slot = 0; slot < _plots.Count; slot++)
        {
            Plot plot = _plots[slot];
            int id = manager.GetPlantSlot(slot, out int progress);
            bool planted = crops != null && crops.TryGetValue(id, out _);
            plot.EmptyState.Visible = !planted;
            plot.HitArea.TooltipText = "播种";
            plot.Crop.Visible = planted;
            plot.Marker.Hide();
            plot.Track.Visible = planted;
            if (!planted) continue;

            var crop = crops[id];
            bool ripe = progress >= crop.Progress;
            if (_growthArt.TryGetValue(crop.ItemID, out var art))
            {
                int stage = ripe ? 3 : 5L * progress < crop.Progress ? 0 : 2L * progress < crop.Progress ? 1 : 2;
                plot.Crop.Texture = art.Stages[stage];
                plot.Marker.Texture = art.Marker;
                plot.Marker.Show();
            }
            else
            {
                plot.Crop.Texture = PlantCropPicker.GetCropIcon(crop.ItemID);
            }

            plot.Track.AddThemeStyleboxOverride("panel", ripe ? _ripeTrackStyle : _growingTrackStyle);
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
        _growthArt.Add(itemId, new CropArt(textures, GD.Load<Texture2D>($"{ArtPath}marker-{crop}.png")));
    }

    private void BuildPlots(int count)
    {
        _slotCount = count;
        foreach (var plot in _plots)
        {
            _plotsRoot.RemoveChild(plot.HitArea);
            plot.HitArea.QueueFree();
        }
        _plots.Clear();

        _bedClip.Visible = count > 0;
        _damagedMiddle.Visible = count <= Columns;
        _repairedBottom.Visible = count > 2 * Columns;
        _lockedMidHint.Visible = count > 0 && count <= Columns;
        _lockedBotHint.Visible = count > 0 && count <= 2 * Columns;

        for (int slot = 0; slot < Mathf.Min(count, PlotCapacity); slot++)
        {
            var position = FirstPlotPosition + new Vector2(slot % Columns * PlotWidth, slot / Columns * PlotRowStride);
            _plots.Add(CreatePlot(slot, position));
        }
    }

    private Plot CreatePlot(int slot, Vector2 position)
    {
        var hit = new Button
        {
            Name = $"Plot{slot + 1}",
            Position = position,
            Size = new Vector2(PlotWidth, PlotHeight),
            Disabled = _picker.Visible,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        hit.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("disabled", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("hover", BarStyle(new Color(1, 1, 1, 0.09f), 10));
        hit.AddThemeStyleboxOverride("pressed", BarStyle(new Color(1, 1, 1, 0.15f), 10));
        ButtonPressScale.AttachWithClick(hit);
        hit.Pressed += () => OnPlotPressed(slot);
        _plotsRoot.AddChild(hit);

        var emptyState = new Control
        {
            Size = new Vector2(PlotWidth, PlotHeight),
            MouseFilter = MouseFilterEnum.Ignore
        };
        hit.AddChild(emptyState);

        var shovel = new Panel
        {
            Position = new Vector2((PlotWidth - 104f) / 2f, 38f),
            Size = new Vector2(104f, 104f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var shovelStyle = BarStyle(new Color(0.035f, 0.106f, 0.165f, 0.90f), 52);
        shovelStyle.BorderColor = new Color("#598ca8");
        shovelStyle.SetBorderWidthAll(3);
        shovel.AddThemeStyleboxOverride("panel", shovelStyle);
        emptyState.AddChild(shovel);

        var shovelIcon = PlantCropPicker.MakeIcon(new Vector2(15f, 15f), new Vector2(74f, 74f));
        shovelIcon.Texture = GD.Load<Texture2D>($"{ArtPath}plant-shovel.png");
        shovel.AddChild(shovelIcon);

        var emptyPill = new Panel
        {
            Position = new Vector2((PlotWidth - 152f) / 2f, PlotHeight - 58f),
            Size = new Vector2(152f, 38f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var emptyPillStyle = BarStyle(new Color(0.031f, 0.102f, 0.157f, 0.84f), 16);
        emptyPillStyle.BorderColor = new Color(0.369f, 0.596f, 0.729f, 0.55f);
        emptyPillStyle.SetBorderWidthAll(2);
        emptyPill.AddThemeStyleboxOverride("panel", emptyPillStyle);
        emptyState.AddChild(emptyPill);

        var emptyLabel = new Label
        {
            Text = "点击播种",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        emptyLabel.AddThemeFontSizeOverride("font_size", 24);
        emptyLabel.AddThemeColorOverride("font_color", new Color("#b7d9ee"));
        emptyPill.AddChild(emptyLabel);
        emptyLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var crop = PlantCropPicker.MakeIcon(new Vector2((PlotWidth - 184f) / 2f, 2f), new Vector2(184f, 184f));
        crop.TextureFilter = TextureFilterEnum.Linear;
        hit.AddChild(crop);

        var marker = PlantCropPicker.MakeIcon(new Vector2(PlotWidth - 92f, 10f), new Vector2(78f, 64f));
        marker.TextureFilter = TextureFilterEnum.Linear;
        hit.AddChild(marker);

        var track = new Panel
        {
            Position = new Vector2(24f, PlotHeight - 56f),
            Size = new Vector2(PlotWidth - 48f, 44f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        track.AddThemeStyleboxOverride("panel", _growingTrackStyle);
        hit.AddChild(track);

        var progress = new ProgressBar
        {
            Position = new Vector2(3f, 3f),
            Size = track.Size - new Vector2(6f, 6f),
            ShowPercentage = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        progress.AddThemeStyleboxOverride("background", new StyleBoxEmpty());
        track.AddChild(progress);

        var days = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore
        };
        days.AddThemeFontSizeOverride("font_size", 26);
        days.AddThemeConstantOverride("outline_size", 4);
        days.AddThemeColorOverride("font_color", new Color("#fcf7e6"));
        days.AddThemeColorOverride("font_outline_color", new Color("#102334"));
        track.AddChild(days);
        days.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        return new Plot(hit, emptyState, crop, marker, track, progress, days);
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

        var ripePlant = _plots[slot].Crop.Texture;
        int count = manager.HarvestSlot(slot);
        if (count > 0)
            UIManager.Instance?.ShowHarvestActivity(ripePlant, crop.ItemID, count);
    }

    private static StyleBoxFlat BarStyle(Color color, int radius = 10) => new()
    {
        BgColor = color,
        CornerRadiusTopLeft = radius,
        CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius,
        CornerRadiusBottomRight = radius
    };
}
