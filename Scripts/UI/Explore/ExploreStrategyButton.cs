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
    private static readonly Shader Tint = new() { Code = @"
shader_type canvas_item;
uniform vec3 hue : source_color;
uniform bool button;
void fragment(){
    vec3 base = COLOR.rgb;
    COLOR.rgb = button ? hue * base.r + vec3(0.4 * base.b - 0.04)
                       : vec3(0.7 * base.r, 0.23 * base.g, 0.0) + hue * base.b;
}" };
    private ShaderMaterial plateTint, buttonTint;
    private Texture2D quickArt;
    private Label hint, detail, message, bonus;
    private TextureRect mark;
    private const string Cards = "res://Assets/Images/UI/Explore/Strategy/Cards/";

    private Label AddLabel(int y, int size)
    {
        var label = new Label {
            Position = new Vector2(20, y - 32), Size = new Vector2(460, 64),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, ClipText = true
        };
        label.AddThemeFontSizeOverride("font_size", size);
        content.AddChild(label);
        return label;
    }

    public override void _Ready()
    {
        plateTint = new ShaderMaterial { Shader = Tint };
        buttonTint = new ShaderMaterial { Shader = Tint };
        buttonTint.SetShaderParameter("button", true);
        quickArt = art.Texture;
        hint = AddLabel(42, 27);
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        hint.Size = new Vector2(445, 64);
        detail = AddLabel(365, 34);
        detail.HorizontalAlignment = HorizontalAlignment.Right;
        detail.Size = new Vector2(440, 64);
        message = AddLabel(397, 34);
        bonus = AddLabel(478, 39);
        mark = new TextureRect {
            Position = new Vector2(25, 27), Size = new Vector2(70, 75),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = GD.Load<Texture2D>(Cards + "elite-mark.png"), MouseFilter = MouseFilterEnum.Ignore
        };
        content.AddChild(mark);
    }

    internal void Display(RoomAction card, int amount, bool exhausted, bool tired, int left = 8)
    {
        var kind = card.Kind;
        bool quick = kind == CardKind.Quick, careful = kind == CardKind.Careful;
        bool elite = kind == CardKind.Elite, bag = kind == CardKind.Bag;
        var (title, button, icon, accent) = kind switch
        {
            CardKind.Quick => ("快速探索","开始探索","","#fcf7e6"),
            CardKind.Careful => ("仔细探索","开始探索","","#fcf7e6"),
            CardKind.Zombie => ("丧尸","迎战丧尸","zombie","#ffad8d"),
            CardKind.Elite => ("精英丧尸","挑战精英","elite-zombie","#ff7779"),
            CardKind.Quest => ("特殊事件","查看线索","quest","#d2acff"),
            _ => ("遗落的背包","打开背包","backpack","#ffd569")
        };
        caption.Text = title;
        caption.AddThemeColorOverride("font_color", new Color(accent));
        art.Texture = quick ? quickArt : careful ? carefulArt : GD.Load<Texture2D>(Cards + icon + ".png");
        art.Position = card.Search ? new Vector2(100,-1) : new Vector2(100,20);
        art.Size = new Vector2(300, card.Search ? 232 : 210);
        mark.Visible = elite;
        hint.Text = quick ? "30% 落空" : careful ? "必有事件" : "";
        hint.AddThemeColorOverride("font_color", new Color(quick ? "#ffd294" : "#99e8d2"));
        var row0 = content.GetNode<Label>("Row0");
        var row1 = content.GetNode<Label>("Row1");
        var row2 = content.GetNode<Label>("Row2");
        var stamina = content.GetNode<TextureRect>("Stamina");
        row0.Visible = row1.Visible = stamina.Visible = costAmount.Visible = card.Search || card.Enemy;
        row2.Visible = card.Enemy;
        row0.Text = card.Search ? "消耗体力" : elite ? "遭遇类型" : "在场效果";
        row1.Text = card.Search ? "噪音增量" : "消耗体力";
        row2.Text = "撤离条件";
        int offset = card.Enemy ? 69 : 26;
        row0.Position = new Vector2(40,335 + (card.Search ? 26 : 0));
        row1.Position = new Vector2(40,404 + (card.Search ? 43 : 0));
        stamina.Position = new Vector2(366,339 + offset);
        costAmount.Position = new Vector2(421,333 + offset);
        costAmount.Text = card.Cost.ToString();
        detail.Text = !card.Enemy ? "" : elite ? "区域精英" : "探索噪音 +5%";
        detail.AddThemeColorOverride("font_color", new Color("#ffb969"));
        noise.Visible = card.Search || card.Enemy;
        noise.Position = new Vector2(238,card.Enemy ? 471 : 445);
        noise.Text = card.Search ? $"+{amount}%" : elite ? "击败精英" : "击败丧尸";
        noise.AddThemeColorOverride("font_color", new Color(card.Enemy || amount % 10 != 0
            ? "#ff8880" : quick ? "#9cccf1" : "#ffb969"));
        message.Visible = bonus.Visible = bag || kind == CardKind.Quest;
        message.Text = bag ? "拉链完好，里面沉甸甸的" : "发现了一条新的线索";
        bonus.Text = bag ? "一看就有好东西" : "消耗 1 次探索机会";
        bonus.AddThemeColorOverride("font_color",new Color(accent));
        bool disabled = tired || exhausted;
        content.Modulate = disabled ? new Color(0.52f,0.59f,0.63f) : Colors.White;
        if (!card.Search)
        {
            var plate = new Color(bag ? "#d78112" : elite ? "#c52a39" : card.Enemy ? "#80392f" : "#7942ca");
            var fill = new Color(bag ? "#ffb41a" : elite ? "#da2435" : card.Enemy ? "#e05430" : "#9354d7");
            plateTint.SetShaderParameter("hue", new Vector3(plate.R, plate.G, plate.B));
            buttonTint.SetShaderParameter("hue", new Vector3(fill.R, fill.G, fill.B));
        }
        foreach (string path in new[] { "Plate", "GridClip", "GridClip/Grid", "Separator" })
            content.GetNode<CanvasItem>(path).Material = card.Search ? null : plateTint;
        action.Material = card.Search ? null : buttonTint;
        action.SetState(exhausted ? (left == 0 ? "已搜完" : "支线预留") : tired ? "体力不足" : button,
            disabled ? 40 : 44, false, disabled);
    }
}
