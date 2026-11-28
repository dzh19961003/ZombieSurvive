using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class BattleScreen : Control
{
    public const string ScenePath = "res://UI/Battle/BattleMain.tscn";
    private const string ArtPath = "res://Assets/Images/UI/Battle/";
    private const string DebugLoadoutPanelPath = "res://UI/Battle/Components/BattleDebugLoadoutPanel.tscn";
    private const int DebugMedicineItemId = 2;
    private static readonly Vector2 DesignSize = new(1080, 1920);
    private static readonly BattlePart[] Parts = Enum.GetValues<BattlePart>();
    private static readonly string[] PartNames = { "头部", "身体", "手臂" };
    private static readonly string[] PartArt = { "head", "body", "arm" };
    private static readonly Color Gold = new("#ffd377");
    private static readonly Color Red = new("#ff6664");
    private static readonly Color Pale = new("#dce5ed");

    private enum Phase { Advancing, Player, Targeting, Enemy, Closed }

    private sealed record LimbCard(BattleEncounter.Limb Target, string DisplayName, Button Card,
        BaseButton Bleed, BaseButton BrokenLimb);
    private readonly List<LimbCard> limbs = new();
    private readonly Label[] chanceLabels = new Label[3];
    private readonly Label[] chargeLabels = new Label[3];
    private readonly Label[] weightLabels = new Label[3];
    private readonly Label[] cooldownLabels = new Label[3];
    private readonly Texture2D[] partIcons = new Texture2D[3];
    private readonly Texture2D[] missingIcons = new Texture2D[3];
    private readonly double[] weights = new double[3];
    private readonly int[] baseWeights = new int[3];
    private Enemy enemy;
    private BattleSession session;
    private BattleDebugLoadout debugLoadout;
    private BattleEncounter encounter;
    private Action onExit;
    private Action onDefeat;
    private PlayerManager player;
    private Control stage;
    private Control partContainer;
    private Control track;
    private Control playerMarker;
    private Control enemyMarker;
    private Button randomButton;
    private Button precisionButton;
    private Button speedTwo;
    private Button speedFour;
    private Button detailsToggle;
    private BattleStatusDisplay statusDisplay;
    private Control debugLoadoutPanel;
    private BagUI bag;
    private int temporaryMedicineId;
    private bool usedItemThisTurn;
    private Tween targetingTween;
    private Phase phase;
    private int speed = 1;
    private bool details;
    private double playerProgress;
    private double enemyProgress;
    private double enemyDelay;
    private BattleEncounter.EnemyTurnActions enemyTurnActions;

    private bool OverlayOpen => bag != null || debugLoadoutPanel?.Visible == true;

    internal void Initialize(Enemy enemyData, BattleSession battleSession, Action returnToExplore,
        BattleDebugLoadout loadout = null, Action returnAfterDefeat = null)
    {
        enemy = enemyData;
        session = battleSession;
        onExit = returnToExplore;
        onDefeat = returnAfterDefeat;
        debugLoadout = loadout;
        temporaryMedicineId = loadout != null ? DebugMedicineItemId : 0;
    }

    public override void _Ready()
    {
        player = PlayerManager.Instance;
        bool preview = enemy == null;
        enemy ??= new Enemy
        {
            ID = 1, Level = 3,
            HeadNum = 1, BodyNum = 1, ArmNum = 2,
            HeadHP = new() { 30 }, BodyHP = new() { 50 }, ArmHP = new() { 18, 18 },
            Strong = 10, Speed = 5, EnemyAttack = 1, EnemyAction = [101]
        };
        session ??= new BattleSession(player);
        encounter = new BattleEncounter(player, enemy, debugLoadout);
        session.BattleStarted(player, encounter.OpeningHeadCharges, encounter.HeadCooldownReduction);

        stage = new Control { Name = "Stage", MouseFilter = MouseFilterEnum.Ignore, Size = DesignSize };
        var scenery = GetChildren();
        AddChild(stage);
        foreach (Node child in scenery)
        {
            if (child.Name != "Background" && child.Name != "BackgroundTint")
                child.Reparent(stage, false);
        }
        Resized += FitStage;
        FitStage();

        track = stage.GetNode<Control>("Timeline");
        playerMarker = stage.GetNode<Control>("PlayerMarker");
        enemyMarker = stage.GetNode<Control>("EnemyMarker");
        partContainer = stage.GetNode<Control>("EnemyParts");
        randomButton = stage.GetNode<Button>("RandomAttack");
        precisionButton = stage.GetNode<Button>("PrecisionAttack");
        speedTwo = stage.GetNode<Button>("Speed1");
        speedFour = stage.GetNode<Button>("Speed2");
        detailsToggle = stage.GetNode<Button>("DetailsToggle");
        statusDisplay = stage.GetNode<BattleStatusDisplay>("StatusDisplay");
        randomButton.Pressed += RandomAttack;
        precisionButton.Pressed += ToggleTargeting;
        speedTwo.Pressed += () => SelectSpeed(2);
        speedFour.Pressed += () => SelectSpeed(4);
        detailsToggle.Pressed += ToggleDetails;
        stage.GetNode<TextureButton>("PlayerHUD/Backpack").Pressed += OpenBag;

        CreateReadouts();
        CreateDebugButtons();
        string enemyName = enemy.ID switch
        {
            1 => "普通丧尸",
            2 => "强化丧尸",
            3 => "双头变异丧尸",
            _ => "未知丧尸"
        };
        ConfigureEnemyHeader(enemyName);
        var cardScene = GD.Load<PackedScene>("res://UI/Battle/Components/BattleLimbCard.tscn");
        AddLimbs(cardScene, BattlePart.Head, enemy.HeadNum, enemy.HeadHP, false);
        AddLimbs(cardScene, BattlePart.Body, enemy.BodyNum, enemy.BodyHP, false);
        AddLimbs(cardScene, BattlePart.Arm, enemy.ArmNum, enemy.ArmHP, preview);
        if (player != null)
            player.GetItem += RefreshPlayerData;
        RefreshPlayerData();
        RefreshTurnControls();
        UpdateMarkers();
    }

    public override void _Process(double delta)
    {
        if (OverlayOpen || phase is Phase.Player or Phase.Targeting or Phase.Closed)
            return;
        if (EndBattleIfDefeated())
            return;

        double elapsed = delta * speed;
        if (phase == Phase.Enemy)
        {
            enemyDelay -= elapsed;
            if (enemyDelay <= 0)
            {
                encounter.ResolveEnemyActions(enemyTurnActions);
                enemyTurnActions = default;
                if (EndBattleIfDefeated())
                    return;
                encounter.FinishEnemyTurn();
                enemyProgress = 0;
                phase = Phase.Advancing;
                RefreshPlayerData();
                RefreshTurnControls();
                UpdateMarkers();
            }
            return;
        }

        double playerSpeed = Math.Max(1, encounter.PlayerSpeed);
        double enemySpeed = Math.Max(1, encounter.EnemySpeed);
        double fastest = Math.Max(playerSpeed, enemySpeed);
        double playerRate = playerSpeed / fastest / 3.2;
        double enemyRate = enemySpeed / fastest / 3.2;
        double playerSeconds = (1 - playerProgress) / playerRate;
        double enemySeconds = (1 - enemyProgress) / enemyRate;
        double step = Math.Min(elapsed, Math.Min(playerSeconds, enemySeconds));
        playerProgress = Math.Clamp(playerProgress + step * playerRate, 0, 1);
        enemyProgress = Math.Clamp(enemyProgress + step * enemyRate, 0, 1);
        if (step >= playerSeconds && playerSeconds <= enemySeconds)
        {
            playerProgress = 1;
            phase = Phase.Player;
            usedItemThisTurn = false;
            session.PlayerTurnStarted(player);
            encounter.PlayerTurnStarted();
            if (EndBattleIfDefeated())
                return;
            RefreshPlayerData();
            RefreshTurnControls();
        }
        else if (step >= enemySeconds)
        {
            enemyProgress = 1;
            phase = Phase.Enemy;
            enemyDelay = 0.28;
            bool statusesChanged = encounter.EnemyTurnStarted();
            if (EndBattleIfDefeated())
                return;

            enemyTurnActions = encounter.StartEnemyActions();
            if (statusesChanged)
            {
                RefreshPlayerData();
                RefreshTurnControls();
            }
            else
                statusDisplay.RefreshEnemyActions(encounter);
        }
        UpdateMarkers();
    }

    public override void _ExitTree()
    {
        if (player != null)
            player.GetItem -= RefreshPlayerData;
    }

    private void FitStage()
    {
        float fit = Math.Min(Size.X / DesignSize.X, Size.Y / DesignSize.Y);
        if (fit <= 0)
            return;
        stage.Scale = Vector2.One * fit;
        stage.Position = (Size - DesignSize * fit) / 2;
    }

    private void CreateReadouts()
    {
        for (int index = 0; index < Parts.Length; index++)
        {
            int number = index + 1;
            chanceLabels[index] = stage.GetNode<Label>($"ChanceValue{number}");
            chargeLabels[index] = stage.GetNode<Label>($"UsesValue{number}");
            weightLabels[index] = CreateDetailLabel(chanceLabels[index]);
            cooldownLabels[index] = CreateDetailLabel(chargeLabels[index]);
            partIcons[index] = GD.Load<Texture2D>($"{ArtPath}battle_main_part_{PartArt[index]}_icon.tres");
            missingIcons[index] = GD.Load<Texture2D>($"{ArtPath}battle_main_part_{PartArt[index]}_missing_icon.tres");
        }
    }

    private Label CreateDetailLabel(Label above)
    {
        var label = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore, Position = above.Position + new Vector2(-12, 40),
            Size = new Vector2(above.Size.X + 24, 26), Visible = false
        };
        label.AddThemeFontSizeOverride("font_size", 23);
        stage.AddChild(label);
        return label;
    }

    private void CreateDebugButtons()
    {
        if (!OS.IsDebugBuild())
            return;
        AddDebugButton("DebugExit", "调试退出", 29, CloseBattle);
        if (debugLoadout != null)
            AddDebugButton("DebugLoadout", "GM 配置", 88, OpenDebugLoadout);
    }

    private void AddDebugButton(string name, string text, float top, Action action)
    {
        var button = new Button
        {
            Name = name,
            Text = text,
            Position = new Vector2(27, top),
            Size = new Vector2(151, 48),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        var white = new StyleBoxFlat { BgColor = Colors.White, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6 };
        foreach (string state in new[] { "normal", "hover", "pressed" })
            button.AddThemeStyleboxOverride(state, white);
        foreach (string state in new[] { "font_color", "font_hover_color", "font_pressed_color" })
            button.AddThemeColorOverride(state, new Color("#292929"));
        button.AddThemeFontSizeOverride("font_size", 23);
        button.Pressed += action;
        stage.AddChild(button);
    }

    private void OpenDebugLoadout()
    {
        if (OverlayOpen || phase == Phase.Closed)
            return;
        statusDisplay.CloseDetails();

        if (debugLoadoutPanel == null)
        {
            debugLoadoutPanel = GD.Load<PackedScene>(DebugLoadoutPanelPath).Instantiate<Control>();
            var content = debugLoadoutPanel.GetNode<VBoxContainer>("Panel/Scroll/Entries");
            AddDebugLoadoutGroup(content.GetNode<VBoxContainer>("Talents"),
                debugLoadout.Talents.Select(talent => (talent.Name, talent.Effect)));
            AddDebugLoadoutGroup(content.GetNode<VBoxContainer>("Equipment"),
                debugLoadout.Equipment.OrderBy(entry => entry.Key).Select(entry => (entry.Value.Name, entry.Value.EffectDes)));
            debugLoadoutPanel.GetNode<Button>("Panel/Close").Pressed += CloseDebugLoadout;
            stage.AddChild(debugLoadoutPanel);
        }

        debugLoadoutPanel.Show();
        targetingTween?.Pause();
    }

    private void CloseDebugLoadout()
    {
        debugLoadoutPanel.Hide();
        targetingTween?.Play();
    }

    private static void AddDebugLoadoutGroup(VBoxContainer group, IEnumerable<(string Name, string Effect)> entries)
    {
        foreach (var entry in entries)
        {
            var row = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 6);
            row.AddChild(CreateDebugLoadoutLabel(entry.Name, 34, Colors.White));
            row.AddChild(CreateDebugLoadoutLabel(
                string.IsNullOrWhiteSpace(entry.Effect) ? "无额外效果" : entry.Effect, 28, Pale));
            group.AddChild(row);
        }

        if (group.GetChildCount() == 1)
            group.AddChild(CreateDebugLoadoutLabel("无", 27, Pale));
    }

    private static Label CreateDebugLoadoutLabel(string text, int fontSize, Color color)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private void ConfigureEnemyHeader(string enemyName)
    {
        var header = stage.GetNode<Control>("EnemyHeader");
        var nameLabel = header.GetNode<Label>("EnemyName");
        nameLabel.Text = enemyName;
        if (nameLabel.Text.Length >= 6)
            nameLabel.AddThemeFontSizeOverride("font_size", 31);
        var skull = GD.Load<Texture2D>($"{ArtPath}battle_main_danger.tres");
        for (int index = 0; index < Math.Clamp(enemy.Level, 0, 5); index++)
        {
            var badge = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = skull,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
            };
            header.AddChild(badge);
            badge.Position = new Vector2(249 + index * 53, 20);
            badge.Size = new Vector2(43, 50);
        }
        string imagePath = $"{ArtPath}{enemy.Image}.png";
        if (!string.IsNullOrWhiteSpace(enemy.Image) && ResourceLoader.Exists(imagePath))
            stage.GetNode<TextureRect>("EnemyPresentation/EnemySprite").Texture = GD.Load<Texture2D>(imagePath);
    }

    private void AddLimbs(PackedScene cardScene, BattlePart part, int count, List<double> hitPoints, bool previewMissingArm)
    {
        // 为每张卡片右侧的肢体状态列留出空间。
        const float columnWidth = 264f;
        int cols = Math.Clamp(count, 1, 6);
        int rows = Math.Max(1, (count + cols - 1) / cols);
        int partIndex = (int)part;
        float laneY = part switch { BattlePart.Head => 326, BattlePart.Body => 585, _ => 806 };
        float fit = Math.Min(1, Math.Min(820f / (cols * columnWidth), 205f / (rows * 200)));
        for (int index = 0; index < count; index++)
        {
            double configuredHp = hitPoints != null && index < hitPoints.Count ? Math.Max(0, hitPoints[index]) : 0;
            var card = cardScene.Instantiate<Button>();
            card.Name = $"{part}{index + 1}";
            partContainer.AddChild(card);
            card.Size = new Vector2(192, 200);
            int row = index / cols;
            int itemsInRow = Math.Min(cols, count - row * cols);
            float separation = part == BattlePart.Arm && count == 2 ? 560 : columnWidth * fit;
            card.Position = new Vector2(540 + (index % cols - (itemsInRow - 1) / 2f) * separation - 96, laneY + (row * 200 + 100) * fit - 100);
            string displayName = part == BattlePart.Arm && count == 2
                ? (index == 0 ? "左臂" : "右臂")
                : count > 1 ? $"{PartNames[partIndex]} {index + 1}" : PartNames[partIndex];
            card.SetMeta("fit", fit);
            var target = encounter.AddLimb(part, configuredHp, previewMissingArm && index == 1);
            var bleed = card.GetNode<BaseButton>("LimbStatuses/Bleed");
            var brokenLimb = card.GetNode<BaseButton>("LimbStatuses/BrokenLimb");
            brokenLimb.GetNode<TextureRect>("Glyph").Texture = missingIcons[partIndex];
            statusDisplay.RegisterBadge(bleed);
            statusDisplay.RegisterBadge(brokenLimb);
            var limb = new LimbCard(target, displayName, card, bleed, brokenLimb);
            limbs.Add(limb);
            card.Pressed += () => PrecisionAttack(limb);
        }
    }

    private void RefreshPlayerData()
    {
        baseWeights[0] = player?.Attack_head_weight ?? 100;
        baseWeights[1] = player?.Attack_body_weight ?? 250;
        baseWeights[2] = player?.Attack_limb_weight ?? 150;
        for (int index = 0; index < Parts.Length; index++)
        {
            BattlePart part = Parts[index];
            weights[index] = limbs.Any(limb => limb.Target.Part == part && limb.Target.Alive)
                ? encounter.AttackWeight(part, baseWeights[index])
                : 0;
        }
        if (weights.Sum() == 0)
            foreach (var limb in limbs.Where(limb => limb.Target.Alive))
                weights[(int)limb.Target.Part] = 1;

        int[] shown = new int[3];
        double total = weights.Sum();
        if (total > 0)
        {
            var ratios = weights.Select(weight => 100 * weight / total).ToArray();
            shown = ratios.Select(ratio => (int)Math.Floor(ratio)).ToArray();
            foreach (int index in Enumerable.Range(0, 3).OrderByDescending(index => ratios[index] - shown[index]).Take(100 - shown.Sum()))
                shown[index]++;
        }
        for (int index = 0; index < Parts.Length; index++)
        {
            chanceLabels[index].Text = $"{shown[index]}%";
            weightLabels[index].Text = $"权重 {(int)weights[index]}";
            weightLabels[index].AddThemeColorOverride("font_color", weights[index] < baseWeights[index] ? Red : weights[index] > baseWeights[index] ? new Color("#9ce78e") : Pale);
        }
        SetVital("Health", player?.Hp ?? 100, player?.MaxHp ?? 100);
        SetVital("Armor", encounter.PlayerArmor, player?.MaxArmor ?? 100);
        string damageText = player == null ? "—" : $"{encounter.BaseAttackDamage:0.#}";
        randomButton.GetNode<Label>("DamageValue").Text = damageText;
        precisionButton.GetNode<Label>("DamageValue").Text = damageText;
        statusDisplay.Refresh(encounter);
    }

    private void SetVital(string kind, double current, double maximum)
    {
        string frame = $"PlayerHUD/{kind}Frame";
        var bar = stage.GetNode<ProgressBar>($"{frame}/{kind}Bar");
        bar.MaxValue = Math.Max(1, maximum);
        bar.Value = current;
        stage.GetNode<Label>($"{frame}/Value").Text = $"{current:0.#}/{maximum:0.#}";
    }

    private void RefreshTurnControls()
    {
        targetingTween?.Kill();
        targetingTween = null;
        bool picking = phase == Phase.Targeting;
        SetAttackAvailability(randomButton, phase == Phase.Player && weights.Sum() > 0);
        SetAttackAvailability(precisionButton, picking || (phase == Phase.Player && limbs.Any(CanTarget)));
        precisionButton.GetNode<Label>("ActionName").Text = picking ? "选择攻击部位" : "精准攻击";
        precisionButton.GetNode<Control>("CancelHint").Visible = picking;
        precisionButton.GetNode<Control>("DamageIcon").Visible = !picking;
        precisionButton.GetNode<Control>("DamageValue").Visible = !picking;
        foreach (var limb in limbs)
            RenderLimb(limb, picking && CanTarget(limb));
        if (picking)
            AnimateTargets();

        int capacity = BattleSession.Capacity(player);
        for (int index = 0; index < Parts.Length; index++)
        {
            int count = session.Charges(Parts[index]);
            chargeLabels[index].Text = $"{count}/{capacity}";
            chargeLabels[index].AddThemeColorOverride("font_color", count == 0 ? Red : Pale);
            cooldownLabels[index].Text = count >= capacity ? "已满" : $"◷ {session.Remaining(Parts[index])}回合";
        }
    }

    private void SetAttackAvailability(Button button, bool available)
    {
        button.Disabled = !available;
        string suffix = available ? "" : "_disabled";
        button.GetNode<TextureRect>("Symbol").SelfModulate = available ? Colors.White : new Color("#92959c");
        button.GetNode<TextureRect>("DamageIcon").Texture = GD.Load<Texture2D>($"{ArtPath}battle_main_swords{suffix}.png");
        Color text = available ? Colors.White : new Color("#939da6");
        button.GetNode<Label>("ActionName").AddThemeColorOverride("font_color", text);
        button.GetNode<Label>("DamageValue").AddThemeColorOverride("font_color", text);
    }

    private void RenderLimb(LimbCard limb, bool selectable)
    {
        var button = limb.Card;
        var target = limb.Target;
        bool missing = !target.Alive;
        float fit = (float)button.GetMeta("fit");
        button.Disabled = !selectable;
        button.ThemeTypeVariation = selectable ? "BattlePartSelectable" : missing ? "BattlePartMissing" : "BattlePartUnavailable";
        button.Scale = Vector2.One * fit * (selectable ? 1.04f : 1);
        button.RotationDegrees = 0;
        button.PivotOffset = button.Size / 2;
        button.GetNode<Control>("MissingBadge").Visible = missing;
        statusDisplay.RefreshLimbStatuses(encounter, target, limb.Bleed, limb.BrokenLimb);
        const string column = "Content/Column/";
        button.GetNode<TextureRect>($"{column}Symbol").Texture = (missing ? missingIcons : partIcons)[(int)target.Part];
        button.GetNode<Label>($"{column}PartName").Text = limb.DisplayName;
        button.GetNode<Label>($"{column}Health/Value").Text = $"{target.Hp:0.#}/{target.MaxHp:0.#}";
        var health = button.GetNode<ProgressBar>($"{column}Health/Bar");
        health.MaxValue = Math.Max(1, target.MaxHp);
        health.Value = target.Hp;
    }

    private bool CanTarget(LimbCard limb) => session.Charges(limb.Target.Part) > 0 &&
        (limb.Target.Alive || (limb.Target.MaxHp > 0 && encounter.CanInterrupt(limb.Target.Part)));

    private void AnimateTargets()
    {
        targetingTween = CreateTween().SetLoops();
        foreach (float angle in new[] { -5f, 5f, -5f, 5f, 0f })
        {
            bool first = true;
            foreach (var limb in limbs.Where(CanTarget))
            {
                (first ? targetingTween : targetingTween.Parallel()).TweenProperty(limb.Card, "rotation_degrees", angle, 0.12);
                first = false;
            }
        }
        targetingTween.TweenInterval(0.19);
    }

    private void SelectSpeed(int requested)
    {
        speed = speed == requested ? 1 : requested;
        speedTwo.Modulate = speed == 2 ? Gold : Colors.White;
        speedFour.Modulate = speed == 4 ? Gold : Colors.White;
    }

    private void ToggleDetails()
    {
        details = !details;
        detailsToggle.Text = details ? "▲ 详情" : "▼ 详情";
        var backdrop = stage.GetNode<Control>("DetailBackdrop");
        backdrop.Size = new Vector2(backdrop.Size.X, details ? 309 : 293);
        foreach (var label in weightLabels.Concat(cooldownLabels))
            label.Visible = details;
    }

    private void ToggleTargeting()
    {
        if (OverlayOpen || phase is not (Phase.Player or Phase.Targeting) || (phase == Phase.Player && !limbs.Any(CanTarget)))
            return;
        phase = phase == Phase.Targeting ? Phase.Player : Phase.Targeting;
        RefreshTurnControls();
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape })
            return;
        if (debugLoadoutPanel?.Visible == true)
            CloseDebugLoadout();
        else if (statusDisplay.CloseDetails())
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        else if (phase == Phase.Targeting && !OverlayOpen)
            ToggleTargeting();
        else
            return;
        GetViewport().SetInputAsHandled();
    }

    private void RandomAttack()
    {
        double total = weights.Sum();
        if (phase != Phase.Player || OverlayOpen || total <= 0)
            return;
        double ticket = Random.Shared.NextDouble() * total;
        for (int index = 0; index < Parts.Length; index++)
        {
            ticket -= weights[index];
            if (ticket >= 0)
                continue;
            var targets = limbs.Where(limb => limb.Target.Part == Parts[index] && limb.Target.Alive).ToArray();
            CommitAttack("随机", targets[Random.Shared.Next(targets.Length)]);
            return;
        }
    }

    private void PrecisionAttack(LimbCard limb)
    {
        if (phase == Phase.Targeting && !OverlayOpen && CanTarget(limb) && session.TrySpend(limb.Target.Part))
            CommitAttack("精准", limb);
    }

    private void CommitAttack(string mode, LimbCard limb)
    {
        var result = encounter.Attack(limb.Target);
        GD.Print($"攻击：玩家/{mode}/{limb.DisplayName}，主伤扣血 {result.MainDamageTaken:0.#}");
        if (EndBattleIfDefeated())
            return;

        playerProgress = Math.Clamp(result.PlayerProgress, 0, 1);
        enemyProgress = Math.Max(0, enemyProgress - result.EnemyProgressLoss);
        phase = Phase.Advancing;
        RefreshPlayerData();
        RefreshTurnControls();
        UpdateMarkers();
    }

    private void UpdateMarkers()
    {
        float left = track.Position.X + 13;
        float distance = track.Size.X - 26;
        playerMarker.Position = new Vector2(left + distance * (float)playerProgress - playerMarker.Size.X / 2, playerMarker.Position.Y);
        enemyMarker.Position = new Vector2(left + distance * (float)enemyProgress - enemyMarker.Size.X / 2, enemyMarker.Position.Y);
    }

    private void OpenBag()
    {
        if (OverlayOpen || phase == Phase.Closed || player == null || GameManager.Instance == null)
            return;
        if (phase is not (Phase.Player or Phase.Targeting))
        {
            UIManager.Instance?.ShowCommonTips2("当前没有到你的回合", allowClickThrough: true);
            return;
        }
        if (usedItemThisTurn)
        {
            UIManager.Instance?.ShowCommonTips2("一回合只能用一次物品", allowClickThrough: true);
            return;
        }

        statusDisplay.CloseDetails();
        bag = GD.Load<PackedScene>("res://UI/Explore/BagUI.tscn").Instantiate<BagUI>();
        bag.EnableBattleMedicine(temporaryMedicineId, OnBattleItemUsed);
        bag.TreeExited += () =>
        {
            temporaryMedicineId = bag.TemporaryMedicineId;
            bag = null;
            if (phase != Phase.Closed)
            {
                targetingTween?.Play();
                RefreshPlayerData();
            }
        };
        targetingTween?.Pause();
        stage.AddChild(bag);
    }

    private void OnBattleItemUsed()
    {
        usedItemThisTurn = true;
        bag.Hide();
        bag.QueueFree();
    }

    private bool EndBattleIfDefeated()
    {
        if (encounter.PlayerDefeated)
        {
            FinishBattle(onDefeat);
            UIManager.Instance?.ShowCommonTips2("战斗失败", allowClickThrough: true);
            return true;
        }
        if (!encounter.EnemyDefeated)
            return false;
        CloseBattle();
        return true;
    }

    private void CloseBattle() => FinishBattle(onExit);

    private void FinishBattle(Action continuation)
    {
        if (phase == Phase.Closed)
            return;
        phase = Phase.Closed;
        Hide();
        QueueFree();
        onExit = null;
        onDefeat = null;
        continuation?.Invoke();
    }
}
