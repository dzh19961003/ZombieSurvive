using Godot;

internal enum ExplorationNoticeKind { Health, Armor, Noise, ExploreStamina }

public partial class ItemPickupCard : Control
{
    [Export] private bool journal;
    private static readonly Color[] Inks = { new("#426239"), new("#206282"), new("#6c3c7e"), new("#974516") };

    private readonly record struct Finish(Color Edge, Color Face, Color Highlight, Color IconPanel);

    private static readonly Finish[] Finishes =
    {
        new(new("#639481"), new("#142d2d"), new("#27433c"), new("#132a28")),
        new(new("#5793bd"), new("#102a3d"), new("#204766"), new("#112b3e")),
        new(new("#9472b7"), new("#272139"), new("#46345c"), new("#242035")),
        new(new("#b28a55"), new("#31291f"), new("#554028"), new("#2e251a")),
    };
    private static readonly Finish StatusFinish =
        new(new("#548ba3"), new("#102a37"), new("#264654"), new("#102738"));

    internal void SetItem(MyProject.Item item, int count)
    {
        int rarity = item.Rarity is >= 1 and <= 4 ? item.Rarity : 1;
        if (journal)
        {
            SetJournal(Inks[rarity - 1], Item.GetIcon(item), item.Name, $"+{count}");
            return;
        }
        var (_, accent) = WarehouseItem.GetRarityStyle(rarity);
        SetContents(Finishes[rarity - 1], accent, accent, Item.GetIcon(item), item.Name, $"+{count}");
    }

    internal void SetStatus(ExplorationNoticeKind kind, double delta)
    {
        var (name, iconPath) = kind switch
        {
            ExplorationNoticeKind.Health => ("生命", "res://Assets/Images/UI/Battle/battle_vital_health.tres"),
            ExplorationNoticeKind.Armor => ("护甲", "res://Assets/Images/UI/Battle/battle_vital_armor.tres"),
            ExplorationNoticeKind.ExploreStamina => ("探索体力", "res://Assets/Images/UI/Explore/Strategy/strategy_stamina.png"),
            _ => ("噪音", "res://Assets/Images/UI/Explore/Strategy/Refined/icon_noise.png"),
        };
        SetEffect(name, GD.Load<Texture2D>(iconPath), delta, kind == ExplorationNoticeKind.Noise);
    }

    internal void SetEffect(string name, Texture2D icon, double delta, bool noise = false)
    {
        Color valueColor = new(noise && delta > 0 ? "#ffc477" :
            delta < 0 ? "#ff8e7e" : "#a2e5b1");
        string amount = delta.ToString("+0.#;−0.#");
        if (journal)
        {
            var ink = new Color(noise ? "#a63726" : delta < 0 ? "#9a5019" : "#326958");
            SetJournal(ink, icon, name, amount);
            if (noise) GetNode<TextureRect>("Icon").Modulate = new Color(1.7f, 0.53f, 0.31f);
            return;
        }
        SetContents(StatusFinish, StatusFinish.Edge, valueColor, icon, name, amount);
        if (noise)
            GetNode<TextureRect>("Icon").Modulate = new Color("#ffc477");
        var panel = GetNode<Control>("AmountPanel");
        var divider = GetNode<Control>("AmountDivider");
        var value = GetNode<Label>("Amount");
        float dividerX = name.Length > 2 ? 209 : 166;
        panel.OffsetLeft = divider.OffsetLeft = dividerX;
        divider.OffsetRight = dividerX + 2;
        value.OffsetLeft = dividerX + 8;
        value.HorizontalAlignment = HorizontalAlignment.Right;
        FitText(value, amount, 32, 20);
        GetNode<Label>("ItemName").OffsetRight = dividerX - 4;
    }

    private void SetJournal(Color ink, Texture2D icon, string name, string amount)
    {
        GetNode<TextureRect>("Icon").Texture = WarehouseItem.GetFittedIcon(icon);
        FitText(GetNode<Label>("ItemName"), name, 27, 18);
        var value = GetNode<Label>("Amount");
        value.AddThemeColorOverride("font_color", ink);
        FitText(value, amount, 28, 14);
        var frame = new StyleBoxFlat
        {
            BgColor = new Color(ink, 0.075f),
            BorderColor = new Color(ink, 0.66f)
        };
        frame.SetBorderWidthAll(2);
        frame.SetCornerRadiusAll(6);
        Draw += () =>
        {
            DrawStyleBox(frame, new Rect2(Vector2.Zero, Size));
            DrawRect(new Rect2(4, 5, 4, 48), ink);
            DrawRect(new Rect2(182, 8, 2, 42), new Color(ink, 0.4f));
        };
    }

    private void SetContents(Finish finish, Color accent, Color valueColor, Texture2D icon, string name, string amountText)
    {
        Color dark = new("#07121b");

        Shade(GetNode<Polygon2D>("Frame"), accent, finish.Edge.Darkened(0.28f));
        Shade(GetNode<Polygon2D>("Face"), finish.Face, new Color("#0d1a25"));
        GetNode<ColorRect>("Highlight").Color = finish.Highlight;
        GetNode<Polygon2D>("RarityStripe").Color = accent;
        GetNode<ColorRect>("IconBorder").Color = finish.Edge.Lerp(dark, 0.58f);
        GetNode<ColorRect>("IconPanel").Color = finish.IconPanel;
        GetNode<ColorRect>("AmountPanel").Color = finish.Highlight.Lerp(new Color("#0b1621"), 0.6f);
        GetNode<ColorRect>("AmountDivider").Color = finish.Edge.Lerp(dark, 0.55f);
        GetNode<TextureRect>("Icon").Texture = WarehouseItem.GetFittedIcon(icon);

        FitText(GetNode<Label>("ItemName"), name, 30, 22);
        var amount = GetNode<Label>("Amount");
        amount.AddThemeColorOverride("font_color", valueColor);
        FitText(amount, amountText, 32, 8);
    }

    private void Shade(Polygon2D polygon, Color left, Color right)
    {
        Vector2[] points = polygon.Polygon;
        var colors = new Color[points.Length];
        for (int i = 0; i < points.Length; i++)
            colors[i] = left.Lerp(right, points[i].X / Size.X);
        polygon.VertexColors = colors;
    }

    private static void FitText(Label label, string text, int size, int minimum)
    {
        var font = label.GetThemeFont("font");
        while (size > minimum && font.GetStringSize(text, fontSize: size).X > label.Size.X)
            size--;
        label.AddThemeFontSizeOverride("font_size", size);
        label.Text = text;
    }
}
