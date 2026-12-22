using Godot;

public partial class BattleAttackCard : Control
{
    private const string Art = "res://Assets/Images/UI/Battle/Main/";
    private static readonly Shader Tint = GD.Load<Shader>("res://Assets/Images/UI/Explore/explore_card_dissolve.gdshader");
    private static readonly Color UnavailableFill = new("#56606b");
    private static readonly Color UnavailableText = new("#bdc7cf");
    private static readonly Color Ivory = new("#fcf7e6");
    private static readonly Color Amber = new("#ffb959");

    [Export] private bool precision;
    private readonly TextureRect[] symbols = new TextureRect[3];
    private readonly Label[] values = new Label[3];
    private readonly Label[] detailLabels = new Label[3];
    private ShaderMaterial actionTint;
    private Label caption;
    private TextureRect arrow;
    private Color actionColor;
    private Tween actionPulse;

    public Button ActionButton { get; private set; }
    public Button AnimationToggle { get; private set; }

    public override void _Ready()
    {
        var frameColor = new Color(precision ? "#ad73ed" : "#4caee7");
        actionColor = new Color(precision ? "#9a71d7" : "#489ad5");
        var frameTint = MakeTint(1, frameColor);
        GetNode<NinePatchRect>("Plate").Material = frameTint;
        GetNode<NinePatchRect>("IllustrationWell").Material = frameTint;
        GetNode<TextureRect>("IllustrationWell/Grid").Material = frameTint;

        ActionButton = GetNode<Button>("Action");
        ActionButton.Resized += CenterActionPivot;
        CenterActionPivot();
        actionTint = MakeTint(2, actionColor);
        ActionButton.Material = actionTint;
        caption = ActionButton.GetNode<Label>("Caption");
        arrow = ActionButton.GetNode<TextureRect>("Arrow");
        GetNode<Label>("Title").Text = precision ? "精准攻击" : "随机攻击";
        GetNode<Label>("StatTitle").Text = precision ? "剩余次数" : "命中概率";
        GetNode<TextureRect>("Symbol").Texture = GD.Load<Texture2D>(Art + (precision ? "action_target.png" : "action_dice.png"));

        var lineColor = new Color(precision ? "#593974" : "#235774");
        GetNode<ColorRect>("RuleLeft").Color = lineColor;
        GetNode<ColorRect>("RuleRight").Color = lineColor;
        AnimationToggle = GetNode<Button>("AnimationToggle");
        if (!precision)
        {
            GetNode<ColorRect>("RuleRight").Hide();
            AnimationToggle.Show();
            AnimationToggle.Draw += DrawAnimationCheck;
            AnimationToggle.Toggled += _ => AnimationToggle.QueueRedraw();
        }
        var tileStyle = new StyleBoxFlat { BgColor = new Color(precision ? "#1c132b" : "#071d2a"),
            BorderColor = lineColor, AntiAliasing = false, CornerDetail = 2 };
        tileStyle.SetBorderWidthAll(2);
        tileStyle.SetCornerRadiusAll(14);
        for (int index = 0; index < symbols.Length; index++)
        {
            var tile = GetNode<Panel>($"Part{index}");
            tile.AddThemeStyleboxOverride("panel", tileStyle);
            symbols[index] = tile.GetNode<TextureRect>("Symbol");
            values[index] = tile.GetNode<Label>("Value");
            detailLabels[index] = tile.GetNode<Label>("Detail");
        }
        ShowDetails(false);
        SetAvailability(false);
    }

    public void SetPartIcon(int index, Texture2D texture) => symbols[index].Texture = texture;

    public void SetDamage(string value) => GetNode<Label>("DamageValue").Text = value;

    public void SetReadout(int index, string value, string detail, Color detailColor, Color? valueColor = null)
    {
        values[index].Text = value;
        values[index].AddThemeColorOverride("font_color", valueColor ?? Amber);
        detailLabels[index].Text = detail;
        detailLabels[index].AddThemeColorOverride("font_color", detailColor);
        symbols[index].SelfModulate = valueColor.HasValue ? new Color(0.66f, 0.68f, 0.72f) : Colors.White;
    }

    public void ShowDetails(bool visible)
    {
        for (int index = 0; index < symbols.Length; index++)
        {
            detailLabels[index].Visible = visible;
            symbols[index].Position = new Vector2(visible ? 8 : 2, visible ? 4 : 13);
            symbols[index].Size = visible ? new Vector2(56, 56) : new Vector2(70, 72);
            values[index].Position = new Vector2(61, visible ? 3 : 0);
            values[index].Size = new Vector2(77, visible ? 56 : 98);
        }
    }

    public void SetAvailability(bool available, bool targeting = false)
    {
        ActionButton.Disabled = !available;
        actionTint.SetShaderParameter("hue", Rgb(available ? actionColor : UnavailableFill));
        caption.Text = targeting ? "取消选择" : precision ? "选择部位" : "立即攻击";
        caption.AddThemeColorOverride("font_color", available ? Ivory : UnavailableText);
        arrow.Visible = !targeting;
        arrow.SelfModulate = available ? Colors.White : UnavailableText;
        caption.Position = new Vector2(targeting ? 73 : 55, 0);
        UpdateActionPulse(available && !targeting);
    }

    private void CenterActionPivot() => ActionButton.PivotOffset = ActionButton.Size / 2;

    private void DrawAnimationCheck()
    {
        var origin = new Vector2(14, (AnimationToggle.Size.Y - 29) / 2);
        var tint = new Color(AnimationToggle.Disabled ? "#7a94a3" :
            AnimationToggle.ButtonPressed ? "#7ee3f2" : "#adc9db");
        AnimationToggle.DrawRect(new Rect2(origin, new Vector2(29, 29)), tint, false, 3);
        if (AnimationToggle.ButtonPressed)
            AnimationToggle.DrawPolyline(new[] { origin + new Vector2(5, 14),
                origin + new Vector2(12, 21), origin + new Vector2(24, 7) }, tint, 4, true);
    }

    private void UpdateActionPulse(bool enabled)
    {
        if (!enabled)
        {
            actionPulse?.Kill();
            actionPulse = null;
            ActionButton.Scale = Vector2.One;
            return;
        }
        if (actionPulse != null)
            return;

        actionPulse = CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        actionPulse.TweenProperty(ActionButton, "scale", Vector2.One * 1.045f, 0.62);
        actionPulse.TweenProperty(ActionButton, "scale", Vector2.One, 0.62);
        actionPulse.TweenInterval(0.16);
    }

    private static ShaderMaterial MakeTint(int mode, Color color)
    {
        var material = new ShaderMaterial { Shader = Tint };
        material.SetShaderParameter("tint_mode", mode);
        material.SetShaderParameter("search_card", true);
        material.SetShaderParameter("hue", Rgb(color));
        return material;
    }

    private static Vector3 Rgb(Color color) => new(color.R, color.G, color.B);
}
