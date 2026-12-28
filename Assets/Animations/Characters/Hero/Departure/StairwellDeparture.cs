using Godot;

// 原点是 door.png 的门槛中央，门框、合页和灯仍用楼顶原图。
public partial class StairwellDeparture : Node2D
{
    private Polygon2D _panel;
    private Line2D _edge;
    private HeroDeparture _hero;
    private Vector2[] _corners;

    public override void _Ready()
    {
        _panel = GetNode<Polygon2D>("Panel");
        _edge = GetNode<Line2D>("Edge");
        _hero = GetNode<HeroDeparture>("Hero");
        _corners = _panel.Polygon;
        SetProgress(0);
    }

    private void SwingPanel(float angle, bool outward = false)
    {
        _panel.Texture = GetParent<Sprite2D>().Texture;
        float depth = Mathf.Sin(angle) * (outward ? -1 : 1);
        float right = _corners[0].X + 91 * Mathf.Cos(angle) / (1 + (outward ? 0.05f : 0.18f) * depth);
        _corners[1] = new(right, _corners[0].Y + 6 * depth);
        _corners[2] = new(right, -21 * depth);
        _panel.Polygon = _corners;
        _panel.Color = Colors.White.Lerp(new Color(0.28f, 0.28f, 0.32f), Mathf.Abs(depth));
        _edge.Points = [_corners[1], _corners[2]];
        _edge.Width = 3 * Mathf.Abs(depth);
        _edge.Visible = angle > 0;
    }

    internal void SetBreachAngle(float degrees)
    {
        _hero.Hide();
        SwingPanel(Mathf.DegToRad(degrees), outward: true);
    }

    internal void SetProgress(float progress, bool returning = false)
    {
        _hero.Show();
        // 左侧铰链固定，门把手一侧往楼道深处收，露出门扇厚度。
        SwingPanel(Mathf.DegToRad(84) * Mathf.SmoothStep(0.02f, 0.41f, progress));

        // 前三步走到门槛，最后一步进入楼梯间，身体随下楼动作稍稍下沉。
        // 回家时先开门，再反向走过门槛，最后收脚站定。
        float travel = returning ? 1 - Mathf.Clamp((progress - 0.32f) / 0.68f, 0, 1) : progress;
        float walk = Mathf.Clamp((travel - 0.14f) / 0.84f, 0, 1);
        float inside = Mathf.SmoothStep(0.63f, 0.99f, travel);
        _hero.Position = new Vector2(Mathf.Lerp(-18, 4, Mathf.SmoothStep(0, 0.7f, walk)),
            88 - 128 * walk + 24 * inside);
        _hero.Scale = Vector2.One * (1.07f - 0.25f * walk - 0.12f * inside);
        var light = returning
            ? new Color(1f, 0.86f, 0.64f).Lerp(new Color(0.65f, 0.74f, 0.96f), 1 - walk)
            : Colors.White;
        _hero.Modulate = light.Lerp(new Color(0.18f, 0.18f, 0.22f, 0), inside);
        _hero.SetStride(walk * 4, returning);
    }
}
