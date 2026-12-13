using Godot;

public partial class ExploreStrategyButton : Control
{
    [Export] public ExploreActionButton action;
    [Export] public Marker2D origin;
    [Export] public Label noise;
    [Export] private Label costAmount;
    [Export] private Control content;
    [Export] private Label caption;
    [Export] private TextureRect art;
    [Export] private Texture2D carefulArt;
    [Export] private HBoxContainer stars;
    [Export] private Texture2D star;

    public void Setup(bool careful, int cost, string range, int value)
    {
        if (careful)
        {
            art.Texture = carefulArt;
            caption.Text = "仔细搜索";
            noise.AddThemeColorOverride("font_color", new Color("#ffb969"));
        }
        costAmount.Text = cost.ToString();
        noise.Text = range;
        for (int i = 0; i < value; i++)
            stars.AddChild(new TextureRect
            {
                CustomMinimumSize = new Vector2(47, 47), Texture = star,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                MouseFilter = MouseFilterEnum.Ignore
            });
        SetAvailability(true, false, false);
    }

    public void SetAvailability(bool affordable, bool finished, bool exhausted)
    {
        bool blocked = finished || exhausted;
        bool disabled = blocked || !affordable;
        content.Modulate = disabled ? new Color(0.65f, 0.73f, 0.81f) : Colors.White;
        costAmount.AddThemeColorOverride("font_color", new Color(!affordable && !blocked ? "#ff8584" : "#fcf7e6"));
        string text = exhausted ? "已结束" : !affordable ? "体力不足" : "开始搜索";
        action.SetState(text, disabled ? 41 : 44, finished, disabled);
    }
}
