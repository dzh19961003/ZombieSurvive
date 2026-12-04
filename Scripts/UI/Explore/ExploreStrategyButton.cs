using Godot;

public partial class ExploreStrategyButton : ExploreActionButton
{
    [Export] public Color Accent = new("#72d6ee");

    private static readonly Color Shadow = new("#031522");
    private static readonly Color Rail = new("#416480");
    private static readonly Color Face = new("#0b2b42");
    private static readonly Color ActionFace = new("#ffb32e");
    private static readonly Color DisabledAction = new("#858b90");

    public override void _Draw()
    {
        base._Draw();
        bool hovered = !Disabled && GetDrawMode() == DrawMode.Hover;
        float down = content.Position.Y;
        var accent = Disabled ? new Color("#77818a") : Accent;
        var shade = hovered ? Face.Lightened(0.09f) : Face;
        if (Disabled) shade = Face.Darkened(0.25f);

        DrawRect(new Rect2(4, 8, Size.X, Size.Y), Shadow);
        DrawRect(new Rect2(4, 6 + down, Size.X - 8, Size.Y - 12), Rail);
        DrawRect(new Rect2(9, 11 + down, Size.X - 18, Size.Y - 22), shade);

        DrawCorner(new Vector2(0, down), new Vector2(1, 1), accent);
        DrawCorner(new Vector2(Size.X, down), new Vector2(-1, 1), accent);
        DrawCorner(new Vector2(0, Size.Y + down), new Vector2(1, -1), accent);
        DrawCorner(new Vector2(Size.X, Size.Y + down), new Vector2(-1, -1), accent);

        var action = Disabled ? DisabledAction : ActionFace;
        if (hovered) action = action.Lightened(0.10f);
        if (down > 0) action = action.Darkened(0.10f);
        DrawAction(new Rect2(37, 340 + down, Size.X - 74, 168), 19, action.Darkened(0.45f));
        DrawAction(new Rect2(37, 337 + down, Size.X - 74, 162), 19, action.Lightened(0.26f));
        DrawAction(new Rect2(47, 347 + down, Size.X - 94, 143), 14, action);
        content.Modulate = Disabled ? new Color(0.80f, 0.80f, 0.80f) : Colors.White;
    }

    private void DrawCorner(Vector2 origin, Vector2 direction, Color color)
    {
        Vector2 Point(float x, float y) => origin + new Vector2(x, y) * direction;
        DrawColoredPolygon(new Vector2[]
        {
            Point(13, 0), Point(55, 0), Point(55, 15), Point(28, 15), Point(28, 27),
            Point(15, 27), Point(15, 55), Point(0, 55), Point(0, 13), Point(13, 13)
        }, color);
        DrawLine(Point(14, 2), Point(54, 2), color.Lightened(0.42f), 2);
    }

    private void DrawAction(Rect2 bounds, float corner, Color color)
    {
        float left = bounds.Position.X, top = bounds.Position.Y;
        float right = bounds.End.X, bottom = bounds.End.Y;
        DrawColoredPolygon(new Vector2[]
        {
            new(left + corner, top), new(right - corner, top), new(right, top + corner),
            new(right, bottom - corner), new(right - corner, bottom), new(left + corner, bottom),
            new(left, bottom - corner), new(left, top + corner)
        }, color);
    }
}
