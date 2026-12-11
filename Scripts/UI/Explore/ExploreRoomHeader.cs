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

    private const double GainFillDuration = 0.22;
    private const double GainHoldDuration = 0.12;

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
        roomProgressLabel.Text = $"{explored}/{total}";
    }

    public void SetNoise(int noise)
    {
        noise = Mathf.Clamp(noise, 0, 100);
        noiseBar.Value = noise;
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
}
