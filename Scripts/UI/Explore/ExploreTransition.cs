using System;
using Godot;

internal static class ExploreTransition
{
    internal const double CoverSeconds = 0.72;
    internal const double HoldSeconds = 0.70;
    internal const double RevealSeconds = 0.58;

    internal static (CanvasLayer layer, ColorRect cover, Control caption) Create(
        Node owner, string name, string text, TransitionCaption.Icon? icon = null)
    {
        var layer = new CanvasLayer { Name = name, Layer = 120 };
        owner.AddChild(layer);
        var cover = new ColorRect
        {
            Name = "Cover",
            Color = Colors.Black,
            Modulate = new Color(1f, 1f, 1f, 0f),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        layer.AddChild(cover);
        cover.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        Control caption;
        if (icon is { } entryIcon)
        {
            caption = TransitionCaption.Add(cover, text, entryIcon, visible: false);
        }
        else
        {
            var label = new Label
            {
                Name = "Caption",
                Text = text,
                Visible = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            cover.AddChild(label);
            label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
            label.AddThemeFontSizeOverride("font_size", 48);
            caption = label;
        }

        var footsteps = new AudioStreamPlayer
        {
            Name = "Footsteps",
            Stream = GD.Load<AudioStream>("res://Assets/sound/explore_room_footsteps.wav"),
            Bus = "Effects",
            VolumeDb = -4f
        };
        layer.AddChild(footsteps);
        footsteps.Play();
        return (layer, cover, caption);
    }

    internal static void PlayEntry(Node owner, string name, string text, TransitionCaption.Icon icon, Action onCovered,
        Action onRevealed, Action<float> moveBackdrop = null)
    {
        var (layer, cover, caption) = Create(owner, name, text, icon);
        var transition = layer.CreateTween().SetIgnoreTimeScale(true);
        transition.TweenMethod(Callable.From<float>(progress =>
        {
            moveBackdrop?.Invoke(progress);
            float opacity = Mathf.SmoothStep(0.12f, 1f, progress);
            cover.Modulate = new Color(1f, 1f, 1f, opacity);
        }), 0f, 1f, CoverSeconds);
        transition.TweenCallback(Callable.From(caption.Show));
        transition.TweenInterval(HoldSeconds);
        transition.TweenCallback(Callable.From(onCovered));
        transition.TweenProperty(cover, "modulate:a", 0f, RevealSeconds)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        transition.TweenCallback(Callable.From(() =>
        {
            layer.QueueFree();
            onRevealed();
        }));
    }
}
