using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// 开始菜单 -> 生存天赋界面：
/// - 强健 / 速度 / 智力 三个页签
/// - 从上到下树状天赋节点（当前使用统一占位图标与占位数据，支持完整激活/回退与局外经验读写）
/// - 点击任意节点弹出矩形详情窗，右上角常驻局外经验货币栏
/// </summary>
public partial class StartMenuTalents : ColorRect
{
    public enum TalentBranch
    {
        Strong = 0,
        Speed = 1,
        Brain = 2,
    }

    private sealed record TalentNodeDef(
        string Id,
        TalentBranch Branch,
        string Description,
        int Cost,
        Vector2 Center,
        string[] Parents);

    private static readonly Vector2 NodeSize = new(118f, 118f);
    private static readonly Color CostNormalColor = new("#ffe8b6");
    private static readonly Color CostInsufficientColor = new("#ff5e5e");

    [Export] private Texture2D placeholderTalentIcon;

    private readonly Dictionary<TalentBranch, TalentNodeDef[]> branchTrees = new();
    private readonly Dictionary<string, Button> activeNodeButtons = new();
    private readonly Button[] tabButtons = new Button[3];

    private HashSet<string> activatedIds = new(StringComparer.Ordinal);
    private TalentBranch currentBranch = TalentBranch.Strong;
    private TalentNodeDef selectedNode;
    private long balance;

    private Label balanceLabel;
    private Control treeCanvas;
    private ScrollContainer treeScroll;
    private ColorRect detailOverlay;
    private PanelContainer detailCard;
    private TextureRect detailIcon;
    private Control activatedRibbon;
    private Label detailDesc;
    private Label detailCondition;
    private Label detailCost;
    private Button detailActionBtn;
    private Label detailCloseHint;
    private Tween closeHintTween;

    private StyleBoxFlat tabSelectedStyle;
    private StyleBoxFlat tabNormalStyle;
    private StyleBoxFlat tabHoverStyle;
    private StyleBoxFlat nodeActivatedStyle;
    private StyleBoxFlat nodeUnlockableStyle;
    private StyleBoxFlat nodeLockedStyle;
    private StyleBoxFlat nodeHoverStyle;
    private StyleBoxFlat activateNormalStyle;
    private StyleBoxFlat activateHoverStyle;
    private StyleBoxFlat activatePressedStyle;
    private StyleBoxFlat refundNormalStyle;
    private StyleBoxFlat refundHoverStyle;
    private StyleBoxFlat refundPressedStyle;
    private StyleBoxFlat actionDisabledStyle;

    public override void _Ready()
    {
        BuildStyles();
        BuildPlaceholderTrees();

        balanceLabel = GetNode<Label>("%Balance");
        treeScroll = GetNode<ScrollContainer>("%TreeScroll");
        treeCanvas = GetNode<Control>("%TreeCanvas");
        treeCanvas.Draw += DrawTreeConnectors;

        tabButtons[(int)TalentBranch.Strong] = GetNode<Button>("%StrongTab");
        tabButtons[(int)TalentBranch.Speed] = GetNode<Button>("%SpeedTab");
        tabButtons[(int)TalentBranch.Brain] = GetNode<Button>("%BrainTab");

        for (int i = 0; i < tabButtons.Length; i++)
        {
            TalentBranch branch = (TalentBranch)i;
            tabButtons[i].Pressed += () => SelectBranch(branch);
        }

        GetNode<Button>("%CloseBtn").Pressed += Hide;
        GetNode<Button>("%BackBtn").Pressed += Hide;

        detailOverlay = GetNode<ColorRect>("%DetailOverlay");
        detailCard = GetNode<PanelContainer>("%DetailCard");
        detailIcon = GetNode<TextureRect>("%DetailIcon");
        activatedRibbon = GetNode<Control>("%ActivatedRibbon");
        detailDesc = GetNode<Label>("%DetailDesc");
        detailCondition = GetNode<Label>("%DetailCondition");
        detailCost = GetNode<Label>("%DetailCost");
        detailActionBtn = GetNode<Button>("%DetailActionBtn");
        detailCloseHint = GetNode<Label>("%DetailCloseHint");

        detailOverlay.GuiInput += OnDetailOverlayInput;
        detailActionBtn.Pressed += OnDetailActionPressed;

        GlobalExperienceProfile.BalanceChanged += OnGlobalBalanceChanged;
        VisibilityChanged += OnVisibilityChanged;

        RefreshFromProfile();
        SelectBranch(TalentBranch.Strong);
    }

