using Godot;
using MyProject;
using System;
using System.Linq;

public partial class BattleStatusDisplay : Control
{
    private const string BattleArt = "res://Assets/Images/UI/Battle/";
    private const string DetailsScene = "res://UI/Battle/Components/BattleBuffDetails.tscn";
    private const int TalentIndex = 4;
    private const float DetailsGap = 8;
    private const float ScreenMargin = 16;
    private static readonly (EquipmentSlot Slot, string Glyph)[] EquipmentIcons =
    {
        (EquipmentSlot.Weapon, BattleArt + "battle_buff_knife.png"),
        (EquipmentSlot.Armor, BattleArt + "battle_buff_shirt.png"),
        (EquipmentSlot.Helmet, BattleArt + "battle_buff_helmet.png"),
        (EquipmentSlot.Accessory, BattleArt + "battle_buff_ring.png"),
    };

    private sealed record Buff(string Title, string[] Paragraphs);
    private readonly TextureButton[] buttons = new TextureButton[TalentIndex + 1];
    private readonly Buff[] buffs = new Buff[TalentIndex + 1];
    private HBoxContainer playerRow;
    private Control enemyDivider;
    private Control enemyPreview;
    private Control stagger;
    private Control speed;
    private Control details;
    private ScrollContainer scroll;
    private Label title;
    private VBoxContainer paragraphs;
    private int selected = -1;

    public override void _Ready()
    {
        playerRow = GetNode<HBoxContainer>("PlayerStatuses");
        stagger = GetNode<Control>("EnemyStatuses/Stagger");
        enemyDivider = GetNode<Control>("EnemyDivider");
        enemyPreview = GetNode<Control>("EnemyActionPreview");
        speed = playerRow.GetNode<Control>("Speed");
        var frame = GD.Load<Texture2D>(BattleArt + "battle_status_positive.png");
        for (int i = 0; i < EquipmentIcons.Length; i++)
            AddButton(i, EquipmentIcons[i].Slot.ToString(), EquipmentIcons[i].Glyph, frame);
        AddButton(TalentIndex, "Talent", BattleArt + "battle_buff_talent.png", frame);
    }

    internal void Refresh(BattleEncounter encounter)
    {
        SetBadge(stagger, encounter.StaggerStacks, $"失衡 {encounter.StaggerStacks}");
        SetBadge(speed, encounter.PlayerSpeedBonus, $"速度 +{encounter.PlayerSpeedBonus}");
        enemyDivider.Visible = stagger.Visible || enemyPreview.Visible;

        Buff previous = selected >= 0 ? buffs[selected] : null;
        for (int i = 0; i < EquipmentIcons.Length; i++)
        {
            var gear = encounter.GetEquipment(EquipmentIcons[i].Slot);
            buffs[i] = HasEffect(gear) ? new Buff(gear.Name, [EffectText(gear.EffectDes)]) : null;
        }

        var talents = encounter.BattleTalents;
        buffs[TalentIndex] = talents.Count == 0 ? null :
            new Buff("战斗天赋", talents.Select(talent => $"{talent.Name}：{EffectText(talent.Effect)}").ToArray());
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].Visible = buffs[i] != null;

