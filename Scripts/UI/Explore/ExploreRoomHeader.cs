using Godot;

public partial class ExploreRoomHeader : Control
{
    [Export] private ExploreStatusBar statusBar;
    [Export] private Control stageCard;
    [Export] private Control heroClip;
    [Export] private ExploreBackdrop bgImage;
    [Export] private Label titleLabel;
    [Export] private Control titleDiamond;
    [Export] private Control floor;
    [Export] private Control locationPill;
    [Export] private Label roomNameLabel;
    [Export] private Control description;
    [Export] private ScrollContainer descriptionScroll;
    [Export] private Label descriptionText;
    [Export] private Control metrics;
    [Export] private Panel remainingCard;
    [Export] private Panel noiseCard;
    [Export] private Panel noiseIconWell;
    [Export] private TextureRect noiseIcon;
    [Export] private ShaderMaterial warningIcon;
    [Export] private Label roomProgressLabel;
    [Export] private ProgressBar roomProgressBar;
    [Export] private Label noiseLabel;
    [Export] private ProgressBar noiseBar;
    [Export] public bool TallDescription { get; set; }

    private StyleBoxFlat noiseFill;
    private StyleBoxFlat noiseCardStyle;
    private StyleBoxFlat noiseWellStyle;
    private bool hasMetrics = true;
    private ColorRect warning;
    private ShaderMaterial warningMaterial;
    private Label noiseCaption;
    private Panel noiseTip;
    private Tween tipTween;
    private float phase;
    private float period;
    private Color normalWell;

    private static readonly Color SafeBorder = new(0.19f, 0.44f, 0.58f, 0.92f);
    private static readonly Color WarnBorder = new(0.58f, 0.42f, 0.22f, 0.92f);
    private static readonly Color DangerBorder = new("#d74949");

    internal ExploreBackdrop Backdrop => bgImage;
    internal bool InGame { get; private set; }
    internal event System.Action StatsRefreshed
    {
        add => statusBar.StatsRefreshed += value;
        remove => statusBar.StatsRefreshed -= value;
    }

    public override void _Ready()
    {
        InGame = statusBar.BindToGame(GetParent().GetParent());
        if (noiseBar.GetThemeStylebox("fill") is StyleBoxFlat fill)
        {
            noiseFill = (StyleBoxFlat)fill.Duplicate();
            noiseBar.AddThemeStyleboxOverride("fill", noiseFill);
        }
        if (noiseCard?.GetThemeStylebox("panel") is StyleBoxFlat cardStyle)
        {
            noiseCardStyle = (StyleBoxFlat)cardStyle.Duplicate();
            noiseCard.AddThemeStyleboxOverride("panel", noiseCardStyle);
        }
        if (noiseIconWell?.GetThemeStylebox("panel") is StyleBoxFlat wellStyle)
        {
            noiseWellStyle = (StyleBoxFlat)wellStyle.Duplicate();
            noiseIconWell.AddThemeStyleboxOverride("panel", noiseWellStyle);
        }

        normalWell = noiseWellStyle.BgColor;
        warning = noiseCard.GetNode<ColorRect>("Warning");
        warningMaterial = (ShaderMaterial)warning.Material;
        noiseCaption = noiseCard.GetNode<Label>("Caption");
        noiseTip = metrics.GetNode<Panel>("NoiseTip");
        metrics.GetNode<Button>("NoiseHit").Pressed += ToggleNoiseTip;
        noiseTip.VisibilityChanged += () =>
        {
            if (!noiseTip.IsVisibleInTree()) noiseTip.Hide();
        };
        SetProcess(false);
        noiseBar.MaxValue = Consts.ExploreNoiseCapacity;
        SetNoise((float)noiseBar.Value);
        SetProgress(4, 8);
        ApplyLayout();
    }

    public void RefreshStats() => statusBar.RefreshStats();
    public void SetStamina(int stamina) => statusBar.SetStamina(stamina);
    public void ResetDescription() => descriptionScroll.ScrollVertical = 0;

