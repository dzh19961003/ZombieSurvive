using Godot;
using MyProject;
using System;

public partial class RoomCard : Control
{
    [Export] private Label nameLabel;
    [Export] private Label progressLabel;
    [Export] private Label totalLabel;
    [Export] private HBoxContainer supplyRow;
    [Export] private ExploreActionButton clickBtn;
    [Export] private TextureRect photo;
    [Export] private Texture2D supplyIcons;
    [Export] private Control content;

    public int RoomID { get; private set; }
    public bool IsFinished { get; private set; }
    public Action<int> OnCardClicked;

    public override void _Ready() => clickBtn.Pressed += () => OnCardClicked?.Invoke(RoomID);

    public void Setup(Room room, int left)
    {
        RoomID = room.ID;
        IsFinished = left <= 0;
        nameLabel.Text = room.Name;
        progressLabel.Text = left.ToString();
        totalLabel.Text = $"/ {room.ExploreNum}";
        photo.Texture = ExploreBackdrop.RoomTexture(room.Image);
        if (IsFinished)
        {
            content.Modulate = new Color(0.62f, 0.71f, 0.76f);
            clickBtn.SetState("进入", 46, true, false);
        }

        int[] amounts = { room.Medic, room.Food, room.Equip, room.Material };
        for (int i = 0; i < amounts.Length; i++)
        {
            if (amounts[i] <= 0) continue;
            supplyRow.AddChild(new TextureRect
            {
                Texture = new AtlasTexture { Atlas = supplyIcons, Region = new Rect2(i * 54, 0, 54, 54), FilterClip = true },
                TextureFilter = TextureFilterEnum.Linear,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore
            });
        }
    }

    public void SetDisplayWidth(int width)
    {
        CustomMinimumSize = new Vector2(width, 696);
        var font = nameLabel.GetThemeFont("font");
        int size = width > 400 ? 47 : 42;
        while (size > 24 && font.GetStringSize(nameLabel.Text, fontSize: size).X > width - 104) size--;
        nameLabel.AddThemeFontSizeOverride("font_size", size);
        int count = supplyRow.GetChildCount();
        if (count == 0) return;
        int side = Math.Min(62, (width - 131 - 9 * (count - 1)) / count);
        foreach (TextureRect icon in supplyRow.GetChildren())
            icon.CustomMinimumSize = new Vector2(side, side);
    }
}
