using Godot;
using System;

public partial class PropertyAttributeCard : Panel
{
    private const int TotalFontSize = 62;
    private const int BreakdownFontSize = 30;
    private static readonly Color FrameFill = new(0.02f, 0.086f, 0.145f, 0.96f);
    private static readonly Color NormalValueColor = new(0.988f, 0.969f, 0.902f, 1f);
    private static readonly Color IncreasedColor = new("#84eb9e");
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
        _breakdownStyle = RoundedStyle(new Color(0.015f, 0.07f, 0.12f, 0.92f), 7, 7, 7, 7);
        _breakdownPlate.AddThemeStyleboxOverride("panel", _breakdownStyle);
        _breakdown = GetNode<RichTextLabel>("Breakdown");
        _bar = GetNode<ProgressBar>("Bar");
        _experience = GetNode<Label>("Experience");

        var edge = Accent.Darkened(0.32f);
        edge.A = 0.88f;
        var frame = RoundedStyle(FrameFill, 14, 14, 14, 14, edge, 2);
        frame.ShadowColor = new Color(0f, 0f, 0f, 0.35f);
        frame.ShadowSize = 6;
        frame.ShadowOffset = new Vector2(0, 3);
        AddThemeStyleboxOverride("panel", frame);

        var headerBg = new Color(0.04f, 0.13f, 0.21f, 0.95f).Lerp(Accent, 0.22f);
        GetNode<Panel>("Header").AddThemeStyleboxOverride("panel",
            RoundedStyle(headerBg, 10, 10, 4, 4));
        var heading = GetNode<Label>("Name");
        heading.Text = Caption;
        heading.AddThemeColorOverride("font_color", Accent.Lightened(0.48f));

        var iconBorder = Accent.Darkened(0.48f);
        iconBorder.A = 0.78f;
        GetNode<Panel>("IconFrame").AddThemeStyleboxOverride("panel",
            RoundedStyle(new Color(0.012f, 0.055f, 0.095f, 0.96f), 11, 11, 11, 11, iconBorder, 1));
        GetNode<Panel>("IconFrame/Inset").AddThemeStyleboxOverride("panel",
            RoundedStyle(new Color(0.025f, 0.105f, 0.17f, 0.90f).Lerp(Accent, 0.08f), 8, 8, 8, 8));
        GetNode<TextureRect>("IconFrame/Icon").Texture = IconTexture;

        _bar.AddThemeStyleboxOverride("fill", RoundedStyle(Accent.Lightened(0.05f), 4, 4, 4, 4));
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
            _value.AddThemeColorOverride("font_color", NormalValueColor);
            _value.OffsetTop = 77f;
            _value.OffsetBottom = 149f;
        }
        else
        {
            _value.OffsetTop = 51f;
            _value.OffsetBottom = 123f;
            var color = modifier > 0 ? IncreasedColor : DecreasedColor;
            _value.AddThemeColorOverride("font_color", color);
            var plateBorder = color;
            plateBorder.A = 0.32f;
            _breakdownStyle.BgColor = new Color(0.02f, 0.085f, 0.14f, 0.94f).Lerp(color, 0.10f);
            _breakdownStyle.BorderColor = plateBorder;
            _breakdownStyle.SetBorderWidthAll(1);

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
        float minimumWidth = CustomMinimumSize.X + number.OffsetRight - number.OffsetLeft;
        float width = Math.Max(number.Size.X, minimumWidth);
        while (fontSize > 12 && font.GetStringSize(text, fontSize: fontSize).X > width)
            fontSize--;
        return fontSize;
    }

    private static StyleBoxFlat RoundedStyle(Color color, int tl, int tr, int br, int bl, Color? border = null, int borderWidth = 2)
    {
        var style = new StyleBoxFlat
        {
            BgColor = color,
            CornerRadiusTopLeft = tl,
            CornerRadiusTopRight = tr,
            CornerRadiusBottomRight = br,
            CornerRadiusBottomLeft = bl
        };
        if (border is { } edge)
        {
            style.BorderColor = edge;
            style.SetBorderWidthAll(borderWidth);
        }
        return style;
    }
}
