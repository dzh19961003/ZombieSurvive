using Godot;

public partial class FacilityUpgradePreview : TextureRect
{
    private const float StageSurfaceHeight = 399f / 535f;

    [Export] private Texture2D[] _levelTextures = [];

    private Sprite2D _art;

    public override void _Ready()
    {
        _art = GetNode<Sprite2D>("Art");
        ShowLevel(1);
    }

    internal void ShowLevel(int level)
    {
        if (_levelTextures.Length == 0) return;

        var texture = _levelTextures[Mathf.Clamp(level, 1, _levelTextures.Length) - 1];
        _art.Texture = texture;
        _art.Position = new Vector2(Size.X / 2f, Mathf.Round(Size.Y * StageSurfaceHeight));
        _art.Offset = new Vector2(0, -texture.GetHeight() / 2f);
    }
}
