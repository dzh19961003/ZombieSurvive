using Godot;

public partial class ExploreStrategyButton : ExploreActionButton
{
    [Export] private Texture2D disabledSkin;
    [Export] private TextureRect skin;
    [Export] private Label costAmount;

    private static readonly Color DisabledContent = new("#a6adb0");
    private Texture2D normalSkin;

    public override void _Ready()
    {
        base._Ready();
        normalSkin = skin.Texture;
    }

    public override void _Draw()
    {
        base._Draw();
        skin.Texture = Disabled ? disabledSkin : normalSkin;
        skin.Modulate = GetDrawMode() switch
        {
            DrawMode.Hover => new Color(1.08f, 1.08f, 1.08f),
            DrawMode.Pressed or DrawMode.HoverPressed => new Color(0.88f, 0.88f, 0.88f),
            _ => Colors.White
        };
        content.Modulate = Disabled ? DisabledContent : Colors.White;
    }

    public void SetCost(int amount)
    {
        costAmount.Text = amount.ToString();
    }
}
