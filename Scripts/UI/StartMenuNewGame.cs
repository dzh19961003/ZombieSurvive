using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 开始菜单 -> 新游戏初始天赋与难度选择弹窗（家具 UI 原生像素边框与深海蓝配色风格）：
/// - 展示两个来自 talent 表的随机初始天赋（采用与玩家属性界面一致的稀有度徽章风格，点击弹出 DetailsTalent 查看完整效果）
/// - 刷新规则：前 2 次免费刷新，之后转为广告刷新（左侧带广告图示），最多广告刷新 3 次且必出稀有度 >= 3 的天赋，次数耗尽后变灰不可点
/// - 难度选择：普通 / 真实（真实默认未解锁，点击弹出提示2「通关普通难度后开启」；解锁后二者互斥切换）
/// - 在点击「开始新游戏」前持久化保存当前天赋与刷新状态；确认开局后才重置刷新状态并应用天赋进入游戏
/// </summary>
public partial class StartMenuNewGame : ColorRect
{
    public const int InitialTalentCount = 2;
    public const int MaxFreeRefreshes = 2;
    public const int MaxAdRefreshes = 3;
    public const int AdGuaranteedMinRarity = 3;

    public const int DifficultyNormal = 0;
    public const int DifficultyRealistic = 1;

    private const int DefaultTalentNameSize = 32;
    private const int MinTalentNameSize = 23;

    private static readonly Texture2D SecondaryTex = GD.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/secondary.png");
    private static readonly Texture2D InsetTex = GD.Load<Texture2D>("res://Assets/Images/UI/Explore/Expedition/inset.png");
    private static readonly Texture2D TabSelectedTex = GD.Load<Texture2D>("res://Assets/Images/UI/building/warehouse/tabSelectedl.png");

    private static readonly Texture2D[] RarityEmblems =
    {
        GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_1.png"),
        GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_2.png"),
        GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_3.png"),
        GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_4.png"),
    };

    private static readonly string[] RarityLabels = { "普通特质", "罕见特质", "稀有特质", "极品特质" };

    // 复用玩家属性页面 property_theme.tres 的 4 阶稀有度配色体系
    private static readonly Color[] RarityBgColors =
    {
        new Color(0.078f, 0.196f, 0.165f, 0.98f),
        new Color(0.071f, 0.173f, 0.259f, 0.98f),
        new Color(0.145f, 0.110f, 0.235f, 0.98f),
        new Color(0.231f, 0.157f, 0.078f, 0.98f),
    };

    private static readonly Color[] RarityHoverBgColors =
    {
        new Color(0.110f, 0.262f, 0.220f, 1f),
        new Color(0.102f, 0.230f, 0.340f, 1f),
        new Color(0.198f, 0.150f, 0.312f, 1f),
        new Color(0.312f, 0.212f, 0.105f, 1f),
    };

    private static readonly Color[] RarityBorderColors =
    {
        new Color(0.306f, 0.573f, 0.439f, 0.96f),
        new Color(0.306f, 0.580f, 0.761f, 0.96f),
        new Color(0.573f, 0.439f, 0.769f, 0.96f),
        new Color(0.820f, 0.560f, 0.250f, 0.98f),
    };

    private static readonly Color[] RarityWellRims =
    {
        Color.FromHtml("#4e9270"),
        Color.FromHtml("#4e94c2"),
        Color.FromHtml("#9270c4"),
        Color.FromHtml("#cc8c3e"),
    };

    private static readonly Color[] RarityTextColors =
    {
        Color.FromHtml("#e2f7e8"),
        Color.FromHtml("#e0f1ff"),
        Color.FromHtml("#efe4ff"),
        Color.FromHtml("#ffeed0"),
    };

    private static readonly Color[] RaritySubColors =
    {
        Color.FromHtml("#8cd4a8"),
        Color.FromHtml("#8cc8ee"),
        Color.FromHtml("#c4a8f2"),
        Color.FromHtml("#f2c478"),
    };

    private sealed class TalentCardRefs
    {
        public Button Button;
        public Panel IconWell;
        public TextureRect Emblem;
        public Label NameLabel;
        public Label RarityLabel;
    }

