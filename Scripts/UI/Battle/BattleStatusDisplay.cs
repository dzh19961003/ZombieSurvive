using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class BattleStatusDisplay : Control
{
    private const string BattleArt = "res://Assets/Images/UI/Battle/";
    private const string DetailsScene = "res://UI/Battle/Components/BattleBuffDetails.tscn";
    private const string StackBadgeScene = "res://UI/Battle/Components/BattleStackBadge.tscn";
    private const string BleedBadgeScene = "res://UI/Battle/Components/BattleBleedBadge.tscn";
    private const string TinnitusGlyph = "res://Assets/Images/UI/Explore/Strategy/Refined/icon_noise.png";
    private const int TinnitusStatusId = 106;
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

    private sealed record Buff(string Title, string[] Paragraphs, int? TurnsRemaining = null);
    private readonly BaseButton[] playerButtons = new BaseButton[TalentIndex + 1];
    private readonly Dictionary<BattleEncounter.EnemyEffect, BaseButton> enemyButtons = new();
    private readonly Dictionary<BaseButton, Buff> buffs = new();
    private readonly Dictionary<BattleStatus, BaseButton> playerStatusButtons = new();
    private HBoxContainer playerRow;
    private HBoxContainer enemyRow;
    private Label noEnemyStatus;
    private Label noEnemyAction;
    private Label noPlayerStatus;
    private Control actionBar;
    private Control enemyPreview;
    private BaseButton enemyAttack;
    private BaseButton enemyExtraAction;
    private Texture2D fallbackActionGlyph;
    private BaseButton stagger;
    private BaseButton bleed;
    private (BattlePart Part, BaseButton Badge)[] brokenLimbBadges;
    private Control details;
    private ScrollContainer scroll;
    private Label title;
    private Label remainingTurns;
    private VBoxContainer paragraphs;
    private BaseButton selected;

    public override void _Ready()
    {
        playerRow = GetNode<HBoxContainer>("PlayerStatuses");
        enemyRow = GetNode<HBoxContainer>("EnemyStatuses");
        stagger = enemyRow.GetNode<BaseButton>("Stagger");
        bleed = enemyRow.GetNode<BaseButton>("Bleed");
        brokenLimbBadges =
        [
            (BattlePart.Arm, enemyRow.GetNode<BaseButton>("BrokenArms")),
            (BattlePart.Body, enemyRow.GetNode<BaseButton>("BrokenBodies")),
            (BattlePart.Head, enemyRow.GetNode<BaseButton>("BrokenHeads")),
        ];
        RegisterBadge(stagger);
        RegisterBadge(bleed);
        foreach (var (part, badge) in brokenLimbBadges)
        {
            var glyph = badge.GetNode<TextureRect>("Glyph");
            glyph.Texture = GD.Load<Texture2D>($"{BattleArt}Main/part_{part.ToString().ToLowerInvariant()}.png");
            glyph.SelfModulate = new Color("#d2d8df");
            RegisterBadge(badge);
        }
        stagger.GetNode<TextureRect>("Glyph").Texture = GD.Load<Texture2D>(BattleArt + "Main/status_stagger.png");
        noEnemyStatus = GetNode<Label>("NoEnemyStatus");
        noEnemyAction = GetNode<Label>("NoEnemyAction");
        noPlayerStatus = GetNode<Label>("NoPlayerStatus");
        actionBar = GetNode<Control>("ActionBar");
        actionBar.Draw += DrawActionBar;
        enemyPreview = GetNode<Control>("EnemyActionPreview");
        enemyAttack = enemyPreview.GetNode<BaseButton>("BasicAttack");
        enemyExtraAction = enemyPreview.GetNode<BaseButton>("ExtraAction");
        fallbackActionGlyph = enemyAttack.GetNode<TextureRect>("Glyph").Texture;
        RegisterBadge(enemyAttack);
        RegisterBadge(enemyExtraAction);
        var frame = GD.Load<Texture2D>(BattleArt + "battle_status_positive.png");
        for (int i = 0; i < EquipmentIcons.Length; i++)
            playerButtons[i] = AddButton(playerRow, EquipmentIcons[i].Slot.ToString(), EquipmentIcons[i].Glyph, frame);
        playerButtons[TalentIndex] = AddButton(playerRow, "Talent", BattleArt + "battle_buff_talent.png", frame);
        var placeholder = GD.Load<PackedScene>(StackBadgeScene);
        foreach (var effect in Enum.GetValues<BattleEncounter.EnemyEffect>())
        {
            var button = placeholder.Instantiate<BaseButton>();
            button.Name = effect.ToString();
            button.GetNode<TextureRect>("Glyph").Texture = GD.Load<Texture2D>(BattleArt + "Main/" + (effect switch
            {
                BattleEncounter.EnemyEffect.HeadWeightReduction => "part_head.png",
                BattleEncounter.EnemyEffect.DamagePerLivingArm => "part_arm.png",
                _ => "impact.png"
            }));
            RegisterBadge(button);
            enemyRow.AddChild(button);
            enemyButtons.Add(effect, button);
        }
    }

    internal void Refresh(BattleEncounter encounter)
    {
        SetStatus(stagger, encounter.StaggerStacks, "失衡", encounter.StaggerStatus,
            encounter.StaggerStatus?.DamageTakenPctPerStack);
        SetStatus(bleed, encounter.TotalBleedStacks, "流血", encounter.BleedStatus, encounter.BleedStatus?.TickDamagePerStack);
        foreach (var (part, badge) in brokenLimbBadges)
            SetBrokenLimbStatus(encounter, badge, part, encounter.BrokenLimbCount(part));
        foreach (var (effect, button) in enemyButtons)
        {
            if (!encounter.EnemyEffects.TryGetValue(effect, out var buff))
            {
                SetBuff(button, null);
                continue;
            }

            string description = buff.Definition.Description ?? "";
            int separator = description.IndexOf('：');
            string name = separator > 0 ? description[..separator] : "敌方效果";
            string text = description[(separator + 1)..];
            double total = effect == BattleEncounter.EnemyEffect.DamagePerLivingArm ? encounter.LivingArmDamageBonus : buff.Value;
            double? threshold = effect == BattleEncounter.EnemyEffect.Retaliation ? BattleEncounter.RetaliationThreshold : null;
            SetBuff(button, new Buff(name, [EffectText(text, buff.Value, total: total, threshold: threshold)]));
        }
        RefreshEnemyActions(encounter);
        RefreshPlayerStatuses(encounter);

        for (int i = 0; i < EquipmentIcons.Length; i++)
        {
            var gear = encounter.GetEquipment(EquipmentIcons[i].Slot);
            SetBuff(playerButtons[i], gear?.BattleType?.Any(effect => effect > 0) == true
                ? new Buff(gear.Name, [EffectText(gear.EffectDes, gear.BattleNum?.FirstOrDefault())])
                : null);
        }

        noEnemyStatus.Visible = !enemyRow.GetChildren().OfType<BaseButton>().Any(badge => badge.Visible);
        var talents = encounter.BattleTalents;
        SetBuff(playerButtons[TalentIndex], talents.Count == 0 ? null : new Buff("战斗天赋",
            talents.Select(talent => $"{talent.Name}：{EffectText(talent.Effect, talent.BattleEffectNum)}").ToArray()));
        noPlayerStatus.Visible = !playerRow.GetChildren().OfType<BaseButton>().Any(badge => badge.Visible);
    }

    internal void RegisterBadge(BaseButton button) => button.Pressed += () => OpenDetails(button);

    internal void RefreshLimbStatuses(BattleEncounter encounter, BattleEncounter.Limb limb, BaseButton bleedBadge, BaseButton brokenLimbBadge)
    {
        SetStatus(bleedBadge, limb.Alive ? limb.BleedStacks : 0, "流血", encounter.BleedStatus, encounter.BleedStatus?.TickDamagePerStack);
        // 部位卡上的「残缺」也可点开状态说明。单独预览没有状态表，仍保留标识。
        var status = encounter.GetBrokenLimbStatus(limb.Part);
        var broken = !limb.Alive && limb.MaxHp > 0 && status != null;
        SetBuff(brokenLimbBadge, broken
            ? StatusBuff(BattleDescription.StatusName(status), status, encounter.BrokenLimbPenaltyPerStack(limb.Part), 1)
            : null);
        brokenLimbBadge.Visible = !limb.Alive;
        brokenLimbBadge.MouseFilter = broken ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
    }

    private void SetBrokenLimbStatus(BattleEncounter encounter, BaseButton badge, BattlePart part, int stacks)
    {
        var status = encounter.GetBrokenLimbStatus(part);
        SetStatus(badge, stacks, BattleDescription.StatusName(status), status, encounter.BrokenLimbPenaltyPerStack(part));
    }

    private void SetStatus(BaseButton button, int amount, string name, BattleStatus status, double? value)
    {
        button.GetNode<Label>("Text").Text = amount.ToString();
        SetBuff(button, amount > 0 && status != null ? StatusBuff(name, status, value, amount) : null);
    }

    private static Buff StatusBuff(string name, BattleStatus status, double? value, int amount)
    {
        string description = string.IsNullOrWhiteSpace(status.Des) ? status.Description : status.Des;
        return new Buff(name, [EffectText(description, value, amount, value * amount)]);
    }

    private void SetBuff(BaseButton button, Buff buff)
    {
        buffs.TryGetValue(button, out var previous);
        if (buff == null)
            buffs.Remove(button);
        else
            buffs[button] = buff;
        button.Visible = buff != null;

        if (selected != button)
            return;
        if (buff == null)
        {
            CloseDetails();
            return;
        }
        if (previous == null || buff.Title != previous.Title || buff.TurnsRemaining != previous.TurnsRemaining ||
            !buff.Paragraphs.SequenceEqual(previous.Paragraphs))
            UpdateDetails(buff);
        CallDeferred(nameof(PositionDetails));
    }

    internal IEnumerable<BattleStatus> PlayerStatusOrder() =>
        playerStatusButtons.Where(entry => entry.Value.Visible)
            .OrderBy(entry => entry.Value.GetIndex()).Select(entry => entry.Key);

    internal IEnumerable<BattleStatus> EnemyStatusOrder(BattleEncounter encounter)
    {
        foreach (var badge in enemyRow.GetChildren())
            if (badge == bleed && encounter.BleedStatus != null && encounter.TotalBleedStacks > 0)
                yield return encounter.BleedStatus;
    }

    internal BattleEncounter.EnemyActionSlot[] EnemyActionOrder() =>
        enemyAttack.GetIndex() < enemyExtraAction.GetIndex()
            ? [BattleEncounter.EnemyActionSlot.BasicAttack, BattleEncounter.EnemyActionSlot.ExtraAction]
            : [BattleEncounter.EnemyActionSlot.ExtraAction, BattleEncounter.EnemyActionSlot.BasicAttack];

    private void RefreshEnemyActions(BattleEncounter encounter)
    {
        SetAction(enemyAttack, encounter.NextEnemyAttack, encounter);
        SetAction(enemyExtraAction, encounter.NextExtraAction, encounter);
        enemyPreview.Visible = enemyAttack.Visible || enemyExtraAction.Visible;
        noEnemyAction.Visible = !enemyPreview.Visible;
        actionBar?.QueueRedraw();
    }

    private void DrawActionBar()
    {
        float w = actionBar.Size.X;
        float h = actionBar.Size.Y;
        const float ch = 12f;
        bool hasAction = enemyPreview.Visible;

        Vector2[] poly =
        [
            new(ch, 0f),
            new(w - ch, 0f),
            new(w, ch),
            new(w, h - ch),
            new(w - ch, h),
            new(ch, h),
            new(0f, h - ch),
            new(0f, ch),
        ];
        var closed = new Vector2[poly.Length + 1];
        Array.Copy(poly, closed, poly.Length);
        closed[poly.Length] = poly[0];

        Color topFill = hasAction ? new Color(0.165f, 0.098f, 0.070f, 0.96f) : new Color(0.118f, 0.082f, 0.068f, 0.94f);
        Color bottomFill = hasAction ? new Color(0.105f, 0.062f, 0.048f, 0.96f) : new Color(0.082f, 0.058f, 0.050f, 0.94f);
        var fillColors = new Color[poly.Length];
        for (int i = 0; i < poly.Length; i++)
            fillColors[i] = topFill.Lerp(bottomFill, Mathf.Clamp(poly[i].Y / h, 0f, 1f));

        // 柔和底阴影 + 切角底板渐变填充
        var shadowPoly = new Vector2[poly.Length];
        for (int i = 0; i < poly.Length; i++)
            shadowPoly[i] = poly[i] + new Vector2(0f, 3f);
        actionBar.DrawColoredPolygon(shadowPoly, new Color(0.01f, 0.02f, 0.03f, 0.50f));
        actionBar.DrawPolygon(poly, fillColors);

        // 深色外包边 + 暖橙战术主边框 + 顶部微亮高光棱线
        Color borderColor = hasAction ? new Color("#f2903e") : new Color("#8e5b36");
        actionBar.DrawPolyline(closed, new Color(0.02f, 0.04f, 0.06f, 0.90f), 5.0f, true);
        actionBar.DrawPolyline(closed, borderColor, 3.0f, true);
        actionBar.DrawPolyline(
            [new(3f, ch), new(ch, 2.5f), new(w - ch, 2.5f), new(w - 3f, ch)],
            new Color(1f, 0.78f, 0.50f, hasAction ? 0.45f : 0.18f),
            1.5f,
            true);

        // 左侧暖金预警菱形标识（◆）
        float dmX = 21f;
        float dmY = h * 0.5f;
        const float dmR = 6.5f;
        Vector2[] diamond =
        [
            new(dmX, dmY - dmR),
            new(dmX + dmR, dmY),
            new(dmX, dmY + dmR),
            new(dmX - dmR, dmY),
        ];
        Color diamondColor = hasAction ? new Color("#ffb24e") : new Color("#8a6648");
        actionBar.DrawColoredPolygon(diamond, diamondColor);
    }

    private void SetAction(BaseButton button, BattleEncounter.EnemyActionPreview? scheduled, BattleEncounter encounter)
    {
        if (scheduled is not { } preview)
        {
            SetBuff(button, null);
            return;
        }

        var definition = preview.Definition;
        var texture = button == enemyExtraAction
            ? GD.Load<Texture2D>(BattleArt + "Main/action_charge.png") : fallbackActionGlyph;
        if (!string.IsNullOrWhiteSpace(definition.Icon))
        {
            string icon = definition.Icon.Trim();
            string path = icon.StartsWith("res://", StringComparison.Ordinal) ? icon : BattleArt + icon;
            if (System.IO.Path.GetExtension(path).Length == 0)
                path += ".png";
            if (ResourceLoader.Exists(path, "Texture2D"))
                texture = GD.Load<Texture2D>(path) ?? fallbackActionGlyph;
        }

        button.GetNode<TextureRect>("Glyph").Texture = texture;
        button.GetNode<Label>("Text").Text = preview.TurnsRemaining.ToString();
        SetBuff(button, new Buff(definition.Name, [BattleDescription.Format(definition.Des, encounter.ResolveEnemyAttribute)],
            preview.TurnsRemaining));
    }

    private void RefreshPlayerStatuses(BattleEncounter encounter)
    {
        foreach (var status in encounter.PlayerStatuses.Keys)
        {
            if (playerStatusButtons.ContainsKey(status))
                continue;

            string scene = status == encounter.BleedStatus ? BleedBadgeScene : StackBadgeScene;
            var badge = GD.Load<PackedScene>(scene).Instantiate<BaseButton>();
            badge.Name = $"Status{status.ID}";
            badge.LayoutDirection = LayoutDirectionEnum.Ltr;
            if (status.ID == TinnitusStatusId)
                badge.GetNode<TextureRect>("Glyph").Texture = GD.Load<Texture2D>(TinnitusGlyph);
            RegisterBadge(badge);
            playerRow.AddChild(badge);
            playerStatusButtons.Add(status, badge);
        }

        foreach (var (status, badge) in playerStatusButtons)
            SetStatus(badge, encounter.PlayerStatuses.GetValueOrDefault(status), BattleDescription.StatusName(status), status, status.TickDamagePerStack);
    }

    private BaseButton AddButton(Container row, string name, string glyphPath, Texture2D frame)
    {
        var button = GD.Load<PackedScene>(StackBadgeScene).Instantiate<TextureButton>();
        button.Name = name;
        button.LayoutDirection = LayoutDirectionEnum.Ltr;
        button.TextureNormal = frame;
        button.GetNode<TextureRect>("Glyph").Texture = GD.Load<Texture2D>(glyphPath);
        RegisterBadge(button);
        row.AddChild(button);
        return button;
    }

    private void OpenDetails(BaseButton button)
    {
        if (!buffs.TryGetValue(button, out var buff))
            return;
        if (selected == button)
        {
            CloseDetails();
            return;
        }
        if (details == null)
        {
            details = GD.Load<PackedScene>(DetailsScene).Instantiate<Control>();
            title = details.GetNode<Label>("Title");
            remainingTurns = details.GetNode<Label>("RemainingTurns");
            scroll = details.GetNode<ScrollContainer>("Scroll");
            paragraphs = scroll.GetNode<VBoxContainer>("Paragraphs");
            // 作为战斗舞台的最后一层，保证说明框盖住下方的攻击按钮并优先接收输入。
            GetParent<Control>().AddChild(details);
        }
        selected = button;
        UpdateDetails(buff);
        details.Show();
    }

    private void UpdateDetails(Buff buff)
    {
        title.Text = buff.Title;
        remainingTurns.Visible = buff.TurnsRemaining.HasValue;
        remainingTurns.Text = remainingTurns.Visible ? $"剩余回合：{buff.TurnsRemaining}" : "";
        title.OffsetRight = remainingTurns.Visible ? -206 : -39;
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
        if (selected == null)
            return;

        var stage = GetParent<Control>();
        Transform2D buttonTransform = stage.GetGlobalTransformWithCanvas().AffineInverse() * selected.GetGlobalTransformWithCanvas();
        Vector2 buttonBottom = buttonTransform * new Vector2(selected.Size.X / 2, selected.Size.Y);
        float below = buttonBottom.Y + DetailsGap;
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
        float above = (buttonTransform * new Vector2(selected.Size.X / 2, 0)).Y - DetailsGap;
        float belowHeight = stage.Size.Y - below - ScreenMargin;
        bool openAbove = wantedHeight > belowHeight && above - ScreenMargin > belowHeight;
        float availableHeight = openAbove ? above - ScreenMargin : belowHeight;
        details.Size = new Vector2(details.Size.X, Math.Min(wantedHeight, availableHeight));
        float centeredX = buttonBottom.X - details.Size.X / 2;
        float top = openAbove ? above - details.Size.Y : below;
        details.Position = new Vector2(UIManager.ClampDetailX(centeredX, details.Size.X, stage.Size.X, ScreenMargin), top);
    }

    internal bool CloseDetails()
    {
        if (selected == null)
            return false;
        selected = null;
        details.Hide();
        return true;
    }

    public override void _Input(InputEvent input)
    {
        if (selected == null)
            return;
        Vector2? point = input switch
        {
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse => mouse.Position,
            InputEventScreenTouch { Pressed: true } touch => touch.Position,
            _ => null,
        };
        if (point.HasValue && !ContainsPoint(details, point.Value) && !ContainsPoint(selected, point.Value))
            CloseDetails();
    }

    private static bool ContainsPoint(Control control, Vector2 point) =>
        new Rect2(Vector2.Zero, control.Size).HasPoint(control.GetGlobalTransformWithCanvas().AffineInverse() * point);

    private static string EffectText(string text, double? value = null, int? stacks = null, double? total = null, double? threshold = null) =>
        BattleDescription.Format(text, key => key switch
        {
            "x" or "value" => value,
            "stacks" => stacks,
            "total" => total,
            "threshold" => threshold,
            _ => null,
        });
}
