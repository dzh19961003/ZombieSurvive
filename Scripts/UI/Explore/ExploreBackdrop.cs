using Godot;

public partial class ExploreBackdrop : TextureRect
{
    // 入口和房间卡片使用同一套房间图，缺图时保留场景中的默认图。
    public void ShowRoom(string roomImage) => Texture = RoomTexture(roomImage) ?? Texture;

    internal static Texture2D RoomTexture(string image)
    {
        if (string.IsNullOrEmpty(image)) return null;
        string path = $"res://Assets/Images/RoomBg/{image}.png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }
}