    public event Action<int[], int> StartConfirmed;

    [Export] private Texture2D adIconTexture;

    private readonly TalentCardRefs[] talentCards = new TalentCardRefs[InitialTalentCount];
    private readonly int[] currentTalentIds = new int[InitialTalentCount];
    private readonly PopupEffect popupEffect = new();

    private int freeRefreshesUsed;
    private int adRefreshesUsed;
    private int selectedDifficulty = DifficultyNormal;
    private bool realisticUnlocked;

    private Control popupContent;
    private Button refreshBtn;
    private TextureRect adIcon;
    private Label refreshLabel;
    private Label refreshHint;
    private Button normalBtn;
    private Panel normalBar;
    private Label normalTitle;
    private Label normalSub;
    private PanelContainer normalPill;
    private Label normalBadge;
    private Button realisticBtn;
    private Panel realisticBar;
    private Label realisticTitle;
    private Label realisticSub;
    private PanelContainer realisticPill;
    private Label realisticBadge;
    private Label lockTag;
    private Label expMultiplierLabel;
    private Button startBtn;

    private StyleBoxTexture refreshFreeNormal;
    private StyleBoxTexture refreshFreeHover;
    private StyleBoxTexture refreshFreePressed;
    private StyleBoxTexture refreshAdNormal;
    private StyleBoxTexture refreshAdHover;
    private StyleBoxTexture refreshAdPressed;
    private StyleBoxTexture insetDisabledStyle;
    private StyleBoxTexture diffSelectedNormal;
    private StyleBoxTexture diffSelectedHover;
    private StyleBoxTexture diffUnselectedNormal;
    private StyleBoxTexture diffUnselectedHover;
    private StyleBoxFlat barSelectedStyle;
    private StyleBoxFlat barMutedStyle;
    private StyleBoxFlat pillSelectedStyle;
    private StyleBoxFlat pillUnselectedStyle;
    private StyleBoxFlat pillLockedStyle;

