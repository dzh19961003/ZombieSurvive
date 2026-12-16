using Godot;

public partial class ExploreStrategyButton : Control
{
    [Export] public ExploreActionButton action;
    [Export] public Marker2D origin;
    [Export] private Label noise;
    [Export] private Label costAmount;
    [Export] private Control content;
    [Export] private Label caption;
    [Export] private TextureRect art;
    [Export] private Texture2D carefulArt;
    private static readonly Shader CardShader =
        GD.Load<Shader>("res://Assets/Images/UI/Explore/explore_card_dissolve.gdshader");
    private ShaderMaterial plainMaterial, plateTint, buttonTint;
    private Texture2D quickArt;
    private Texture2D noiseTexture, halfNoiseTexture;
    private Label detail, message, bonus, remainingTime;
    private TextureRect mark, hourglass;
    internal const int NoiseMarkerWidth = 52;
    internal HBoxContainer NoiseMarkers { get; private set; }
    private const string Cards = "res://Assets/Images/UI/Explore/Strategy/Cards/";
    private const int FirstRowCenter = 368;
    private const int SecondRowCenter = 436;
    private const int ThirdRowCenter = 504;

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
        plainMaterial = new ShaderMaterial { Shader = CardShader };
        plateTint = new ShaderMaterial { Shader = CardShader };
        plateTint.SetShaderParameter("tint_mode", 1);
        buttonTint = new ShaderMaterial { Shader = CardShader };
        buttonTint.SetShaderParameter("tint_mode", 2);
        quickArt = art.Texture;
        NoiseMarkers = new HBoxContainer
        {
            Position = new Vector2(238, 445), Size = new Vector2(222, 64),
            Alignment = BoxContainer.AlignmentMode.End, MouseFilter = MouseFilterEnum.Ignore
        };
        NoiseMarkers.AddThemeConstantOverride("separation", 8);
        content.AddChild(NoiseMarkers);
        noiseTexture = GD.Load<Texture2D>("res://Assets/Images/UI/Explore/Strategy/Refined/icon_noise.png");
        halfNoiseTexture = new AtlasTexture
        {
            Atlas = noiseTexture, FilterClip = true,
            Region = new Rect2(0, 0, noiseTexture.GetWidth() / 2f, noiseTexture.GetHeight())
        };
        for (int i = 0; i < 3; i++)
        {
            NoiseMarkers.AddChild(new TextureRect
            {
                Texture = noiseTexture, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
            });
        }
        detail = AddLabel(FirstRowCenter, 32);
        detail.HorizontalAlignment = HorizontalAlignment.Right;
        detail.Position = new Vector2(188, FirstRowCenter - 32);
        detail.Size = new Vector2(272, 64);
        message = AddLabel(397, 34);
        bonus = AddLabel(478, 39);
        remainingTime = AddLabel(FirstRowCenter, 46);
        remainingTime.HorizontalAlignment = HorizontalAlignment.Right;
        remainingTime.Size = new Vector2(440, 64);
        remainingTime.AddThemeColorOverride("font_color", new Color("#ffc269"));
        hourglass = new TextureRect
        {
            Position = new Vector2(350, FirstRowCenter - 32), Size = new Vector2(58, 64),
            Texture = GD.Load<Texture2D>("res://Assets/Images/UI/state_time.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
        };
        content.AddChild(hourglass);
        mark = new TextureRect {
            Position = new Vector2(25, 27), Size = new Vector2(70, 75),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = GD.Load<Texture2D>(Cards + "elite-mark.png"), MouseFilter = MouseFilterEnum.Ignore
        };
        content.AddChild(mark);
        ApplyDissolveMaterial(this);
        foreach (string path in new[] { "Plate", "GridClip", "GridClip/Grid", "Separator" })
            content.GetNode<CanvasItem>(path).Material = plateTint;
        action.Material = buttonTint;
    }

    private void ApplyDissolveMaterial(CanvasItem item)
    {
        item.Material = plainMaterial;
        foreach (Node child in item.GetChildren())
            if (child is CanvasItem canvasItem)
                ApplyDissolveMaterial(canvasItem);
    }

    internal void SetDissolve(float amount)
    {
        Vector2 cardOrigin = GetGlobalTransform().Origin;
        plainMaterial.SetShaderParameter("card_origin", cardOrigin);
        plateTint.SetShaderParameter("card_origin", cardOrigin);
        buttonTint.SetShaderParameter("card_origin", cardOrigin);
        plainMaterial.SetShaderParameter("dissolve", amount);
        plateTint.SetShaderParameter("dissolve", amount);
        buttonTint.SetShaderParameter("dissolve", amount);
    }

