using Godot;
using System;
using System.Globalization;

public partial class ExperienceWallet : Panel
{
    private Label balanceLabel;

    public override void _Ready()
    {
        balanceLabel = GetNode<Label>("Balance");
    }

    public void SetBalance(long balance)
    {
        balanceLabel.Text = balance.ToString("N0", CultureInfo.InvariantCulture);
        int fontSize = Math.Clamp(268 / balanceLabel.Text.Length, 22, 38);
        balanceLabel.AddThemeFontSizeOverride("font_size", fontSize);
    }
}
