using Godot;
using System;

public partial class BattleDamageBar : ProgressBar
{
    internal const double TrailDuration = 0.75;

    private ProgressBar damageTrail;
    private bool initialized;
    private double trailStart;
    private double trailTimeRemaining;

    public override void _Ready()
    {
        damageTrail = new ProgressBar
        {
            Name = "DamageTrail",
            MouseFilter = MouseFilterEnum.Ignore,
            ShowBehindParent = true,
            ShowPercentage = false,
            FillMode = FillMode,
            Step = 0,
        };
        var fill = GetThemeStylebox("fill").Duplicate() as StyleBoxFlat ?? new StyleBoxFlat { BgColor = Colors.White };
        fill.BgColor = fill.BgColor.Lightened(0.45f);
        damageTrail.AddThemeStyleboxOverride("fill", fill);
        damageTrail.AddThemeStyleboxOverride("background", GetThemeStylebox("background"));
        AddThemeStyleboxOverride("background", new StyleBoxEmpty());
        AddChild(damageTrail);
        damageTrail.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    internal void SetAmount(double current, double maximum)
    {
        double previous = Value;
        double limit = Math.Max(1, maximum);
        bool reset = !initialized || MaxValue != limit;
        if (reset)
        {
            initialized = true;
            MaxValue = limit;
            damageTrail.MaxValue = limit;
        }

        Value = current;
        if (reset || Value > previous)
        {
            trailTimeRemaining = 0;
            damageTrail.Value = Value;
        }
        else if (Value < previous)
        {
            trailStart = Math.Max(previous, damageTrail.Value);
            damageTrail.Value = trailStart;
            trailTimeRemaining = TrailDuration;
        }
    }

    internal void AdvanceTrail(double elapsed)
    {
        if (trailTimeRemaining <= 0)
            return;

        trailTimeRemaining = Math.Max(0, trailTimeRemaining - elapsed);
        damageTrail.Value = Value + (trailStart - Value) * (trailTimeRemaining / TrailDuration);
    }
}
