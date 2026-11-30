using Godot;
using MyProject;
using System.Collections.Generic;
using System.Globalization;

public partial class WarehouseItem : Item
{
    [Export] public Label ItemName;
    [Export] public PanelContainer QuantityBadge;
    [Export] public ColorRect RarityLine;
    [Export] public ShaderMaterial OccupiedSlotMaterial;

    internal (string Name, Color Accent) RarityStyle { get; private set; }

    private const int NameFontSize = 28;
    private const int MinimumNameFontSize = 21;
    private const int QuantityFontSize = 31;
    private const int QuantityBadgeMaxWidth = 112;
    private static readonly Color EmptySlotTint = new(0.70f, 0.78f, 0.84f);
    private static readonly (string Name, Color Accent)[] RarityStyles =
    {
        ("普通", Color.FromHtml("#A2E5B1")),
        ("精良", Color.FromHtml("#81CAFF")),
        ("稀有", Color.FromHtml("#D7A9FF")),
        ("史诗", Color.FromHtml("#FFC47D")),
    };
    private static readonly Dictionary<Texture2D, Texture2D> FittedIcons = new();

    public override void InitialItem()
    {
        base.InitialItem();

        bool occupied = ID != 0;
        ItemName.Visible = occupied;
        QuantityBadge.Visible = occupied;
        RarityLine.Visible = occupied;
        BG.Disabled = !occupied;
        BG.Material = occupied ? OccupiedSlotMaterial : null;
        BG.SelfModulate = occupied ? Colors.White : EmptySlotTint;
        BG.MouseDefaultCursorShape = occupied ? CursorShape.PointingHand : CursorShape.Arrow;
        if (!occupied)
        {
            BG.TooltipText = "";
            return;
        }

        var item = ConfigManager.Instance.itemDic[ID];
        RarityStyle = RarityStyles[item.Rarity - 1];
        RarityLine.Color = RarityStyle.Accent;
        BG.TooltipText = item.Name;
        itemIcon.Texture = GetFittedIcon(itemIcon.Texture);

        float nameWidth = ItemName.Size.X - ItemName.GetThemeStylebox("normal").GetMinimumSize().X;
        SetFittedText(ItemName, item.Name, nameWidth, NameFontSize, MinimumNameFontSize);

        string quantity = $"{num.ToString("N0", CultureInfo.InvariantCulture)}";
        float quantityWidth = QuantityBadgeMaxWidth - QuantityBadge.GetThemeStylebox("panel").GetMinimumSize().X;
        SetFittedText(numLabel, quantity, quantityWidth, QuantityFontSize, 1);
    }

    private static void SetFittedText(Label label, string text, float availableWidth, int fontSize, int minimumFontSize)
    {
        var font = label.GetThemeFont("font");
        while (fontSize > minimumFontSize && font.GetStringSize(text, fontSize: fontSize).X > availableWidth)
            fontSize--;

        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.Text = text;
    }

    private static Texture2D GetFittedIcon(Texture2D texture)
    {
        if (texture == null) return null;
        if (FittedIcons.TryGetValue(texture, out var fitted)) return fitted;

        using var image = texture.GetImage();
        Rect2I bounds = image?.GetUsedRect() ?? default;
        fitted = bounds.HasArea()
            ? new AtlasTexture { Atlas = texture, Region = bounds, FilterClip = true }
            : texture;
        FittedIcons[texture] = fitted;
        return fitted;
    }
}
