using Godot;

public partial class ExploreRoomHeader : Control
{
    [Export] private ExploreStatusBar statusBar;
    [Export] private Label titleLabel;
    [Export] private Label roomNameLabel;
    [Export] private Label roomProgressLabel;
    [Export] private ProgressBar roomProgressBar;
    [Export] private Label noiseLabel;
    [Export] private ProgressBar noiseBar;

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
        int explored = total - Mathf.Clamp(remaining, 0, total);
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
}
