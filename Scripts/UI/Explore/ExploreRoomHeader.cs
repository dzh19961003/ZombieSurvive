using Godot;

public partial class ExploreRoomHeader : Control
{
    [Export] private ExploreStatusBar statusBar;
    [Export] private Label titleLabel;
    [Export] private Label roomNameLabel;
    [Export] private Control floor;
    [Export] private Control metrics;
    [Export] private ScrollContainer descriptionScroll;
    [Export] private TextureRect roomProgressIcon;
    [Export] private Label roomProgressLabel;
    [Export] private Label totalLabel;
    [Export] private TextureRect noiseIcon;
    [Export] private Label noiseLabel;
    [Export] private ProgressBar noiseBar;

    internal bool InGame { get; private set; }
    internal event System.Action StatsRefreshed
    {
        add => statusBar.StatsRefreshed += value;
        remove => statusBar.StatsRefreshed -= value;
    }

    public override void _Ready()
    {
        InGame = statusBar.BindToGame(GetParent().GetParent());
        SetNoise((int)noiseBar.Value);
        SetProgress(4, 8);
    }

    public void RefreshStats() => statusBar.RefreshStats();
    public void SetStamina(int stamina) => statusBar.SetStamina(stamina);
    public void ResetDescription() => descriptionScroll.ScrollVertical = 0;

    public void SetLocation(string buildingName, string place, int layer = 0)
    {
        titleLabel.Text = buildingName;
        roomNameLabel.Text = place;
        floor.Visible = metrics.Visible = layer > 0;
        if (layer > 0) floor.GetNode<Label>("Number").Text = $"{layer}层";
        int size = 66;
        var font = titleLabel.GetThemeFont("font");
        while (size > 42 && font.GetStringSize(buildingName, fontSize: size).X > (layer > 0 ? 820 : 426))
            size -= 2;
        titleLabel.AddThemeFontSizeOverride("font_size", size);
    }

    public void SetProgress(int remaining, int total)
    {
        total = Mathf.Max(0, total);
        remaining = Mathf.Clamp(remaining, 0, total);
        totalLabel.Text = $"/ {total}";
        float width = Mathf.Ceil(totalLabel.GetThemeFont("font").GetStringSize(totalLabel.Text, fontSize: 38).X) + 2;
        totalLabel.Size = new Vector2(width, totalLabel.Size.Y);
        totalLabel.Position = new Vector2(447 - width, totalLabel.Position.Y);
        roomProgressLabel.Size = new Vector2(433 - width - roomProgressLabel.Position.X, roomProgressLabel.Size.Y);
        roomProgressLabel.Text = remaining.ToString();
        roomProgressLabel.AddThemeColorOverride("font_color", new Color(remaining == 0 ? "#83e5c6" : "#ffb969"));
    }

    public void SetNoise(int noise)
    {
        noise = Mathf.Clamp(noise, 0, 100);
        var color = new Color(noise > 60 ? "#ff7775" : noise > 30 ? "#ffae56" : "#76dbb0");
        noiseBar.SelfModulate = color;
        noiseBar.Value = noise;
        noiseLabel.Text = $"{noise}%";
        noiseLabel.AddThemeColorOverride("font_color", color);
    }

    internal (Texture2D Texture, Vector2 Position) GetProgressIconTarget() =>
        (roomProgressIcon.Texture, roomProgressLabel.GetGlobalTransformWithCanvas() *
            new Vector2(roomProgressLabel.Size.X - 18, roomProgressLabel.Size.Y / 2));

    internal (Texture2D Texture, Vector2 Position) GetNoiseIconTarget(int noise) =>
        (noiseIcon.Texture, noiseBar.GetGlobalTransformWithCanvas() *
            new Vector2(noiseBar.Size.X * Mathf.Clamp(noise, 0, 100) / 100f, noiseBar.Size.Y / 2));

    internal void AppendSearchGain(Tween animation, int remaining, int total, int noise)
    {
        animation.TweenCallback(Callable.From(() => SetProgress(remaining, total)));
        animation.TweenMethod(Callable.From<float>(n => SetNoise(Mathf.RoundToInt(n))),
            (float)noiseBar.Value, (float)Mathf.Clamp(noise, 0, 100), 0.22)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.TweenInterval(0.12);
    }
}
