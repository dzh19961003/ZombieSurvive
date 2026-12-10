using Godot;

public partial class ExploreRoomHeader : Control
{
    [Export] private ExploreStatusBar statusBar;
    [Export] private Label titleLabel;
    [Export] private Label roomNameLabel;
    [Export] private TextureRect roomProgressIcon;
    [Export] private Label roomProgressLabel;
    [Export] private ProgressBar roomProgressBar;
    [Export] private TextureRect noiseIcon;
    [Export] private Label noiseLabel;
    [Export] private ProgressBar noiseBar;

    private const double GainPreviewDuration = 0.5;
    private const double GainFillDuration = 0.22;
    private const double GainHoldDuration = 0.12;
    private ProgressBar roomProgressPreview;
    private ProgressBar noisePreview;

    internal event System.Action StatsRefreshed
    {
        add => statusBar.StatsRefreshed += value;
        remove => statusBar.StatsRefreshed -= value;
    }

    public override void _Ready() => statusBar.BindToGame(GetParent());

    public void RefreshStats() => statusBar.RefreshStats();

    public void SetLocation(string buildingName, string roomName)
    {
        titleLabel.Text = buildingName;
        roomNameLabel.Text = roomName;
    }

    public void SetStamina(int stamina) => statusBar.SetStamina(stamina);

    public void SetProgress(int remaining, int total)
    {
        total = Mathf.Max(0, total);
        int explored = GetExplored(remaining, total);
        roomProgressBar.MaxValue = Mathf.Max(1, total);
        roomProgressBar.Value = explored;
        if (roomProgressPreview != null)
        {
            roomProgressPreview.MaxValue = roomProgressBar.MaxValue;
            roomProgressPreview.Value = explored;
        }
        roomProgressLabel.Text = $"{explored}/{total}";
    }

    public void SetNoise(int noise)
    {
        noise = Mathf.Clamp(noise, 0, 100);
        noiseBar.Value = noise;
        if (noisePreview != null)
            noisePreview.Value = noise;
        noiseLabel.Text = $"{noise}%";
    }

    internal (Texture2D Texture, Vector2 Position) GetProgressIconTarget(int remaining, int total)
    {
        total = Mathf.Max(0, total);
        float ratio = GetExplored(remaining, total) / (float)Mathf.Max(1, total);
        return (roomProgressIcon.Texture, GetFillEnd(roomProgressBar, ratio));
    }

    internal (Texture2D Texture, Vector2 Position) GetNoiseIconTarget(int noise) =>
        (noiseIcon.Texture, GetFillEnd(noiseBar, Mathf.Clamp(noise, 0, 100) / 100f));

    internal void AppendSearchGain(Tween animation, int remaining, int total, int noise)
    {
        total = Mathf.Max(0, total);
        int explored = GetExplored(remaining, total);
        int displayedNoise = Mathf.Clamp(noise, 0, 100);

        animation.TweenCallback(Callable.From(() =>
        {
            roomProgressPreview ??= CreateGainPreview(roomProgressBar);
            noisePreview ??= CreateGainPreview(noiseBar);
            roomProgressPreview.Value = explored;
            noisePreview.Value = displayedNoise;
        }));
        animation.TweenInterval(GainPreviewDuration);
        animation.TweenProperty(roomProgressBar, "value", explored, GainFillDuration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.Parallel().TweenProperty(noiseBar, "value", displayedNoise, GainFillDuration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.TweenCallback(Callable.From(() =>
        {
            SetProgress(remaining, total);
            SetNoise(displayedNoise);
        }));
        animation.TweenInterval(GainHoldDuration);
    }

    private static int GetExplored(int remaining, int total) => total - Mathf.Clamp(remaining, 0, total);

    private static Vector2 GetFillEnd(ProgressBar bar, float ratio) =>
        bar.GetGlobalTransformWithCanvas() * new Vector2(bar.Size.X * ratio, bar.Size.Y / 2);

    private static ProgressBar CreateGainPreview(ProgressBar bar)
    {
        // 和战斗扣血条一样，将亮色层放在实条下方，只露出两者之间的差值。
        var preview = new ProgressBar
        {
            Name = "GainPreview",
            MouseFilter = MouseFilterEnum.Ignore,
            ShowBehindParent = true,
            ShowPercentage = false,
            FillMode = bar.FillMode,
            Step = 0,
            MaxValue = bar.MaxValue,
        };
        var fill = (StyleBoxFlat)bar.GetThemeStylebox("fill").Duplicate();
        fill.BgColor = fill.BgColor.Lightened(0.45f);
        preview.AddThemeStyleboxOverride("fill", fill);
        preview.AddThemeStyleboxOverride("background", bar.GetThemeStylebox("background"));
        bar.AddThemeStyleboxOverride("background", new StyleBoxEmpty());
        bar.AddChild(preview);
        preview.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        return preview;
    }
}
