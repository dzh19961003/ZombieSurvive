using Godot;
using MyProject;

public partial class Buildings : Control
{
    [Export] private TextureRect buildingImage;
    [Export] private TextureRect namePlate;
    [Export] private HBoxContainer stars;
    [Export] private Label nameLabel;
    [Export] private Button tipsButton;
    [Export] private Texture2D undiscoveredImage;
    [Export] private bool discovered = true;

    private Building _building;

    public int ID;

    public override void _Ready()
    {
        if (!discovered)
            RefreshPresentation();

        tipsButton.Pressed += () =>
        {
            if (discovered && _building != null &&
                UIManager.Instance?.ShowUI("res://UI/Explore/BuildingTips.tscn") is BuildingTips tips)
                tips.InitialTips(ID);
        };
    }

    public void InitialBuilding(int buildingID)
    {
        ID = buildingID;
        _building = ConfigManager.Instance.buildingDic[buildingID];
        RefreshPresentation();
    }

    public void SetDiscovered(bool value)
    {
        if (discovered == value)
            return;

        discovered = value;
        RefreshPresentation();
    }

    internal static Texture2D LoadPortrait(string image)
    {
        Texture2D texture = GD.Load<Texture2D>($"res://Assets/Images/Building/{image}.png");
        using Image pixels = texture.GetImage();
        if (pixels.IsCompressed())
            pixels.Decompress();
        return new AtlasTexture { Atlas = texture, Region = pixels.GetUsedRect(), FilterClip = true };
    }

    private void RefreshPresentation()
    {
        tipsButton.Disabled = !discovered;
        stars.Visible = discovered;
        if (discovered && _building == null)
            return;

        if (discovered)
        {
            buildingImage.Texture = LoadPortrait(_building.Image);

            nameLabel.Text = _building.Name;
            for (int index = 0; index < stars.GetChildCount(); index++)
                stars.GetChild<Control>(index).Visible = index < _building.Stars;
        }
        else
        {
            buildingImage.Texture = undiscoveredImage;
            nameLabel.Text = "未发现";
        }

        nameLabel.Position = new Vector2(nameLabel.Position.X, discovered ? 1f : 13f);
        const float maxWidth = 276f;
        const float maxHeight = 221f;
        Vector2 textureSize = buildingImage.Texture.GetSize();
        float fit = Mathf.Min(maxWidth / textureSize.X, maxHeight / textureSize.Y);
        Vector2 artSize = textureSize * fit;
        buildingImage.Size = artSize;
        buildingImage.Position = new Vector2(-artSize.X * 0.5f, -artSize.Y);
        namePlate.Position = new Vector2(-117f, -artSize.Y - 81f);

        float clickWidth = Mathf.Max(artSize.X, namePlate.Size.X);
        tipsButton.Size = new Vector2(clickWidth, -namePlate.Position.Y);
        tipsButton.Position = new Vector2(-clickWidth * 0.5f, namePlate.Position.Y);
    }
}
