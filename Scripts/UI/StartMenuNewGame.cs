using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 开始菜单 -> 新游戏初始天赋与难度选择弹窗：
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

    private const int DefaultTalentNameSize = 34;
    private const int MinTalentNameSize = 24;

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
        new Color(0.306f, 0.573f, 0.439f, 0.98f),
        new Color(0.306f, 0.580f, 0.761f, 0.98f),
        new Color(0.573f, 0.439f, 0.769f, 0.98f),
        new Color(0.840f, 0.585f, 0.265f, 0.98f),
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
        Color.FromHtml("#f0c278"),
    };

    private sealed class TalentCardRefs
    {
        public Button Button;
        public Panel IconWell;
        public TextureRect Emblem;
        public Label NameLabel;
        public Label RarityLabel;
        public Label DetailCue;
    }

    public event Action<int[], int> StartConfirmed;

    [Export] private Texture2D adIconTexture;

    private readonly TalentCardRefs[] talentCards = new TalentCardRefs[InitialTalentCount];
    private readonly int[] currentTalentIds = new int[InitialTalentCount];

    private int freeRefreshesUsed;
    private int adRefreshesUsed;
    private int selectedDifficulty = DifficultyNormal;
    private bool realisticUnlocked;

    private Button refreshBtn;
    private TextureRect adIcon;
    private Label refreshLabel;
    private Label refreshHint;
    private Button normalBtn;
    private Label normalDot;
    private Label normalTitle;
    private Label normalSub;
    private Label normalBadge;
    private Button realisticBtn;
    private Label realisticDot;
    private Label realisticTitle;
    private Label realisticSub;
    private Label realisticBadge;
    private Label lockTag;
    private Label expMultiplierLabel;
    private Button startBtn;

    private StyleBoxFlat refreshFreeNormal;
    private StyleBoxFlat refreshFreeHover;
    private StyleBoxFlat refreshFreePressed;
    private StyleBoxFlat refreshAdNormal;
    private StyleBoxFlat refreshAdHover;
    private StyleBoxFlat refreshAdPressed;
    private StyleBoxFlat btnDisabledStyle;
    private StyleBoxFlat diffSelectedNormal;
    private StyleBoxFlat diffSelectedHover;
    private StyleBoxFlat diffUnselectedNormal;
    private StyleBoxFlat diffUnselectedHover;
    private StyleBoxFlat startNormalStyle;
    private StyleBoxFlat startHoverStyle;
    private StyleBoxFlat startPressedStyle;

    public override void _Ready()
    {
        BuildStyles();

        talentCards[0] = BuildTalentCard(GetNode<Button>("%TalentSlot0"), 0);
        talentCards[1] = BuildTalentCard(GetNode<Button>("%TalentSlot1"), 1);

        refreshBtn = GetNode<Button>("%RefreshBtn");
        adIcon = GetNode<TextureRect>("%AdIcon");
        refreshLabel = GetNode<Label>("%RefreshLabel");
        refreshHint = GetNode<Label>("%RefreshHint");
        normalBtn = GetNode<Button>("%NormalBtn");
        normalDot = GetNode<Label>("%NormalDot");
        normalTitle = GetNode<Label>("%NormalTitle");
        normalSub = GetNode<Label>("%NormalSub");
        normalBadge = GetNode<Label>("%NormalBadge");
        realisticBtn = GetNode<Button>("%RealisticBtn");
        realisticDot = GetNode<Label>("%RealisticDot");
        realisticTitle = GetNode<Label>("%RealisticTitle");
        realisticSub = GetNode<Label>("%RealisticSub");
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

        ApplyStartButtonStyle();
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
        pad.AddThemeConstantOverride("margin_left", 16);
        pad.AddThemeConstantOverride("margin_right", 18);
        pad.AddThemeConstantOverride("margin_top", 14);
        pad.AddThemeConstantOverride("margin_bottom", 14);
        slotBtn.AddChild(pad);

        var row = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        row.AddThemeConstantOverride("separation", 18);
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
        textCol.AddThemeConstantOverride("separation", 8);
        row.AddChild(textCol);

        var nameLabel = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        nameLabel.AddThemeFontSizeOverride("font_size", DefaultTalentNameSize);
        nameLabel.AddThemeColorOverride("font_shadow_color", new Color(0.012f, 0.047f, 0.075f, 0.88f));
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
        rarityLabel.AddThemeFontSizeOverride("font_size", 23);
        metaRow.AddChild(rarityLabel);

        var detailCue = new Label
        {
            Text = "详情 ›",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        detailCue.AddThemeFontSizeOverride("font_size", 22);
        detailCue.AddThemeColorOverride("font_color", new Color(0.84f, 0.90f, 0.95f, 0.72f));
        metaRow.AddChild(detailCue);

        slotBtn.Pressed += () => OpenTalentDetails(slotIndex);

        return new TalentCardRefs
        {
            Button = slotBtn,
            IconWell = iconWell,
            Emblem = emblem,
            NameLabel = nameLabel,
            RarityLabel = rarityLabel,
            DetailCue = detailCue,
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

            var normal = MakeCardBox(RarityBgColors[idx], RarityBorderColors[idx], 3, 14);
            var hover = MakeCardBox(RarityHoverBgColors[idx], RarityBorderColors[idx].Lightened(0.18f), 3, 14);
            card.Button.AddThemeStyleboxOverride("normal", normal);
            card.Button.AddThemeStyleboxOverride("hover", hover);
            card.Button.AddThemeStyleboxOverride("pressed", normal);

            var rim = RarityWellRims[idx];
            rim.A = 0.65f;
            var wellStyle = MakeBox(new Color(0.018f, 0.062f, 0.105f, 0.94f), rim, 2, 11);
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
        const float maxWidth = 248f;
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
            refreshLabel.AddThemeColorOverride("font_color", new Color("#fff6e4"));
            refreshBtn.AddThemeStyleboxOverride("normal", refreshFreeNormal);
            refreshBtn.AddThemeStyleboxOverride("hover", refreshFreeHover);
            refreshBtn.AddThemeStyleboxOverride("pressed", refreshFreePressed);
            refreshBtn.AddThemeStyleboxOverride("disabled", btnDisabledStyle);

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
            refreshLabel.AddThemeColorOverride("font_color", new Color("#fff8e8"));
            refreshBtn.AddThemeStyleboxOverride("normal", refreshAdNormal);
            refreshBtn.AddThemeStyleboxOverride("hover", refreshAdHover);
            refreshBtn.AddThemeStyleboxOverride("pressed", refreshAdPressed);
            refreshBtn.AddThemeStyleboxOverride("disabled", btnDisabledStyle);

            refreshHint.Visible = true;
            refreshHint.Text = "★ 广告刷新必出「稀有」及以上天赋";
            refreshHint.AddThemeColorOverride("font_color", new Color(0.98f, 0.80f, 0.45f, 0.98f));
        }
        else
        {
            refreshBtn.Disabled = true;
            refreshBtn.MouseDefaultCursorShape = CursorShape.Arrow;
            adIcon.Visible = true;
            adIcon.Modulate = new Color(0.55f, 0.52f, 0.54f, 0.75f);
            refreshLabel.Text = $"刷新（0/{MaxAdRefreshes}）";
            refreshLabel.AddThemeColorOverride("font_color", new Color("#7f7276"));
            refreshBtn.AddThemeStyleboxOverride("normal", btnDisabledStyle);
            refreshBtn.AddThemeStyleboxOverride("hover", btnDisabledStyle);
            refreshBtn.AddThemeStyleboxOverride("pressed", btnDisabledStyle);
            refreshBtn.AddThemeStyleboxOverride("disabled", btnDisabledStyle);

            refreshHint.Visible = true;
            refreshHint.Text = "本局初始天赋刷新次数已用完";
            refreshHint.AddThemeColorOverride("font_color", new Color(0.65f, 0.58f, 0.60f, 0.86f));
        }
    }

    private void RefreshDifficultyUI()
    {
        bool normalSelected = selectedDifficulty == DifficultyNormal;

        ApplyDifficultyCardStyle(normalBtn, normalDot, normalTitle, normalSub, normalBadge,
            selected: normalSelected, locked: false, statusWhenUnselected: "点击切换");

        if (!realisticUnlocked)
        {
            // 未解锁外观呈灰色不可点状态，但保持接收点击以便弹出提示2
            ApplyDifficultyCardStyle(realisticBtn, realisticDot, realisticTitle, realisticSub, realisticBadge,
                selected: false, locked: true, statusWhenUnselected: "");
            realisticBadge.Visible = false;
            lockTag.Visible = true;
        }
        else
        {
            ApplyDifficultyCardStyle(realisticBtn, realisticDot, realisticTitle, realisticSub, realisticBadge,
                selected: !normalSelected, locked: false, statusWhenUnselected: "点击切换");
            lockTag.Visible = false;
        }

        expMultiplierLabel.Text = selectedDifficulty == DifficultyRealistic ? "x1.5" : "x1";
    }

    private void ApplyDifficultyCardStyle(
        Button btn,
        Label dot,
        Label title,
        Label sub,
        Label statusBadge,
        bool selected,
        bool locked,
        string statusWhenUnselected)
    {
        if (locked)
        {
            btn.MouseDefaultCursorShape = CursorShape.Arrow;
            btn.AddThemeStyleboxOverride("normal", btnDisabledStyle);
            btn.AddThemeStyleboxOverride("hover", btnDisabledStyle);
            btn.AddThemeStyleboxOverride("pressed", btnDisabledStyle);
            dot.Text = "◇";
            dot.AddThemeColorOverride("font_color", new Color("#655a5d"));
            title.AddThemeColorOverride("font_color", new Color("#7c7074"));
            sub.AddThemeColorOverride("font_color", new Color("#605559"));
            statusBadge.Text = "未解锁";
            statusBadge.AddThemeColorOverride("font_color", new Color("#7a6b6e"));
            return;
        }

        btn.MouseDefaultCursorShape = CursorShape.PointingHand;
        if (selected)
        {
            btn.AddThemeStyleboxOverride("normal", diffSelectedNormal);
            btn.AddThemeStyleboxOverride("hover", diffSelectedHover);
            btn.AddThemeStyleboxOverride("pressed", diffSelectedNormal);
            dot.Text = "◆";
            dot.AddThemeColorOverride("font_color", new Color("#ffd470"));
            title.AddThemeColorOverride("font_color", new Color("#fff8ea"));
            sub.AddThemeColorOverride("font_color", new Color("#f0d4b0"));
            statusBadge.Text = "已选择";
            statusBadge.AddThemeColorOverride("font_color", new Color("#ffd980"));
            statusBadge.Visible = true;
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", diffUnselectedNormal);
            btn.AddThemeStyleboxOverride("hover", diffUnselectedHover);
            btn.AddThemeStyleboxOverride("pressed", diffUnselectedNormal);
            dot.Text = "◇";
            dot.AddThemeColorOverride("font_color", new Color("#7b6e72"));
            title.AddThemeColorOverride("font_color", new Color("#918488"));
            sub.AddThemeColorOverride("font_color", new Color("#6e6266"));
            statusBadge.Text = statusWhenUnselected;
            statusBadge.AddThemeColorOverride("font_color", new Color("#7f7176"));
            statusBadge.Visible = !string.IsNullOrEmpty(statusWhenUnselected);
        }
    }

    private void ApplyStartButtonStyle()
    {
        startBtn.AddThemeStyleboxOverride("normal", startNormalStyle);
        startBtn.AddThemeStyleboxOverride("hover", startHoverStyle);
        startBtn.AddThemeStyleboxOverride("pressed", startPressedStyle);
        startBtn.AddThemeStyleboxOverride("disabled", btnDisabledStyle);
        startBtn.AddThemeColorOverride("font_color", new Color("#fff9ee"));
        startBtn.AddThemeColorOverride("font_hover_color", Colors.White);
        startBtn.AddThemeColorOverride("font_pressed_color", new Color("#f5d9a8"));
    }

    private void BuildStyles()
    {
        refreshFreeNormal = MakeActionBox(new Color(0.28f, 0.175f, 0.195f, 1f), new Color(0.86f, 0.62f, 0.38f, 0.96f), 2, 14, bottomLip: 4);
        refreshFreeHover = MakeActionBox(new Color(0.38f, 0.24f, 0.24f, 1f), new Color(0.99f, 0.77f, 0.49f, 1f), 2, 14, bottomLip: 4);
        refreshFreePressed = MakeActionBox(new Color(0.22f, 0.14f, 0.16f, 1f), new Color(0.74f, 0.52f, 0.32f, 0.96f), 2, 14, bottomLip: 2);

        refreshAdNormal = MakeActionBox(new Color(0.12f, 0.31f, 0.29f, 1f), new Color(0.46f, 0.86f, 0.74f, 0.98f), 3, 14, bottomLip: 5);
        refreshAdHover = MakeActionBox(new Color(0.17f, 0.41f, 0.38f, 1f), new Color(0.62f, 0.96f, 0.86f, 1f), 3, 14, bottomLip: 5);
        refreshAdPressed = MakeActionBox(new Color(0.09f, 0.24f, 0.23f, 1f), new Color(0.38f, 0.74f, 0.64f, 0.96f), 3, 14, bottomLip: 3);

        btnDisabledStyle = MakeBox(new Color(0.135f, 0.105f, 0.125f, 0.92f), new Color(0.32f, 0.26f, 0.28f, 0.85f), 2, 14);

        diffSelectedNormal = MakeActionBox(new Color(0.39f, 0.23f, 0.14f, 1f), new Color(0.97f, 0.75f, 0.42f, 1f), 3, 14, bottomLip: 4);
        diffSelectedHover = MakeActionBox(new Color(0.47f, 0.28f, 0.17f, 1f), new Color(1.0f, 0.83f, 0.53f, 1f), 3, 14, bottomLip: 4);

        diffUnselectedNormal = MakeBox(new Color(0.145f, 0.112f, 0.132f, 0.94f), new Color(0.36f, 0.30f, 0.32f, 0.88f), 2, 14);
        diffUnselectedHover = MakeBox(new Color(0.21f, 0.16f, 0.18f, 0.96f), new Color(0.56f, 0.44f, 0.40f, 0.94f), 2, 14);

        startNormalStyle = MakeActionBox(new Color(0.56f, 0.31f, 0.13f, 1f), new Color(1.0f, 0.81f, 0.46f, 1f), 3, 16, bottomLip: 6);
        startHoverStyle = MakeActionBox(new Color(0.68f, 0.39f, 0.17f, 1f), new Color(1.0f, 0.88f, 0.58f, 1f), 3, 16, bottomLip: 6);
        startPressedStyle = MakeActionBox(new Color(0.42f, 0.23f, 0.10f, 1f), new Color(0.90f, 0.68f, 0.35f, 1f), 3, 16, bottomLip: 3);
    }

    private static StyleBoxFlat MakeCardBox(Color bg, Color border, int borderWidth, int radius)
    {
        var style = MakeBox(bg, border, borderWidth, radius);
        style.BorderWidthBottom = borderWidth + 2;
        style.ShadowColor = new Color(0.015f, 0.01f, 0.025f, 0.52f);
        style.ShadowSize = 8;
        style.ShadowOffset = new Vector2(0, 4);
        return style;
    }

    private static StyleBoxFlat MakeActionBox(Color bg, Color border, int borderWidth, int radius, int bottomLip = 4)
    {
        var style = MakeBox(bg, border, borderWidth, radius);
        style.BorderWidthBottom = bottomLip;
        style.ShadowColor = new Color(0.025f, 0.012f, 0.03f, 0.52f);
        style.ShadowSize = 8;
        style.ShadowOffset = new Vector2(0, 4);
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