    public override void _ExitTree()
    {
        GlobalExperienceProfile.BalanceChanged -= OnGlobalBalanceChanged;
    }

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree())
        {
            CloseDetail();
            RefreshFromProfile();
            RebuildBranchTree();
        }
        else
        {
            CloseDetail();
        }
    }

    private void OnGlobalBalanceChanged(long nextBalance)
    {
        balance = nextBalance;
        UpdateBalanceText();
        if (selectedNode != null && detailOverlay.Visible)
            RefreshDetailPopup();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || !@event.IsActionPressed("ui_cancel"))
            return;

        GetViewport().SetInputAsHandled();
        if (detailOverlay.Visible)
            CloseDetail();
        else
            Hide();
    }

    private void BuildPlaceholderTrees()
    {
        branchTrees[TalentBranch.Strong] = CreatePlaceholderBranch(TalentBranch.Strong, "strong", "强健");
        branchTrees[TalentBranch.Speed] = CreatePlaceholderBranch(TalentBranch.Speed, "speed", "速度");
        branchTrees[TalentBranch.Brain] = CreatePlaceholderBranch(TalentBranch.Brain, "brain", "智力");
    }

    private static TalentNodeDef[] CreatePlaceholderBranch(TalentBranch branch, string prefix, string statName)
    {
        // 从上到下的 4 层树状占位结构（后续可直接替换为配置表驱动）
        return
        [
            new($"{prefix}_1", branch, $"{statName}+1", 100, new Vector2(410f, 110f), []),
            new($"{prefix}_2", branch, $"{statName}+1", 200, new Vector2(220f, 340f), [$"{prefix}_1"]),
            new($"{prefix}_3", branch, $"{statName}+1", 200, new Vector2(600f, 340f), [$"{prefix}_1"]),
            new($"{prefix}_4", branch, $"{statName}+1", 300, new Vector2(145f, 590f), [$"{prefix}_2"]),
            new($"{prefix}_5", branch, $"{statName}+1", 350, new Vector2(410f, 590f), [$"{prefix}_2", $"{prefix}_3"]),
            new($"{prefix}_6", branch, $"{statName}+1", 300, new Vector2(675f, 590f), [$"{prefix}_3"]),
            new($"{prefix}_7", branch, $"{statName}+2", 500, new Vector2(410f, 860f), [$"{prefix}_4", $"{prefix}_5", $"{prefix}_6"]),
        ];
    }

    private void BuildStyles()
    {
        tabSelectedStyle = MakeBox(new Color(0.36f, 0.22f, 0.19f, 1f), new Color(0.95f, 0.71f, 0.40f, 1f), 3, 12);
        tabSelectedStyle.ContentMarginLeft = 22;
        tabSelectedStyle.ContentMarginRight = 22;

        tabNormalStyle = MakeBox(new Color(0.13f, 0.085f, 0.102f, 0.96f), new Color(0.46f, 0.32f, 0.25f, 0.85f), 2, 12);
        tabNormalStyle.ContentMarginLeft = 22;
        tabNormalStyle.ContentMarginRight = 22;

        tabHoverStyle = MakeBox(new Color(0.24f, 0.15f, 0.16f, 0.98f), new Color(0.82f, 0.58f, 0.36f, 0.95f), 2, 12);
        tabHoverStyle.ContentMarginLeft = 22;
        tabHoverStyle.ContentMarginRight = 22;

        nodeActivatedStyle = MakeBox(new Color(0.25f, 0.17f, 0.13f, 1f), new Color(0.98f, 0.78f, 0.38f, 1f), 4, 14);
        nodeUnlockableStyle = MakeBox(new Color(0.18f, 0.12f, 0.14f, 1f), new Color(0.76f, 0.53f, 0.34f, 0.96f), 3, 14);
        nodeLockedStyle = MakeBox(new Color(0.11f, 0.08f, 0.095f, 0.95f), new Color(0.34f, 0.26f, 0.28f, 0.85f), 2, 14);
        nodeHoverStyle = MakeBox(new Color(0.30f, 0.20f, 0.18f, 1f), new Color(1.0f, 0.86f, 0.55f, 1f), 4, 14);

        // 详情弹窗专用清爽细边框按钮（不再复用主界面宽按钮 9-patch，避免缩小时四角转角过重）
        activateNormalStyle = MakeActionBox(new Color(0.47f, 0.28f, 0.14f, 1f), new Color(0.95f, 0.73f, 0.40f, 1f), 3, 12);
        activateHoverStyle = MakeActionBox(new Color(0.58f, 0.35f, 0.18f, 1f), new Color(1.0f, 0.84f, 0.54f, 1f), 3, 12);
        activatePressedStyle = MakeActionBox(new Color(0.36f, 0.21f, 0.10f, 1f), new Color(0.86f, 0.62f, 0.32f, 1f), 3, 12);

        refundNormalStyle = MakeActionBox(new Color(0.25f, 0.16f, 0.19f, 1f), new Color(0.76f, 0.54f, 0.38f, 0.95f), 2, 12);
        refundHoverStyle = MakeActionBox(new Color(0.34f, 0.21f, 0.24f, 1f), new Color(0.92f, 0.69f, 0.48f, 1f), 2, 12);
        refundPressedStyle = MakeActionBox(new Color(0.19f, 0.12f, 0.15f, 1f), new Color(0.68f, 0.46f, 0.32f, 0.95f), 2, 12);

        actionDisabledStyle = MakeActionBox(new Color(0.15f, 0.11f, 0.13f, 0.92f), new Color(0.36f, 0.29f, 0.31f, 0.85f), 2, 12);
    }

    private static StyleBoxFlat MakeActionBox(Color bg, Color border, int borderWidth, int radius)
    {
        var style = MakeBox(bg, border, borderWidth, radius);
        style.ShadowColor = new Color(0.03f, 0.015f, 0.03f, 0.45f);
        style.ShadowSize = 6;
        style.ShadowOffset = new Vector2(0, 3);
        return style;
    }

    private static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth, int radius)
    {
        var style = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusBottomLeft = radius,
        };
        style.SetBorderWidthAll(borderWidth);
        return style;
    }

    private void RefreshFromProfile()
    {
        balance = GlobalExperienceProfile.GetBalance();
        activatedIds = GlobalExperienceProfile.GetActivatedTalents();
        UpdateBalanceText();
    }

    private void UpdateBalanceText()
    {
        balanceLabel.Text = balance.ToString("N0", CultureInfo.InvariantCulture);
        balanceLabel.AddThemeFontSizeOverride("font_size", Math.Min(38, Math.Max(22, 268 / Math.Max(1, balanceLabel.Text.Length))));
    }

    private void SelectBranch(TalentBranch branch)
    {
        currentBranch = branch;
        CloseDetail();
        UpdateTabStyles();
        RebuildBranchTree();
        treeScroll.ScrollVertical = 0;
    }

    private void UpdateTabStyles()
    {
        for (int i = 0; i < tabButtons.Length; i++)
        {
            bool selected = i == (int)currentBranch;
            var btn = tabButtons[i];
            btn.AddThemeStyleboxOverride("normal", selected ? tabSelectedStyle : tabNormalStyle);
            btn.AddThemeStyleboxOverride("hover", selected ? tabSelectedStyle : tabHoverStyle);
            btn.AddThemeStyleboxOverride("pressed", tabSelectedStyle);
            btn.AddThemeColorOverride("font_color", selected ? new Color("#fff4dd") : new Color("#b89d86"));
            btn.AddThemeColorOverride("font_hover_color", new Color("#fff6e4"));
        }
    }

    private void RebuildBranchTree()
    {
        foreach (Node child in treeCanvas.GetChildren())
        {
            treeCanvas.RemoveChild(child);
            child.QueueFree();
        }
        activeNodeButtons.Clear();

        var nodes = branchTrees[currentBranch];
        foreach (var def in nodes)
        {
            var btn = CreateTreeNodeButton(def);
            treeCanvas.AddChild(btn);
            activeNodeButtons[def.Id] = btn;
        }
        RefreshNodeVisuals();
    }

    private Button CreateTreeNodeButton(TalentNodeDef def)
    {
        var btn = new Button
        {
            Name = $"Node_{def.Id}",
            Position = def.Center - NodeSize * 0.5f,
            Size = NodeSize,
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };

        var icon = new TextureRect
        {
            Name = "Icon",
            Texture = placeholderTalentIcon,
            TextureFilter = TextureFilterEnum.Nearest,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        icon.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        icon.OffsetLeft = 18;
        icon.OffsetTop = 16;
        icon.OffsetRight = -18;
        icon.OffsetBottom = -22;
        btn.AddChild(icon);

        var activeTag = new Panel
        {
            Name = "ActiveTag",
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        activeTag.SetAnchorsPreset(LayoutPreset.BottomWide);
        activeTag.OffsetLeft = 4;
        activeTag.OffsetRight = -4;
        activeTag.OffsetTop = -30;
        activeTag.OffsetBottom = -4;
        var tagStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.36f, 0.22f, 0.94f),
            BorderColor = new Color(0.56f, 0.92f, 0.65f, 0.85f),
            BorderWidthTop = 2,
            CornerRadiusBottomLeft = 10,
            CornerRadiusBottomRight = 10,
        };
        activeTag.AddThemeStyleboxOverride("panel", tagStyle);

        var tagLabel = new Label
        {
            Text = "已激活",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        tagLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        tagLabel.AddThemeFontSizeOverride("font_size", 19);
        tagLabel.AddThemeColorOverride("font_color", new Color("#ecfff0"));
        activeTag.AddChild(tagLabel);
        btn.AddChild(activeTag);

        btn.Pressed += () => OpenDetail(def);
        return btn;
    }

    private bool IsActivated(TalentNodeDef def) => activatedIds.Contains(def.Id);

    private bool ArePrerequisitesMet(TalentNodeDef def)
    {
        if (def.Parents.Length == 0)
            return true;
        // 多前置汇合节点：任一前置已激活即可解锁本节点
        return def.Parents.Any(parentId => activatedIds.Contains(parentId));
    }

    private bool CanRefund(TalentNodeDef def)
    {
        if (!IsActivated(def))
            return false;

        // 若存在已激活的子节点，在去掉当前节点后将失去全部已激活前置，则需先回退子节点
        var nodes = branchTrees[def.Branch];
        foreach (var other in nodes)
        {
            if (!IsActivated(other) || other.Parents.Length == 0 || !other.Parents.Contains(def.Id))
                continue;
            bool hasAnotherActiveParent = other.Parents.Any(p => p != def.Id && activatedIds.Contains(p));
            if (!hasAnotherActiveParent)
                return false;
        }
        return true;
    }

    private void RefreshNodeVisuals()
    {
        var nodes = branchTrees[currentBranch];
        foreach (var def in nodes)
        {
            if (!activeNodeButtons.TryGetValue(def.Id, out var btn))
                continue;

            bool active = IsActivated(def);
            bool unlocked = active || ArePrerequisitesMet(def);

            StyleBoxFlat normalStyle = active
                ? nodeActivatedStyle
                : unlocked ? nodeUnlockableStyle : nodeLockedStyle;
            btn.AddThemeStyleboxOverride("normal", normalStyle);
            btn.AddThemeStyleboxOverride("hover", nodeHoverStyle);
            btn.AddThemeStyleboxOverride("pressed", nodeHoverStyle);

            var icon = btn.GetNode<TextureRect>("Icon");
            icon.Modulate = active
                ? Colors.White
                : unlocked ? new Color(0.95f, 0.90f, 0.84f, 1f) : new Color(0.46f, 0.42f, 0.44f, 0.80f);

            btn.GetNode<Control>("ActiveTag").Visible = active;
        }
        treeCanvas.QueueRedraw();
    }

    private void DrawTreeConnectors()
    {
        if (!branchTrees.TryGetValue(currentBranch, out var nodes))
            return;

        var lookup = nodes.ToDictionary(n => n.Id);
        foreach (var child in nodes)
        {
            foreach (string parentId in child.Parents)
            {
                if (!lookup.TryGetValue(parentId, out var parent))
                    continue;

                bool parentActive = IsActivated(parent);
                bool childActive = IsActivated(child);

                Color lineColor = parentActive && childActive
                    ? new Color("#f5be63")
                    : parentActive ? new Color("#b8824b") : new Color("#4c3a40");
                float lineWidth = parentActive && childActive ? 5.0f : (parentActive ? 4.0f : 3.5f);

                Vector2 start = parent.Center + new Vector2(0f, NodeSize.Y * 0.5f - 2f);
                Vector2 end = child.Center - new Vector2(0f, NodeSize.Y * 0.5f - 2f);
                float midY = (start.Y + end.Y) * 0.5f;

                Vector2[] elbow =
                [
                    start,
                    new Vector2(start.X, midY),
                    new Vector2(end.X, midY),
                    end,
                ];
                treeCanvas.DrawPolyline(elbow, lineColor, lineWidth, true);
            }
        }
    }

    private void OpenDetail(TalentNodeDef def)
    {
        selectedNode = def;
        RefreshDetailPopup();
        detailOverlay.Show();
        StartCloseHintBreath();
    }

    private void CloseDetail()
    {
        selectedNode = null;
        closeHintTween?.Kill();
        closeHintTween = null;
        if (detailOverlay != null)
            detailOverlay.Hide();
    }

    private void StartCloseHintBreath()
    {
        if (detailCloseHint == null)
            return;
        closeHintTween?.Kill();
        detailCloseHint.Modulate = new Color(1f, 1f, 1f, 0.35f);
        closeHintTween = CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        closeHintTween.TweenProperty(detailCloseHint, "modulate:a", 0.95f, 0.95);
        closeHintTween.TweenProperty(detailCloseHint, "modulate:a", 0.28f, 0.95);
    }

    private void RefreshDetailPopup()
    {
        if (selectedNode == null)
            return;

        bool active = IsActivated(selectedNode);
        bool prereqMet = ArePrerequisitesMet(selectedNode);
        bool enoughExp = balance >= selectedNode.Cost;

        detailIcon.Texture = placeholderTalentIcon;
        activatedRibbon.Visible = active;
        detailDesc.Text = selectedNode.Description;
        detailCost.Text = selectedNode.Cost.ToString(CultureInfo.InvariantCulture);

        // 消耗经验不足且未激活时显示红色
        detailCost.AddThemeColorOverride("font_color", !active && !enoughExp ? CostInsufficientColor : CostNormalColor);

        if (active)
        {
            bool refundable = CanRefund(selectedNode);
            detailActionBtn.Text = "回退";
            detailActionBtn.Disabled = !refundable;
            ApplyDetailActionStyle(isRefund: true);
            detailCondition.Visible = !refundable;
            detailCondition.Text = "请先回退已激活的下级天赋";
        }
        else
        {
            detailActionBtn.Text = "激活";
            detailActionBtn.Disabled = !prereqMet || !enoughExp;
            ApplyDetailActionStyle(isRefund: false);
            if (!prereqMet)
            {
                detailCondition.Visible = true;
                detailCondition.Text = "需先激活前置天赋";
            }
            else if (!enoughExp)
            {
                detailCondition.Visible = true;
                detailCondition.Text = "经验不足";
            }
            else
            {
                detailCondition.Visible = false;
            }
        }
    }

    private void ApplyDetailActionStyle(bool isRefund)
    {
        detailActionBtn.AddThemeStyleboxOverride("normal", isRefund ? refundNormalStyle : activateNormalStyle);
        detailActionBtn.AddThemeStyleboxOverride("hover", isRefund ? refundHoverStyle : activateHoverStyle);
        detailActionBtn.AddThemeStyleboxOverride("pressed", isRefund ? refundPressedStyle : activatePressedStyle);
        detailActionBtn.AddThemeStyleboxOverride("disabled", actionDisabledStyle);
        detailActionBtn.AddThemeColorOverride("font_color", isRefund ? new Color("#f5dfca") : new Color("#fff6e3"));
        detailActionBtn.AddThemeColorOverride("font_hover_color", new Color("#fff9ec"));
        detailActionBtn.AddThemeColorOverride("font_pressed_color", new Color("#efd2a8"));
        detailActionBtn.AddThemeColorOverride("font_disabled_color", new Color("#7f7074"));
    }

    private void OnDetailActionPressed()
    {
        if (selectedNode == null)
            return;

        if (IsActivated(selectedNode))
        {
            if (!CanRefund(selectedNode))
                return;
            if (GlobalExperienceProfile.TryRefundTalent(selectedNode.Id, selectedNode.Cost, out long next))
            {
                balance = next;
                activatedIds.Remove(selectedNode.Id);
                UpdateBalanceText();
                RefreshNodeVisuals();
                RefreshDetailPopup();
            }
        }
        else
        {
            if (!ArePrerequisitesMet(selectedNode) || balance < selectedNode.Cost)
                return;
            if (GlobalExperienceProfile.TryActivateTalent(selectedNode.Id, selectedNode.Cost, out long next))
            {
                balance = next;
                activatedIds.Add(selectedNode.Id);
                UpdateBalanceText();
                RefreshNodeVisuals();
                RefreshDetailPopup();
            }
        }
    }

    private void OnDetailOverlayInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse)
        {
            if (!detailCard.GetGlobalRect().HasPoint(mouse.GlobalPosition))
            {
                CloseDetail();
                AcceptEvent();
            }
        }
    }
}