    public void SetLocation(string buildingName, string place, int layer = 0)
    {
        titleLabel.Text = buildingName;
        roomNameLabel.Text = place;
        hasMetrics = layer > 0;
        floor.Visible = metrics.Visible = hasMetrics;
        if (hasMetrics)
            floor.GetNode<Label>("Row/Number").Text = $"区域 {layer}";

        ApplyLayout();

        int maxWidth = hasMetrics ? 760 : 410;
        titleLabel.Size = new Vector2(maxWidth, 62);
        int size = 46;
        var font = titleLabel.GetThemeFont("font");
        while (size > 32 && font.GetStringSize(buildingName, fontSize: size).X > maxWidth)
            size -= 2;
        titleLabel.AddThemeFontSizeOverride("font_size", size);
    }

    internal ScrollContainer EventScroll => descriptionScroll;
    internal Label EventText => descriptionText;

    private void ApplyLayout()
    {
        int heroH;
        int descH;
        int metricsH;
        int cardH;

        if (!hasMetrics)
        {
            heroH = 356;
            descH = 144;
            metricsH = 0;
            cardH = 528;
        }
        else if (TallDescription)
        {
            heroH = 252;
            metricsH = 116;
            cardH = 1532 - 136;
            descH = cardH - (heroH + 6 + metricsH + 16) - 20;
        }
        else
        {
            heroH = 374;
            descH = 148;
            metricsH = 120;
            cardH = 688;
        }

        Size = new Vector2(1080, 136 + cardH);
        stageCard.Position = new Vector2(28, 136);
        stageCard.Size = new Vector2(1024, cardH);

        heroClip.Position = new Vector2(3, 3);
        heroClip.Size = new Vector2(1018, heroH);

        if (bgImage != null)
        {
            bgImage.Position = new Vector2(0, TallDescription ? -44 : -34);
            bgImage.Size = new Vector2(1018, heroH + (TallDescription ? 96 : 74));
        }

        locationPill.Position = new Vector2(24, heroH - 58);

        int descY = heroH + 6;
        if (TallDescription && hasMetrics) descY += metricsH + 16;
        description.Position = new Vector2(22, descY);
        description.Size = new Vector2(980, descH);

        if (descriptionText != null)
        {
            descriptionText.VerticalAlignment = TallDescription
                ? VerticalAlignment.Top
                : VerticalAlignment.Center;
        }
        if (descriptionScroll != null)
        {
            descriptionScroll.OffsetTop = TallDescription ? 43 : 14;
            descriptionScroll.OffsetBottom = TallDescription ? -129 : -14;
        }

        if (hasMetrics)
        {
            int metricsY = TallDescription ? heroH + 6 : descY + descH + 16;
            metrics.Position = new Vector2(22, metricsY);
            metrics.Size = new Vector2(980, metricsH);
            remainingCard.Size = new Vector2(481, metricsH);
            noiseCard.Size = new Vector2(481, metricsH);
            noiseCard.PivotOffset = noiseCard.Size / 2;
            warningMaterial.SetShaderParameter("height_px", (float)metricsH);
            float trackY = metricsH - 42;
            remainingCard.GetNode<Control>("Track").Position = new Vector2(16, trackY);
            noiseCard.GetNode<Control>("Track").Position = new Vector2(16, trackY);
        }
    }

    internal CanvasItem[] GetTransitionFadeItems() => new CanvasItem[]
    {
        statusBar,
        titleDiamond,
        titleLabel,
        floor,
        locationPill,
        description,
        metrics
    };

    public void SetProgress(int completed, int total)
    {
        total = Mathf.Max(0, total);
        completed = Mathf.Clamp(completed, 0, total);
        roomProgressLabel.Text = $"{completed} / {total}";
        roomProgressBar.MaxValue = Mathf.Max(1, total);
        roomProgressBar.Value = completed;
    }

