using Godot;

public partial class FacilityUpgradePreview : TextureRect
{
    private const float StageSurfaceHeight = 399f / 535f;

    [Export] private Texture2D[] _levelTextures = [];
    [Export] private bool _centerArt;
    [Export] private float _artVerticalOffset;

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
        float anchor = _centerArt ? 0.5f : StageSurfaceHeight;
        _art.Position = new Vector2(Size.X / 2f, Mathf.Round(Size.Y * anchor) + _artVerticalOffset);
        _art.Offset = _centerArt ? Vector2.Zero : new Vector2(0, -texture.GetHeight() / 2f);
    }
}
