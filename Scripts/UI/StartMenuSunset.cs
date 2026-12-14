using Godot;

public partial class StartMenuSunset : Control
{
    private const float OpeningZoom = 4.1f;
    // The center of the sun in the original 941 × 1672 illustration.
    private static readonly Vector2 SunPosition = new(483f / 941f, 809f / 1672f);
    private static readonly float[] CloudCrossingSeconds = { 66f, 60f, 55f };

    private Control _artwork;
    private ShaderMaterial _motion;
    private TextureRect[] _clouds;
    private float[] _cloudStartX;
    private float _progress;
    private double _idleSeconds;
    private float _artScale = 1f;

    public override void _Ready()
    {
        _artwork = GetNode<Control>("Artwork");
        var illustration = GetNode<TextureRect>("Artwork/Illustration");
        _artwork.Size = illustration.Texture.GetSize();
        _motion = (ShaderMaterial)illustration.Material;
        _clouds = new[]
        {
            GetNode<TextureRect>("Artwork/CloudHigh"),
            GetNode<TextureRect>("Artwork/CloudMid"),
            GetNode<TextureRect>("Artwork/CloudLow")
        };
        _cloudStartX = new float[_clouds.Length];
        for (int i = 0; i < _clouds.Length; i++)
            _cloudStartX[i] = _clouds[i].Position.X;

        Resized += FrameArtwork;
        VisibilityChanged += UpdateProcessing;
        SetPullbackProgress(0f);
    }

    public void SetPullbackProgress(float progress)
    {
        _progress = progress;
        if (progress == 0f)
        {
            _idleSeconds = 0;
            _motion.SetShaderParameter("breath", 0f);
            _motion.SetShaderParameter("wind", Vector2.Zero);
            for (int i = 0; i < _clouds.Length; i++)
                _clouds[i].Position = new Vector2(_cloudStartX[i], _clouds[i].Position.Y);
        }

        FrameArtwork();
        UpdateProcessing();
    }

    private void FrameArtwork()
    {
        if (Size.X <= 0f || Size.Y <= 0f) return;

        Vector2 source = _artwork.Size;
        float cover = Mathf.Max(Size.X / source.X, Size.Y / source.Y);
        float blend = Mathf.SmoothStep(0f, 1f, _progress);
        _artScale = cover * Mathf.Pow(OpeningZoom, 1f - blend);
        Vector2 scaled = source * _artScale;

        // Taller phones trim the sides. Wide windows pan down a little to keep the seated figure.
        float wideWindow = Mathf.SmoothStep(0.62f, 1.55f, Size.X / Size.Y);
        Vector2 finalCenter = new(0.5f, 0.5f + 0.109f * wideWindow);
        Vector2 center = SunPosition.Lerp(finalCenter, blend);
        _artwork.Scale = Vector2.One * _artScale;
        _artwork.Position = (Size * 0.5f - scaled * center)
            .Clamp((Size - scaled).Min(Vector2.Zero), Vector2.Zero);

        if (_progress >= 1f) PlaceClouds();
    }

    private void UpdateProcessing() => SetProcess(_progress >= 1f && IsVisibleInTree());

    public override void _Process(double delta)
    {
        _idleSeconds += delta;
        float seconds = (float)_idleSeconds;
        float breath = 0.5f - 0.5f * Mathf.Cos(seconds * Mathf.Tau / 4.8f);
        float windStart = Mathf.SmoothStep(0f, 1f, seconds / 0.7f);
        Vector2 wind = new Vector2(
            Mathf.Sin(seconds * 2.15f) + 0.32f * Mathf.Sin(seconds * 4.6f),
            Mathf.Sin(seconds * 2.5f) * 0.65f) * windStart;
        _motion.SetShaderParameter("breath", breath);
        _motion.SetShaderParameter("wind", wind);
        PlaceClouds();
    }

    private void PlaceClouds()
    {
        float visibleLeft = -_artwork.Position.X / _artScale;
        float visibleWidth = Size.X / _artScale;
        const float margin = 4f;
        for (int i = 0; i < _clouds.Length; i++)
        {
            TextureRect cloud = _clouds[i];
            float left = visibleLeft - cloud.Size.X - margin;
            float travel = visibleWidth + cloud.Size.X + 2f * margin;
            double distance = _idleSeconds * visibleWidth / CloudCrossingSeconds[i];
            float x = left + Mathf.PosMod(_cloudStartX[i] - left + (float)(distance % travel), travel);
            cloud.Position = new Vector2(x, cloud.Position.Y);
        }
    }
}
