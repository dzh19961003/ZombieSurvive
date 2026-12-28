using System;
using Godot;

public partial class NoiseSpawnWarning : Control
{
    private static readonly Vector2 DesignSize = new(960, 780);
    private const string ElitePortrait = "res://Assets/Images/UI/Explore/Strategy/Cards/elite-zombie.png";

    private Control content;
    private Control band;
    private Label description;
    private Control card;
    private ColorRect impact;
    private Label hint;
    private Action completed;
    private Tween animation;
    private bool closing;

    public override void _Ready()
    {
        content = GetNode<Control>("Content");
        band = GetNode<Control>("Content/Band");
        description = GetNode<Label>("Content/Description");
        card = GetNode<Control>("Content/Card");
        impact = GetNode<ColorRect>("Content/Card/Impact");
        hint = GetNode<Label>("Content/Hint");
        Resized += LayoutContent;
        LayoutContent();
    }

    private void LayoutContent()
    {
        float widthScale = (Size.X - 32f) / DesignSize.X;
        float heightScale = (Size.Y - 32f) / DesignSize.Y;
        float scale = Mathf.Clamp(Mathf.Min(widthScale, heightScale), 0.01f, 1f);
        content.Scale = Vector2.One * scale;
        content.Position = (Size - DesignSize * scale) * 0.5f;
    }

    internal void Play(CardKind kind, Action onClosed)
    {
        if (kind == CardKind.Elite)
        {
            description.Text = "一只强大的丧尸发现了你！";
            card.GetNode<TextureRect>("Portrait").Texture = GD.Load<Texture2D>(ElitePortrait);
            card.GetNode<Label>("EnemyName").Text = "精英丧尸";
        }
        completed = onClosed;
        Modulate = new Color(1, 1, 1, 0);
        band.Position += new Vector2(-46, 0);
        description.Modulate = card.Modulate = hint.Modulate = new Color(1, 1, 1, 0);
        card.Position -= new Vector2(0, 80);
        card.Scale = Vector2.One * 1.14f;
        card.RotationDegrees = -5f;

        animation = CreateTween().SetIgnoreTimeScale(true).SetParallel();
        animation.TweenProperty(this, "modulate:a", 1f, 0.16);
        animation.TweenProperty(band, "position:x", 0f, 0.23)
            .SetTrans(Tween.TransitionType.Quart).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(description, "modulate:a", 1f, 0.18).SetDelay(0.13);
        animation.TweenProperty(card, "modulate:a", 1f, 0.10).SetDelay(0.20);
        animation.TweenProperty(card, "position:y", 242f, 0.19).SetDelay(0.20)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        animation.TweenProperty(card, "rotation_degrees", 0f, 0.19).SetDelay(0.20);
        animation.TweenProperty(card, "scale", Vector2.One, 0.29).SetDelay(0.20)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        animation.TweenProperty(impact, "modulate:a", 0.65f, 0.05).SetDelay(0.37);
        animation.Chain().TweenProperty(impact, "modulate:a", 0f, 0.22);
        animation.Parallel().TweenProperty(hint, "modulate:a", 1f, 0.18);
    }

    public override void _Input(InputEvent input)
    {
        GetViewport().SetInputAsHandled();
        if (closing || completed == null) return;
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }
            or InputEventScreenTouch { Pressed: true, Index: 0 }
            || input.IsActionPressed("ui_accept"))
            Dismiss();
    }

    private void Dismiss()
    {
        closing = true;
        animation?.Kill();
        var fade = CreateTween().SetIgnoreTimeScale(true);
        fade.TweenProperty(this, "modulate:a", 0f, 0.14);
        fade.TweenCallback(Callable.From(() =>
        {
            Hide();
            SetProcessInput(false);
            QueueFree();
            completed?.Invoke();
        }));
    }
}