        if (selected < 0)
            return;
        if (buffs[selected] == null)
        {
            CloseDetails();
            return;
        }
        var active = buffs[selected];
        if (previous == null || active.Title != previous.Title || !active.Paragraphs.SequenceEqual(previous.Paragraphs))
            UpdateDetails();
        CallDeferred(nameof(PositionDetails));
    }

    private void AddButton(int index, string name, string glyphPath, Texture2D frame)
    {
        var button = new TextureButton
        {
            Name = name,
            CustomMinimumSize = new Vector2(56, 56),
            TextureNormal = frame,
            IgnoreTextureSize = true,
            StretchMode = TextureButton.StretchModeEnum.Scale,
            MouseDefaultCursorShape = CursorShape.PointingHand,
            FocusMode = FocusModeEnum.None,
            Visible = false,
        };
        var glyph = new TextureRect
        {
            Texture = GD.Load<Texture2D>(glyphPath),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Nearest,
        };
        const float margin = 12;
        glyph.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        glyph.OffsetLeft = glyph.OffsetTop = margin;
        glyph.OffsetRight = glyph.OffsetBottom = -margin;
        button.AddChild(glyph);
        button.Pressed += () => OpenDetails(index);
        playerRow.AddChild(button);
        playerRow.MoveChild(button, index);
        buttons[index] = button;
    }

    private void OpenDetails(int index)
    {
        if (buffs[index] == null)
            return;
        if (selected == index)
        {
            CloseDetails();
            return;
        }
        if (details == null)
        {
            details = GD.Load<PackedScene>(DetailsScene).Instantiate<Control>();
            title = details.GetNode<Label>("Title");
            scroll = details.GetNode<ScrollContainer>("Scroll");
            paragraphs = scroll.GetNode<VBoxContainer>("Paragraphs");
            // 作为战斗舞台的最后一层，保证说明框盖住下方的攻击按钮并优先接收输入。
            GetParent<Control>().AddChild(details);
        }
        selected = index;
        UpdateDetails();
        details.Show();
    }

    private void UpdateDetails()
    {
        var buff = buffs[selected];
        title.Text = buff.Title;
        foreach (var child in paragraphs.GetChildren())
        {
            paragraphs.RemoveChild(child);
            child.QueueFree();
        }
        foreach (string text in buff.Paragraphs)
        {
            paragraphs.AddChild(new Label
            {
                Text = text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        scroll.ScrollVertical = 0;
        PositionDetails();
    }

    private void PositionDetails()
    {
        if (selected < 0)
            return;

        var stage = GetParent<Control>();
        var button = buttons[selected];
        Vector2 buttonOrigin = stage.GetGlobalTransformWithCanvas().AffineInverse() * button.GetGlobalTransformWithCanvas().Origin;
        float top = buttonOrigin.Y + button.Size.Y + DetailsGap;
        float scrollbarWidth = scroll.GetVScrollBar().GetCombinedMinimumSize().X;
        float contentWidth = scroll.Size.X - scrollbarWidth;
        int count = paragraphs.GetChildCount();
        float contentHeight = (count - 1) * paragraphs.GetThemeConstant("separation");
        float minimumHeight = 0;
        foreach (Label paragraph in paragraphs.GetChildren())
        {
            paragraph.Size = new Vector2(contentWidth, paragraph.Size.Y);
            int lines = Math.Max(1, paragraph.GetLineCount());
            int lineHeight = paragraph.GetLineHeight();
            int lineSpacing = paragraph.GetThemeConstant("line_spacing");
            contentHeight += lines * lineHeight + (lines - 1) * lineSpacing;
            minimumHeight = Math.Max(minimumHeight, 3 * lineHeight + 2 * lineSpacing);
        }
        contentHeight = Math.Max(minimumHeight, contentHeight);
        float wantedHeight = scroll.OffsetTop + contentHeight - scroll.OffsetBottom;
        float availableHeight = stage.Size.Y - top - ScreenMargin;
        details.Size = new Vector2(details.Size.X, Math.Min(wantedHeight, availableHeight));
        float centeredX = buttonOrigin.X + (button.Size.X - details.Size.X) / 2;
        details.Position = new Vector2(UIManager.ClampDetailX(centeredX, details.Size.X, stage.Size.X, ScreenMargin), top);
    }

    internal bool CloseDetails()
    {
        if (selected < 0)
            return false;
        selected = -1;
        details.Hide();
        return true;
    }

    public override void _Input(InputEvent input)
    {
        if (selected < 0)
            return;
        Vector2? point = input switch
        {
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse => mouse.Position,
            InputEventScreenTouch { Pressed: true } touch => touch.Position,
            _ => null,
        };
        if (point.HasValue && !ContainsPoint(details, point.Value) && !ContainsPoint(buttons[selected], point.Value))
            CloseDetails();
    }

    private static bool ContainsPoint(Control control, Vector2 point) =>
        new Rect2(Vector2.Zero, control.Size).HasPoint(control.GetGlobalTransformWithCanvas().AffineInverse() * point);

    private static bool HasEffect(Equip gear) => gear != null &&
        (!string.IsNullOrWhiteSpace(gear.EffectDes) || gear.EffectType > 0 ||
         gear.HasState > 0 && gear.StateID > 0 || gear.BattleType?.Any(effect => effect > 0) == true);

    private static string EffectText(string text) => string.IsNullOrWhiteSpace(text) ? "暂无效果说明" : text;

    private static void SetBadge(Control badge, int amount, string text)
    {
        badge.Visible = amount > 0;
        badge.GetNode<Label>("Text").Text = text;
    }
}
