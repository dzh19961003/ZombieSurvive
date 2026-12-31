using Godot;

// The activity popup owns the clock so the shovel, harvest and meter stay in sync.
public partial class HarvestAnimation : Node2D
{
    private Texture2D _plant;
    private Texture2D _produce;
    private int _pieces;
    private float _progress;

    internal void Setup(Texture2D plant, Texture2D produce, int count)
    {
        _plant = plant ?? produce;
        _produce = produce ?? plant;
        _pieces = Mathf.Clamp(count, 1, 3);
        TextureFilter = TextureFilterEnum.Linear;
    }

    internal float DigDepth { get; private set; }

    internal void SetProgress(float progress)
    {
        _progress = progress;
        DigDepth = Mathf.SmoothStep(0, .11f, progress) - Mathf.SmoothStep(.19f, .31f, progress)
                 + Mathf.SmoothStep(.31f, .37f, progress) - Mathf.SmoothStep(.37f, .51f, progress);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float t = _progress;
        if (_plant == null) return;

        float lift = Mathf.SmoothStep(.36f, .49f, t);
        float reveal = Mathf.SmoothStep(.43f, .52f, t);
        if (reveal < 1)
        {
            DrawSetTransform(new Vector2(0, 12 - lift * 52), -.09f * DigDepth + .08f * lift);
            DrawTextureRect(_plant, new Rect2(-92, -184, 184, 184), false, new Color(Colors.White, 1 - reveal));
            DrawSetTransform(Vector2.Zero);
        }

        float flight = (t - .37f) / .25f;
        if (flight is >= 0 and <= 1)
        {
            for (int i = -5; i <= 5; i++)
            {
                float height = 30 + (i * i * 13) % 49;
                var p = new Vector2(i * (8 + 24 * flight), 6 - 4 * height * flight * (1 - flight));
                DrawRect(new Rect2(p, Vector2.One * (5 + Mathf.Abs(i) % 3)), new Color("#b67842"));
            }
        }

        for (int i = 0; i < _pieces; i++)
        {
            float age = (t - .42f - i * .085f) / .21f;
            if (age <= 0) continue;
            float arc = Mathf.Min(age, 1);
            float side = i - (_pieces - 1) * .5f;
            float bounce = Mathf.Clamp((age - 1) * 2.5f, 0, 1);
            float y = -87 + 30 * arc - 4 * 77 * arc * (1 - arc) - 4 * 15 * bounce * (1 - bounce);
            float scale = Mathf.SmoothStep(0, .48f, age) * 92 / Mathf.Max(_produce.GetWidth(), _produce.GetHeight());
            DrawSetTransform(new Vector2((side * 118 - 46) * arc, y), side * (.6f - .4f * arc), Vector2.One * scale);
            DrawTexture(_produce, -_produce.GetSize() / 2);
        }
    }
}
