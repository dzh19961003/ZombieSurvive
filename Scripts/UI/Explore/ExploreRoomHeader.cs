using Godot;

public partial class ExploreRoomHeader : Control
{
    [Export] private ExploreStatusBar statusBar;
    [Export] private Label titleLabel;
    [Export] private Label roomNameLabel;
    [Export] private Control floor;
    [Export] private Control metrics;
    [Export] private ScrollContainer descriptionScroll;
    [Export] private Label roomProgressLabel;
    [Export] private ProgressBar roomProgressBar;
    [Export] private Label noiseLabel;
    [Export] private ProgressBar noiseBar;
    private StyleBoxTexture noiseFill;

    internal bool InGame { get; private set; }
    internal event System.Action StatsRefreshed
    {
        add => statusBar.StatsRefreshed += value;
        remove => statusBar.StatsRefreshed -= value;
    }

    public override void _Ready()
    {
        InGame = statusBar.BindToGame(GetParent().GetParent());
        noiseFill = (StyleBoxTexture)noiseBar.GetThemeStylebox("fill").Duplicate();
        noiseBar.AddThemeStyleboxOverride("fill", noiseFill);
        noiseBar.MaxValue = Consts.ExploreNoiseCapacity;
        SetNoise((float)noiseBar.Value);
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
        if (layer > 0) floor.GetNode<Label>("Number").Text = $"区域{layer}";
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
        roomProgressLabel.Text = $"{remaining} / {total}";
        roomProgressBar.MaxValue = Mathf.Max(1, total);
        roomProgressBar.Value = remaining;
    }

    public void SetNoise(float noise)
    {
        noise = Mathf.Clamp(noise, 0, Consts.ExploreNoiseCapacity);
        float displayed = Mathf.Snapped(noise, 0.5f);
        var color = new Color(displayed > 6 ? "#ff7775" : displayed > 3 ? "#ffae56" : "#76dbb0");
        noiseFill.ModulateColor = color;
        noiseBar.Value = noise;
        noiseLabel.Text = $"{displayed:0.#} / {Consts.ExploreNoiseCapacity}";
        noiseLabel.AddThemeColorOverride("font_color", color);
    }

    internal void AppendSearchGain(Tween animation, int remaining, int total, float noise, double duration)
    {
        animation.Parallel().TweenCallback(Callable.From(() => roomProgressLabel.Text = $"{remaining} / {total}"));
        animation.Parallel().TweenProperty(roomProgressBar, "value", remaining, duration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.Parallel().TweenMethod(Callable.From<float>(SetNoise),
            (float)noiseBar.Value, Mathf.Clamp(noise, 0, Consts.ExploreNoiseCapacity), duration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }
}