    private void ToggleNoiseTip()
    {
        tipTween?.Kill();
        if (noiseTip.Visible)
        {
            noiseTip.Hide();
            return;
        }
        noiseTip.Modulate = Colors.White;
        noiseTip.Show();
        tipTween = noiseTip.CreateTween().SetIgnoreTimeScale(true);
        tipTween.TweenInterval(2.4);
        tipTween.TweenProperty(noiseTip, "modulate:a", 0f, 0.2);
        tipTween.TweenCallback(Callable.From(noiseTip.Hide));
    }

    private void SetWarning(bool active)
    {
        if (warning.Visible == active) return;
        warning.Visible = active;
        noiseBar.GetParent<Control>().Visible = !active;
        noiseCard.SelfModulate = active ? Colors.Transparent : Colors.White;
        noiseIcon.Material = active ? warningIcon : null;
        noiseIcon.Scale = active ? Vector2.One * 1.4f : Vector2.One;
        noiseWellStyle.BgColor = active ? new Color("#250e18") : normalWell;
        if (active) noiseCaption.AddThemeColorOverride("font_color", new Color("#ffded4"));
        else noiseCaption.RemoveThemeColorOverride("font_color");
        phase = 0;
        noiseCard.Scale = Vector2.One;
        SetProcess(active);
    }

    public override void _Process(double delta)
    {
        if (!metrics.IsVisibleInTree()) return;
        phase = (phase + (float)delta / period) % 1f;
        // 两次短促的心跳共用一个周期，流光、剪影和面板缩放保持同步。
        float beat = Mathf.Exp(-Mathf.Pow((phase - 0.13f) / 0.053f, 2)) +
            0.52f * Mathf.Exp(-Mathf.Pow((phase - 0.285f) / 0.042f, 2));
        noiseCard.Scale = Vector2.One + new Vector2(0.009f, 0.019f) * beat;
        warningMaterial.SetShaderParameter("phase", phase);
        warningMaterial.SetShaderParameter("beat", beat);
    }

    public void SetNoise(float noise)
    {
        noise = Mathf.Clamp(noise, 0, Consts.ExploreNoiseCapacity);
        float displayed = Mathf.Snapped(noise, 0.5f);
        bool danger = displayed > 6f;
        bool warn = displayed > 3f && !danger;

        period = displayed >= 9f ? 0.97f : 1.62f;
        SetWarning(danger);
        if (danger) warningMaterial.SetShaderParameter("fill_ratio", noise / Consts.ExploreNoiseCapacity);

        var color = new Color(danger ? "#ffb0a0" : warn ? "#ffae56" : "#76dbb0");
        var hi = new Color(danger ? "#ffa8a6" : warn ? "#ffd296" : "#aaf0d0");
        var border = danger ? DangerBorder : warn ? WarnBorder : SafeBorder;

        if (noiseFill != null)
        {
            noiseFill.BgColor = color;
            noiseFill.BorderColor = hi;
        }
        if (noiseCardStyle != null) noiseCardStyle.BorderColor = border;
        if (noiseWellStyle != null) noiseWellStyle.BorderColor = border;
        noiseIcon.Modulate = danger ? new Color("#ff8c7f") : Colors.White;

        noiseBar.Value = noise;
        noiseLabel.Text = $"{displayed:0.#} / {Consts.ExploreNoiseCapacity}";
        noiseLabel.AddThemeColorOverride("font_color", color);
    }

    internal void AppendSearchGain(Tween animation, int completed, int total, float noise, double duration)
    {
        animation.Parallel().TweenCallback(Callable.From(() => roomProgressLabel.Text = $"{completed} / {total}"));
        animation.Parallel().TweenProperty(roomProgressBar, "value", completed, duration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        animation.Parallel().TweenMethod(Callable.From<float>(SetNoise),
            (float)noiseBar.Value, Mathf.Clamp(noise, 0, Consts.ExploreNoiseCapacity), duration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }
}
