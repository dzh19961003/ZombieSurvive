using Godot;
using System.Linq;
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
    public Action<Control, string> OnSupplyClicked;

    public override void _Ready() => clickBtn.Pressed += () => OnCardClicked?.Invoke(RoomID);

    public void Setup(Room room, int left)
    {
        RoomID = room.ID;
        var gm = GameManager.Instance;
        var deck = gm?.FindDeck(room.ID);
        IsFinished = left <= 0 && (deck == null || deck.Empty);
        if (room.BossPool > 0 && left > 0 && UIManager.HasBattleEnemies(room.BossPool) ||
            deck?.All.Any(c => c.Kind == CardKind.Elite) == true)
            AddBadge("elite-mark", false);
        if (deck?.HasQuest == true) AddBadge("quest-mark", true);
        nameLabel.Text = room.Name;
        progressLabel.Text = Mathf.Clamp(room.ExploreNum - left, 0, room.ExploreNum).ToString();
        totalLabel.Text = $"/ {room.ExploreNum}";
        photo.Texture = ExploreBackdrop.RoomTexture(room.Image);
        if (IsFinished)
        {
            content.Modulate = new Color(0.62f, 0.71f, 0.76f);
            clickBtn.SetState("进入", 46, true, false);
        }

        (int amount, string name)[] supplies =
            { (room.Medic, "药品"), (room.Food, "食物"), (room.Equip, "装备"), (room.Material, "材料") };
        for (int i = 0; i < supplies.Length; i++)
        {
            var (amount, name) = supplies[i];
            if (amount <= 0) continue;
            var icon = new TextureButton
            {
                TextureNormal = new AtlasTexture { Atlas = supplyIcons, Region = new Rect2(i * 54, 0, 54, 54), FilterClip = true },
                TextureFilter = TextureFilterEnum.Linear,
                IgnoreTextureSize = true,
                StretchMode = TextureButton.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
                FocusMode = FocusModeEnum.None,
                MouseDefaultCursorShape = CursorShape.PointingHand
            };
            icon.Pressed += () => OnSupplyClicked?.Invoke(icon, name);
            supplyRow.AddChild(icon);
        }
    }

    private void AddBadge(string icon, bool right)
    {
        var mark = new TextureRect {
            Texture = GD.Load<Texture2D>($"res://Assets/Images/UI/Explore/Strategy/Cards/{icon}.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore
        };
        content.AddChild(mark);
        mark.SetAnchorsPreset(right ? LayoutPreset.TopRight : LayoutPreset.TopLeft);
        mark.Size = new Vector2(76, 86);
        mark.OffsetLeft = right ? -96 : 20;
        mark.OffsetRight = right ? -20 : 96;
        mark.OffsetTop = 20;
        mark.OffsetBottom = 106;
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
        foreach (TextureButton icon in supplyRow.GetChildren())
            icon.CustomMinimumSize = new Vector2(side, side);
    }
}
