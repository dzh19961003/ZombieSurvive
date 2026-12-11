using Godot;

public partial class ExploreBackdrop : TextureRect
{
    [Export] private Texture2D corridor;
    [Export] private Texture2D netbar;

    public void ShowBuilding(string buildingImage) =>
        Texture = LoadBackground("BuildingBg", buildingImage) ?? corridor;

    public void ShowRoom(string buildingImage, string roomImage) =>
        Texture = LoadBackground("RoomBg", roomImage)
            ?? LoadBackground("BuildingBg", buildingImage)
            ?? (buildingImage == "building_netbar" ? netbar : corridor);

    private static Texture2D LoadBackground(string folder, string image)
    {
        if (string.IsNullOrEmpty(image)) return null;
        string path = $"res://Assets/Images/{folder}/{image}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }
}