    public override void _Ready()
    {
        // 缩放居中容器，避免容器重新排版时重置内部面板的缩放。
        popupContent = GetNode<Control>("Center");
        BuildStyles();

        talentCards[0] = BuildTalentCard(GetNode<Button>("%TalentSlot0"), 0);
        talentCards[1] = BuildTalentCard(GetNode<Button>("%TalentSlot1"), 1);

        refreshBtn = GetNode<Button>("%RefreshBtn");
        adIcon = GetNode<TextureRect>("%AdIcon");
        refreshLabel = GetNode<Label>("%RefreshLabel");
        refreshHint = GetNode<Label>("%RefreshHint");
        normalBtn = GetNode<Button>("%NormalBtn");
        normalBar = GetNode<Panel>("%NormalBar");
        normalTitle = GetNode<Label>("%NormalTitle");
        normalSub = GetNode<Label>("%NormalSub");
        normalPill = GetNode<PanelContainer>("%NormalPill");
        normalBadge = GetNode<Label>("%NormalBadge");
        realisticBtn = GetNode<Button>("%RealisticBtn");
        realisticBar = GetNode<Panel>("%RealisticBar");
        realisticTitle = GetNode<Label>("%RealisticTitle");
        realisticSub = GetNode<Label>("%RealisticSub");
        realisticPill = GetNode<PanelContainer>("%RealisticPill");
        realisticBadge = GetNode<Label>("%RealisticBadge");
        lockTag = GetNode<Label>("%LockTag");
        expMultiplierLabel = GetNode<Label>("%ExpMultiplierLabel");
        startBtn = GetNode<Button>("%StartBtn");

        if (adIconTexture != null)
            adIcon.Texture = adIconTexture;

        GetNode<Button>("%CloseBtn").Pressed += Hide;
        refreshBtn.Pressed += OnRefreshPressed;
        normalBtn.Pressed += () => SelectDifficulty(DifficultyNormal);
        realisticBtn.Pressed += OnRealisticPressed;
        startBtn.Pressed += OnStartPressed;

        VisibilityChanged += OnVisibilityChanged;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsVisibleInTree() || !@event.IsActionPressed("ui_cancel"))
            return;
        GetViewport().SetInputAsHandled();
        Hide();
    }

    private void OnVisibilityChanged()
    {
        if (!IsVisibleInTree())
            return;
        SyncOrInitializeDraft();
        popupEffect.Play(popupContent);
    }

    public void SyncOrInitializeDraft()
    {
        realisticUnlocked = GlobalExperienceProfile.IsNormalDifficultyCleared();

        var draft = GlobalExperienceProfile.LoadNewGameDraft();
        var dic = ConfigManager.Instance?.talentDic;
        bool validSavedTalents = draft.Active
            && draft.TalentIds != null
            && draft.TalentIds.Length == InitialTalentCount
            && dic != null
            && draft.TalentIds.All(id => dic.ContainsKey(id))
            && draft.TalentIds.Distinct().Count() == InitialTalentCount;

        if (validSavedTalents)
        {
            for (int i = 0; i < InitialTalentCount; i++)
                currentTalentIds[i] = draft.TalentIds[i];
            freeRefreshesUsed = Mathf.Clamp(draft.FreeRefreshesUsed, 0, MaxFreeRefreshes);
            adRefreshesUsed = Mathf.Clamp(draft.AdRefreshesUsed, 0, MaxAdRefreshes);
            selectedDifficulty = realisticUnlocked && draft.SelectedDifficulty == DifficultyRealistic
                ? DifficultyRealistic
                : DifficultyNormal;
        }
        else
        {
            freeRefreshesUsed = 0;
            adRefreshesUsed = 0;
            selectedDifficulty = DifficultyNormal;
            RollTalents(guaranteeHighRarity: false, avoidCurrentPair: false);
            SaveDraft();
        }

        RefreshUI();
    }

    /// <summary>
    /// 采用与玩家属性界面 Talents.tscn 一致的横版特质徽章结构：
    /// 左侧深色稀有度徽章槽 + 右侧大号特质名与稀有度/详情提示。
    /// </summary>
    private TalentCardRefs BuildTalentCard(Button slotBtn, int slotIndex)
    {
        slotBtn.Text = "";

        var pad = new MarginContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        pad.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        pad.AddThemeConstantOverride("margin_left", 14);
        pad.AddThemeConstantOverride("margin_right", 16);
        pad.AddThemeConstantOverride("margin_top", 12);
        pad.AddThemeConstantOverride("margin_bottom", 12);
        slotBtn.AddChild(pad);

        var row = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        row.AddThemeConstantOverride("separation", 16);
        pad.AddChild(row);

        var iconWell = new Panel
        {
            CustomMinimumSize = new Vector2(82, 82),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        row.AddChild(iconWell);

        var emblem = new TextureRect
        {
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            TextureFilter = TextureFilterEnum.Linear,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        emblem.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        emblem.OffsetLeft = 14;
        emblem.OffsetTop = 14;
        emblem.OffsetRight = -14;
        emblem.OffsetBottom = -14;
        iconWell.AddChild(emblem);

        var textCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        textCol.AddThemeConstantOverride("separation", 6);
        row.AddChild(textCol);

        var nameLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        nameLabel.AddThemeFontSizeOverride("font_size", DefaultTalentNameSize);
        nameLabel.AddThemeColorOverride("font_shadow_color", new Color(0.012f, 0.047f, 0.075f, 0.85f));
        nameLabel.AddThemeConstantOverride("shadow_offset_x", 1);
        nameLabel.AddThemeConstantOverride("shadow_offset_y", 2);
        textCol.AddChild(nameLabel);

        var metaRow = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
        };
        metaRow.AddThemeConstantOverride("separation", 8);
        textCol.AddChild(metaRow);

        var rarityLabel = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        rarityLabel.AddThemeFontSizeOverride("font_size", 22);
        metaRow.AddChild(rarityLabel);

        var detailCue = new Label
        {
            Text = "详情 »",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        detailCue.AddThemeFontSizeOverride("font_size", 21);
        detailCue.AddThemeColorOverride("font_color", new Color(0.58f, 0.84f, 0.96f, 0.78f));
        metaRow.AddChild(detailCue);

        slotBtn.Pressed += () => OpenTalentDetails(slotIndex);

        return new TalentCardRefs
        {
            Button = slotBtn,
            IconWell = iconWell,
            Emblem = emblem,
            NameLabel = nameLabel,
            RarityLabel = rarityLabel,
        };
    }

    private void OpenTalentDetails(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= currentTalentIds.Length)
            return;
        int id = currentTalentIds[slotIndex];
        if (id <= 0 || UIManager.Instance == null)
            return;
        if (ConfigManager.Instance?.talentDic?.ContainsKey(id) != true)
            return;

        if (UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsTalent.tscn") is DetailsTalent details)
            details.InitialTips(id);
    }

    private void OnRefreshPressed()
    {
        if (freeRefreshesUsed < MaxFreeRefreshes)
        {
            freeRefreshesUsed++;
            RollTalents(guaranteeHighRarity: false, avoidCurrentPair: true);
            SaveDraft();
            RefreshUI();
            return;
        }

        if (adRefreshesUsed < MaxAdRefreshes)
        {
            adRefreshesUsed++;
            RollTalents(guaranteeHighRarity: true, avoidCurrentPair: true);
            SaveDraft();
            RefreshUI();
        }
    }

    private void OnRealisticPressed()
    {
        if (!realisticUnlocked)
        {
            UIManager.Instance?.ShowCommonTips2("通关普通难度后开启");
            return;
        }
        SelectDifficulty(DifficultyRealistic);
    }

    private void SelectDifficulty(int difficulty)
    {
        if (difficulty == DifficultyRealistic && !realisticUnlocked)
            return;

        selectedDifficulty = difficulty;
        SaveDraft();
        RefreshDifficultyUI();
    }

    private void OnStartPressed()
    {
        int[] chosen = currentTalentIds.ToArray();
        int difficulty = selectedDifficulty;

        // 确认开始新游戏时重置保存的刷新状态与暂存天赋
        GlobalExperienceProfile.ClearNewGameDraft();
        freeRefreshesUsed = 0;
        adRefreshesUsed = 0;
        selectedDifficulty = DifficultyNormal;

        Hide();
        StartConfirmed?.Invoke(chosen, difficulty);
    }

    private void RollTalents(bool guaranteeHighRarity, bool avoidCurrentPair)
    {
        var list = ConfigManager.Instance?.talentList;
        if (list == null || list.Count == 0)
            return;

        var previous = new HashSet<int>(currentTalentIds.Where(id => id > 0));
        var highPool = list.Where(t => t.Rarity >= AdGuaranteedMinRarity).ToList();

        int[] picked = new int[InitialTalentCount];
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (guaranteeHighRarity && highPool.Count > 0)
            {
                Talent guaranteed = highPool[GD.RandRange(0, highPool.Count - 1)];
                var remaining = list.Where(t => t.ID != guaranteed.ID).ToList();
                Talent second = remaining.Count > 0
                    ? remaining[GD.RandRange(0, remaining.Count - 1)]
                    : guaranteed;

                if (GD.Randf() < 0.5f)
                {
                    picked[0] = guaranteed.ID;
                    picked[1] = second.ID;
                }
                else
                {
                    picked[0] = second.ID;
                    picked[1] = guaranteed.ID;
                }
            }
            else
            {
                var pool = list.ToList();
                for (int i = 0; i < InitialTalentCount; i++)
                {
                    if (pool.Count == 0)
                    {
                        picked[i] = list[0].ID;
                        continue;
                    }
                    int idx = GD.RandRange(0, pool.Count - 1);
                    picked[i] = pool[idx].ID;
                    pool.RemoveAt(idx);
                }
            }

            if (!avoidCurrentPair || list.Count <= InitialTalentCount)
                break;

            var nextSet = new HashSet<int>(picked);
            if (!nextSet.SetEquals(previous))
                break;
        }

        for (int i = 0; i < InitialTalentCount; i++)
            currentTalentIds[i] = picked[i];
    }

    private void SaveDraft()
    {
        GlobalExperienceProfile.SaveNewGameDraft(currentTalentIds, freeRefreshesUsed, adRefreshesUsed, selectedDifficulty);
    }

    private void RefreshUI()
    {
        RefreshTalentCards();
        RefreshRefreshButton();
        RefreshDifficultyUI();
    }

    private void RefreshTalentCards()
    {
        var dic = ConfigManager.Instance?.talentDic;
        for (int i = 0; i < InitialTalentCount; i++)
        {
            var card = talentCards[i];
            if (dic == null || !dic.TryGetValue(currentTalentIds[i], out var talent))
            {
                card.NameLabel.Text = "暂无天赋";
                card.RarityLabel.Text = "";
                continue;
            }

            int rarity = Mathf.Clamp(talent.Rarity, 1, 4);
            int idx = rarity - 1;

            var normal = MakeCardBox(RarityBgColors[idx], RarityBorderColors[idx], 2, 12);
            var hover = MakeCardBox(RarityHoverBgColors[idx], RarityBorderColors[idx].Lightened(0.18f), 2, 12);
            card.Button.AddThemeStyleboxOverride("normal", normal);
            card.Button.AddThemeStyleboxOverride("hover", hover);
            card.Button.AddThemeStyleboxOverride("pressed", normal);

            var rim = RarityWellRims[idx];
            rim.A = 0.65f;
            var wellStyle = MakeBox(new Color(0.018f, 0.062f, 0.105f, 0.95f), rim, 2, 10);
            card.IconWell.AddThemeStyleboxOverride("panel", wellStyle);
            card.Emblem.Texture = RarityEmblems[idx];

            card.NameLabel.Text = talent.Name;
            card.NameLabel.AddThemeColorOverride("font_color", RarityTextColors[idx]);
            FitTalentName(card.NameLabel, talent.Name);

            card.RarityLabel.Text = RarityLabels[idx];
            card.RarityLabel.AddThemeColorOverride("font_color", RaritySubColors[idx]);
        }
    }

    private static void FitTalentName(Label label, string text)
    {
        var font = label.GetThemeFont("font");
        const float maxWidth = 256f;
        int fontSize = DefaultTalentNameSize;
        while (fontSize > MinTalentNameSize && font.GetStringSize(text, fontSize: fontSize).X > maxWidth)
            fontSize--;
        label.AddThemeFontSizeOverride("font_size", fontSize);
    }

    private void RefreshRefreshButton()
    {
        int freeLeft = Math.Max(0, MaxFreeRefreshes - freeRefreshesUsed);
        int adLeft = Math.Max(0, MaxAdRefreshes - adRefreshesUsed);

        if (freeLeft > 0)
        {
            refreshBtn.Disabled = false;
            refreshBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
            adIcon.Visible = false;
            refreshLabel.Text = $"刷新（{freeLeft}/{MaxFreeRefreshes}）";
            refreshLabel.AddThemeColorOverride("font_color", new Color(0.95f, 0.98f, 1.0f, 1f));
            refreshBtn.AddThemeStyleboxOverride("normal", refreshFreeNormal);
            refreshBtn.AddThemeStyleboxOverride("hover", refreshFreeHover);
            refreshBtn.AddThemeStyleboxOverride("pressed", refreshFreePressed);
            refreshBtn.AddThemeStyleboxOverride("disabled", insetDisabledStyle);

            refreshHint.Visible = false;
            refreshHint.Text = "";
        }
        else if (adLeft > 0)
        {
            refreshBtn.Disabled = false;
            refreshBtn.MouseDefaultCursorShape = CursorShape.PointingHand;
            adIcon.Visible = true;
            adIcon.Modulate = Colors.White;
            refreshLabel.Text = $"刷新（{adLeft}/{MaxAdRefreshes}）";
            refreshLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.95f, 0.84f, 1f));
            refreshBtn.AddThemeStyleboxOverride("normal", refreshAdNormal);
            refreshBtn.AddThemeStyleboxOverride("hover", refreshAdHover);
            refreshBtn.AddThemeStyleboxOverride("pressed", refreshAdPressed);
            refreshBtn.AddThemeStyleboxOverride("disabled", insetDisabledStyle);

            refreshHint.Visible = true;
            refreshHint.Text = "★ 广告刷新必出「稀有」及以上天赋";
            refreshHint.AddThemeColorOverride("font_color", new Color(1.0f, 0.82f, 0.45f, 1f));
        }
        else
        {
            refreshBtn.Disabled = true;
            refreshBtn.MouseDefaultCursorShape = CursorShape.Arrow;
            adIcon.Visible = true;
            adIcon.Modulate = new Color(0.52f, 0.60f, 0.68f, 0.72f);
            refreshLabel.Text = $"刷新（0/{MaxAdRefreshes}）";
            refreshLabel.AddThemeColorOverride("font_color", new Color(0.50f, 0.62f, 0.72f, 0.85f));
            refreshBtn.AddThemeStyleboxOverride("normal", insetDisabledStyle);
            refreshBtn.AddThemeStyleboxOverride("hover", insetDisabledStyle);
            refreshBtn.AddThemeStyleboxOverride("pressed", insetDisabledStyle);
            refreshBtn.AddThemeStyleboxOverride("disabled", insetDisabledStyle);

            refreshHint.Visible = true;
            refreshHint.Text = "本局初始天赋刷新次数已用完";
            refreshHint.AddThemeColorOverride("font_color", new Color(0.52f, 0.66f, 0.76f, 0.88f));
        }
    }

    private void RefreshDifficultyUI()
    {
        bool normalSelected = selectedDifficulty == DifficultyNormal;

        ApplyDifficultyCardStyle(normalBtn, normalBar, normalTitle, normalSub, normalPill, normalBadge,
            selected: normalSelected, locked: false, statusWhenUnselected: "点击切换");

        if (!realisticUnlocked)
        {
            // 未解锁外观呈凹陷灰态，但保持接收点击以便弹出提示2
            ApplyDifficultyCardStyle(realisticBtn, realisticBar, realisticTitle, realisticSub, realisticPill, realisticBadge,
                selected: false, locked: true, statusWhenUnselected: "");
            realisticBadge.Visible = false;
            lockTag.Visible = true;
        }
        else
        {
            ApplyDifficultyCardStyle(realisticBtn, realisticBar, realisticTitle, realisticSub, realisticPill, realisticBadge,
                selected: !normalSelected, locked: false, statusWhenUnselected: "点击切换");
            lockTag.Visible = false;
        }

        expMultiplierLabel.Text = selectedDifficulty == DifficultyRealistic ? "x1.5" : "x1";
    }

    private void ApplyDifficultyCardStyle(
        Button btn,
        Panel accentBar,
        Label title,
        Label sub,
        PanelContainer pill,
        Label statusBadge,
        bool selected,
        bool locked,
        string statusWhenUnselected)
    {
        if (locked)
        {
            btn.MouseDefaultCursorShape = CursorShape.Arrow;
            btn.AddThemeStyleboxOverride("normal", insetDisabledStyle);
            btn.AddThemeStyleboxOverride("hover", insetDisabledStyle);
            btn.AddThemeStyleboxOverride("pressed", insetDisabledStyle);
            accentBar.AddThemeStyleboxOverride("panel", barMutedStyle);
            title.AddThemeColorOverride("font_color", new Color(0.50f, 0.65f, 0.76f, 0.85f));
            sub.AddThemeColorOverride("font_color", new Color(0.42f, 0.56f, 0.66f, 0.78f));
            pill.AddThemeStyleboxOverride("panel", pillLockedStyle);
            return;
        }

        btn.MouseDefaultCursorShape = CursorShape.PointingHand;
        if (selected)
        {
            btn.AddThemeStyleboxOverride("normal", diffSelectedNormal);
            btn.AddThemeStyleboxOverride("hover", diffSelectedHover);
            btn.AddThemeStyleboxOverride("pressed", diffSelectedNormal);
            accentBar.AddThemeStyleboxOverride("panel", barSelectedStyle);
            title.AddThemeColorOverride("font_color", new Color(0.988f, 0.969f, 0.902f, 1f));
            sub.AddThemeColorOverride("font_color", new Color(0.66f, 0.84f, 0.94f, 0.95f));
            pill.AddThemeStyleboxOverride("panel", pillSelectedStyle);
            statusBadge.Text = "当前选择";
            statusBadge.AddThemeColorOverride("font_color", new Color(1.0f, 0.886f, 0.659f, 1f));
            statusBadge.Visible = true;
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", diffUnselectedNormal);
            btn.AddThemeStyleboxOverride("hover", diffUnselectedHover);
            btn.AddThemeStyleboxOverride("pressed", diffUnselectedNormal);
            accentBar.AddThemeStyleboxOverride("panel", barMutedStyle);
            title.AddThemeColorOverride("font_color", new Color(0.54f, 0.70f, 0.82f, 0.92f));
            sub.AddThemeColorOverride("font_color", new Color(0.44f, 0.59f, 0.70f, 0.82f));
            pill.AddThemeStyleboxOverride("panel", pillUnselectedStyle);
            statusBadge.Text = statusWhenUnselected;
            statusBadge.AddThemeColorOverride("font_color", new Color(0.62f, 0.86f, 0.96f, 0.92f));
            statusBadge.Visible = !string.IsNullOrEmpty(statusWhenUnselected);
        }
    }

    private void BuildStyles()
    {
        refreshFreeNormal = MakeTexBox(SecondaryTex, 32f, Colors.White);
        refreshFreeHover = MakeTexBox(SecondaryTex, 32f, new Color(1.09f, 1.09f, 1.09f, 1f));
        refreshFreePressed = MakeTexBox(SecondaryTex, 32f, new Color(0.80f, 0.83f, 0.86f, 1f));

        refreshAdNormal = MakeTexBox(TabSelectedTex, 18f, new Color(1.06f, 1.08f, 1.12f, 1f));
        refreshAdHover = MakeTexBox(TabSelectedTex, 18f, new Color(1.16f, 1.18f, 1.22f, 1f));
        refreshAdPressed = MakeTexBox(TabSelectedTex, 18f, new Color(0.88f, 0.90f, 0.94f, 1f));

        insetDisabledStyle = MakeTexBox(InsetTex, 22f, new Color(0.84f, 0.86f, 0.90f, 1f));

        diffSelectedNormal = MakeTexBox(SecondaryTex, 32f, new Color(1.06f, 1.12f, 1.16f, 1f));
        diffSelectedHover = MakeTexBox(SecondaryTex, 32f, new Color(1.14f, 1.19f, 1.24f, 1f));

        diffUnselectedNormal = MakeTexBox(InsetTex, 22f, new Color(0.95f, 1.0f, 1.04f, 1f));
        diffUnselectedHover = MakeTexBox(InsetTex, 22f, new Color(1.10f, 1.16f, 1.22f, 1f));

        barSelectedStyle = MakeBox(new Color(1.0f, 0.690196f, 0.341176f, 1f), Colors.Transparent, 0, 3);
        barMutedStyle = MakeBox(new Color(0.24f, 0.42f, 0.54f, 0.65f), Colors.Transparent, 0, 3);

        pillSelectedStyle = MakePillBox(new Color(0.055f, 0.243f, 0.365f, 0.82f), new Color(0.98f, 0.76f, 0.42f, 0.82f));
        pillUnselectedStyle = MakePillBox(new Color(0.03f, 0.14f, 0.22f, 0.72f), new Color(0.32f, 0.62f, 0.78f, 0.68f));
        pillLockedStyle = MakePillBox(new Color(0.02f, 0.08f, 0.13f, 0.72f), new Color(0.24f, 0.42f, 0.54f, 0.55f));
    }

    private static StyleBoxTexture MakeTexBox(Texture2D texture, float margin, Color modulate)
    {
        return new StyleBoxTexture
        {
            Texture = texture,
            TextureMarginLeft = margin,
            TextureMarginTop = margin,
            TextureMarginRight = margin,
            TextureMarginBottom = margin,
            ModulateColor = modulate,
        };
    }

    private static StyleBoxFlat MakePillBox(Color bg, Color border)
    {
        var style = MakeBox(bg, border, 1, 12);
        style.ContentMarginLeft = 14;
        style.ContentMarginRight = 14;
        return style;
    }

    private static StyleBoxFlat MakeCardBox(Color bg, Color border, int borderWidth, int radius)
    {
        var style = MakeBox(bg, border, borderWidth, radius);
        style.ShadowColor = new Color(0.012f, 0.047f, 0.075f, 0.72f);
        style.ShadowSize = 4;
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
}