    internal void Display(RoomAction card, float amount, bool exhausted, bool tired, int left = 8)
    {
        var kind = card.Kind;
        bool quick = kind == CardKind.Quick, careful = kind == CardKind.Careful;
        bool elite = kind == CardKind.Elite, bag = kind == CardKind.Bag, safeHouse = kind == CardKind.SafeHouse;
        var (title, button, icon, accent) = kind switch
        {
            CardKind.Quick => ("快速探索","开始探索","","#fcf7e6"),
            CardKind.Careful => ("仔细探索","开始探索","","#fcf7e6"),
            CardKind.Zombie => ("丧尸","迎战丧尸","zombie","#ffad8d"),
            CardKind.WanderingZombie => ("游荡丧尸","偷袭丧尸","zombie","#ffad8d"),
            CardKind.Elite => ("精英丧尸","挑战精英","elite-zombie","#ff7779"),
            CardKind.Quest => ("特殊事件","查看线索","quest","#d2acff"),
            CardKind.SafeHouse => ("安全屋","休息","safehouse-door","#f5f4df"),
            _ => ("遗落的背包","打开背包","backpack","#ffd569")
        };
        caption.Text = title;
        caption.AddThemeColorOverride("font_color", new Color(accent));
        art.Texture = quick ? quickArt : careful ? carefulArt : GD.Load<Texture2D>(Cards + icon + ".png");
        art.Position = new Vector2(100, 16);
        art.Size = new Vector2(300, 200);
        mark.Visible = elite;
        var row0 = content.GetNode<Label>("Row0");
        var row1 = content.GetNode<Label>("Row1");
        var row2 = content.GetNode<Label>("Row2");
        var stamina = content.GetNode<TextureRect>("Stamina");
        row0.Visible = card.Search || card.Enemy;
        row1.Visible = stamina.Visible = costAmount.Visible = card.Search || card.BlocksRetreat;
        row2.Visible = card.Enemy;
        row0.Text = card.Wandering ? "剩余时间" : card.Search ? "消耗体力" : elite ? "遭遇类型" : "在场效果";
        row1.Text = card.Search ? "制造噪音" : "消耗体力";
        row2.Text = "撤离条件";
        row0.Position = new Vector2(40, FirstRowCenter - 31);
        row1.Position = new Vector2(40, SecondRowCenter - 31);
        row2.Position = new Vector2(40, ThirdRowCenter - 31);
        int staminaRow = card.Enemy ? SecondRowCenter : FirstRowCenter;
        stamina.Position = new Vector2(366, staminaRow - 27);
        costAmount.Position = new Vector2(421, staminaRow - 32);
        costAmount.Text = card.Cost.ToString();
        detail.Visible = card.BlocksRetreat;
        detail.Text = elite ? "区域精英" : $"探索噪音 +{Consts.ZombieExploreNoisePenalty:0.#} 格";
        detail.AddThemeColorOverride("font_color", new Color("#ffb969"));
        remainingTime.Visible = hourglass.Visible = card.Wandering;
        remainingTime.Text = card.Wandering ? card.Id.ToString() : "";
        noise.Visible = card.Enemy;
        noise.Position = new Vector2(238, ThirdRowCenter - 32);
        noise.Text = card.Wandering ? "可直接撤离" : elite ? "击败精英" : "击败丧尸";
        noise.AddThemeColorOverride("font_color", new Color(card.Wandering ? "#a2e0cf" : "#ff8880"));
        NoiseMarkers.Visible = card.Search;
        NoiseMarkers.Position = new Vector2(238, SecondRowCenter - 32);
        NoiseMarkers.Modulate = new Color(quick ? "#94d2fa" : "#d5acff");
        for (int i = 0; i < NoiseMarkers.GetChildCount(); i++)
        {
            var marker = NoiseMarkers.GetChild<TextureRect>(i);
            float fraction = Mathf.Clamp(amount - i, 0, 1);
            marker.Visible = fraction > 0;
            marker.Texture = fraction < 1 ? halfNoiseTexture : noiseTexture;
            marker.CustomMinimumSize = new Vector2(NoiseMarkerWidth * fraction, NoiseMarkerWidth);
        }
        message.Visible = bonus.Visible = bag || safeHouse || kind == CardKind.Quest;
        message.HorizontalAlignment = bonus.HorizontalAlignment =
            safeHouse ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        message.Position = new Vector2(safeHouse ? 40 : 20, 366);
        bonus.Position = new Vector2(safeHouse ? 40 : 20, 442);
        message.Size = bonus.Size = new Vector2(safeHouse ? 420 : 460, 64);
        message.Text = safeHouse ? "休息一下" : bag ? "拉链完好，里面沉甸甸的" : "发现了一条新的线索";
        bonus.Text = safeHouse ? "回复体力与生命" : bag ? "一看就有好东西" : "消耗 1 次探索机会";
        bonus.AddThemeColorOverride("font_color", new Color(safeHouse ? "#a2e0cf" : accent));
        bool disabled = tired || exhausted;
        content.Modulate = disabled ? new Color(0.52f,0.59f,0.63f) : Colors.White;
        var plate = new Color(quick ? "#4caee7" : careful ? "#ad73ed" : bag ? "#d78112" : safeHouse ? "#4fbb79" : elite ? "#c52a39" :
            card.Wandering ? "#a6453e" : card.Enemy ? "#80392f" : "#7942ca");
        var fill = new Color(quick ? "#489ad5" : careful ? "#9a71d7" : bag ? "#ffb41a" : safeHouse ? "#4caa66" : elite ? "#da2435" : card.Enemy ? "#e05430" : "#9354d7");
        plateTint.SetShaderParameter("hue", new Vector3(plate.R, plate.G, plate.B));
        plateTint.SetShaderParameter("search_card", card.Search || safeHouse);
        buttonTint.SetShaderParameter("hue", new Vector3(fill.R, fill.G, fill.B));
        action.SetState(exhausted ? (left == 0 ? "已搜完" : "支线预留") : tired ? "体力不足" : button,
            disabled ? 40 : 44, false, disabled);
    }
}
