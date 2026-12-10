using Godot;

public partial class ItemPickupCard : Control
{
    private readonly record struct Finish(Color Edge, Color Face, Color Highlight, Color IconPanel);

    private static readonly Finish[] Finishes =
    {
        new(new("#639481"), new("#142d2d"), new("#27433c"), new("#132a28")),
        new(new("#5793bd"), new("#102a3d"), new("#204766"), new("#112b3e")),
        new(new("#9472b7"), new("#272139"), new("#46345c"), new("#242035")),
        new(new("#b28a55"), new("#31291f"), new("#554028"), new("#2e251a")),
    };

    internal void SetItem(MyProject.Item item, int count)
    {
        int rarity = item.Rarity is >= 1 and <= 4 ? item.Rarity : 1;
        var (_, accent) = WarehouseItem.GetRarityStyle(rarity);
        var finish = Finishes[rarity - 1];
        Color dark = new("#07121b");

        Shade(GetNode<Polygon2D>("Frame"), accent, finish.Edge.Darkened(0.28f));
        Shade(GetNode<Polygon2D>("Face"), finish.Face, new Color("#0d1a25"));
        GetNode<ColorRect>("Highlight").Color = finish.Highlight;
        GetNode<Polygon2D>("RarityStripe").Color = accent;
        GetNode<ColorRect>("IconBorder").Color = finish.Edge.Lerp(dark, 0.58f);
        GetNode<ColorRect>("IconPanel").Color = finish.IconPanel;
        GetNode<ColorRect>("AmountPanel").Color = finish.Highlight.Lerp(new Color("#0b1621"), 0.6f);
        GetNode<ColorRect>("AmountDivider").Color = finish.Edge.Lerp(dark, 0.55f);
        GetNode<TextureRect>("Icon").Texture = WarehouseItem.GetFittedIcon(Item.GetIcon(item));

        FitText(GetNode<Label>("ItemName"), item.Name, 30, 22);
        var amount = GetNode<Label>("Amount");
        amount.AddThemeColorOverride("font_color", accent);
        FitText(amount, $"+{count}", 32, 8);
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
