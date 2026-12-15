using Godot;
using System;

public partial class PropertyAttributeCard : Panel
{
    private const int TotalFontSize = 58;
    private const int BreakdownFontSize = 24;
    private static readonly Color FrameFill = new("#101e29");
    private static readonly Color IncreasedColor = new("#a2e5b1");
    private static readonly Color DecreasedColor = new("#ff9d98");

    [Export] public string Caption { get; set; } = "";
    [Export] public Texture2D IconTexture { get; set; }
    [Export] public Color Accent { get; set; } = Colors.White;

    private Label _value;
    private Panel _breakdownPlate;
    private StyleBoxFlat _breakdownStyle;
    private RichTextLabel _breakdown;
    private ProgressBar _bar;
    private Label _experience;

    public override void _Ready()
    {
        _value = GetNode<Label>("Value");
        _breakdownPlate = GetNode<Panel>("BreakdownPlate");
        _breakdownStyle = CutCornerStyle(FrameFill, 5);
        _breakdownPlate.AddThemeStyleboxOverride("panel", _breakdownStyle);
        _breakdown = GetNode<RichTextLabel>("Breakdown");
        _bar = GetNode<ProgressBar>("Bar");
        _experience = GetNode<Label>("Experience");

        var edge = Accent.Darkened(0.49f);
        var frame = CutCornerStyle(FrameFill, 13, edge);
        frame.ShadowColor = new Color("#060f17");
        frame.ShadowSize = 2;
        frame.ShadowOffset = new Vector2(0, 3);
        AddThemeStyleboxOverride("panel", frame);

        GetNode<Panel>("Header").AddThemeStyleboxOverride("panel",
            CutCornerStyle(new Color("#12232e").Lerp(Accent, 0.12f), 8));
        var heading = GetNode<Label>("Name");
        heading.Text = Caption;
        heading.AddThemeColorOverride("font_color", Accent.Lightened(0.56f));

        GetNode<Panel>("IconFrame").AddThemeStyleboxOverride("panel",
            CutCornerStyle(new Color("#0b1721"), 9, Accent.Darkened(0.62f)));
        GetNode<Panel>("IconFrame/Inset").AddThemeStyleboxOverride("panel",
            CutCornerStyle(new Color("#13232e").Lerp(Accent, 0.09f), 7));
        GetNode<TextureRect>("IconFrame/Icon").Texture = IconTexture;
        _bar.AddThemeStyleboxOverride("fill", CutCornerStyle(Accent.Darkened(0.17f), 3));
    }

    internal void UpdateValues(int originalValue, int value, int experience)
    {
        string total = value.ToString();
        _value.AddThemeFontSizeOverride("font_size", FitNumber(_value, "font", total, TotalFontSize));
        _value.Text = total;

        long modifier = (long)value - originalValue;
        _breakdown.Clear();
        _breakdown.Visible = modifier != 0;
        _breakdownPlate.Visible = _breakdown.Visible;
        if (modifier == 0)
        {
            _value.RemoveThemeColorOverride("font_color");
        }
        else
        {
            var color = modifier > 0 ? IncreasedColor : DecreasedColor;
            _value.AddThemeColorOverride("font_color", color);
            _breakdownStyle.BgColor = new Color("#10202c").Lerp(color, 0.06f);
            string original = originalValue.ToString();
            string change = $" {modifier:+0;-0}";
            _breakdown.AddThemeFontSizeOverride("normal_font_size",
                FitNumber(_breakdown, "normal_font", original + change, BreakdownFontSize));
            _breakdown.AddText(original);
            _breakdown.PushColor(color);
            _breakdown.AddText(change);
            _breakdown.Pop();
        }

        _bar.MaxValue = PlayerManager.ExpMax;
        _bar.Value = Mathf.Clamp(experience, 0, PlayerManager.ExpMax);
        _experience.Text = $"{experience} / {PlayerManager.ExpMax}";
    }

    private int FitNumber(Control number, StringName fontName, string text, int fontSize)
    {
        var font = number.GetThemeFont(fontName);
        // 容器首次排版前，按卡片最小宽度计算数值栏的可用空间。
        float minimumWidth = CustomMinimumSize.X + number.OffsetRight - number.OffsetLeft;
        float width = Math.Max(number.Size.X, minimumWidth);
        while (fontSize > 12 && font.GetStringSize(text, fontSize: fontSize).X > width)
            fontSize--;
        return fontSize;
    }

    private static StyleBoxFlat CutCornerStyle(Color color, int bevel, Color? border = null)
    {
        var style = new StyleBoxFlat
        {
            BgColor = color,
            CornerRadiusTopLeft = bevel,
            CornerRadiusTopRight = bevel,
            CornerRadiusBottomLeft = bevel,
            CornerRadiusBottomRight = bevel,
            CornerDetail = 1,
            AntiAliasing = false
        };
        if (border is { } edge)
        {
            style.BorderColor = edge;
            style.SetBorderWidthAll(2);
        }
        return style;
    }
}
