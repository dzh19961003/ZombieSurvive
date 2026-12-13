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
    private const string WaitForPlayerTurnTip = "还没到你出手的时候！";
    private const string ChooseAttackModeTip = "在下面选择一种攻击方式";
    private const int DebugMedicineItemId = 2;
    private const double StepDelay = 1.0;
    private const double HitFlashDuration = 0.26;
    private const double HitFlashHold = 0.04;
    private const double AttackHitFlashDuration = 0.25;
    private const double LimbShakeDuration = 0.5;
    private const double LimbBreakDuration = 0.75;
    private static readonly Vector2 DesignSize = new(1080, 1920);
    private static readonly BattlePart[] Parts = Enum.GetValues<BattlePart>();
    private static readonly string[] PartNames = { "头部", "身体", "手臂" };
    private static readonly string[] PartArt = { "head", "body", "arm" };
    private static readonly Color Gold = new("#ffd08a");
    private static readonly Color Red = new("#ff8484");
    private static readonly Color Pale = new("#d8e9f5");
    private static readonly Color Ivory = new("#fcf7e6");
    private static readonly Color HitFlashTint = new("#fff1ce");
    private static readonly Color BleedFlashTint = new("#ce3446");

    private enum Phase { Advancing, Player, Targeting, Resolving, Closed }

    private sealed record LimbCard(BattleEncounter.Limb Target, string DisplayName, Button Card,
        BattleDamageBar Health, BaseButton Bleed, BaseButton BrokenLimb);
    private readonly List<LimbCard> limbs = new();
    private readonly Label[] chanceLabels = new Label[3];
    private readonly Label[] chargeLabels = new Label[3];
    private readonly TextureRect[] chargeIcons = new TextureRect[3];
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
    private Control playerHealthIcon;
    private Control playerArmorIcon;
    private BattleDamageBar playerHealthBar;
    private BattleDamageBar playerArmorBar;
    private Node2D hitFlashLayer;
    private Texture2D hitFlashTexture;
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
    private bool deferAttackVitals;
    private Tween targetingTween;
    private Tween resolutionEffectsTween;
    private Phase phase;
    private int speed = 1;
    private bool details;
    private double playerProgress;
    private double enemyProgress;
    private double stepDelay;
    private IEnumerator<double> resolutionSteps;

    private bool OverlayOpen => bag != null || debugLoadoutPanel?.Visible == true;
    private bool WaitingForPlayerTurn => phase is Phase.Advancing or Phase.Resolving;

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
        playerHealthIcon = stage.GetNode<Control>("PlayerHUD/HealthIcon");
        playerArmorIcon = stage.GetNode<Control>("PlayerHUD/ArmorIcon");
        playerHealthBar = stage.GetNode<BattleDamageBar>("PlayerHUD/HealthFrame/HealthBar");
        playerArmorBar = stage.GetNode<BattleDamageBar>("PlayerHUD/ArmorFrame/ArmorBar");
        partContainer = stage.GetNode<Control>("EnemyParts");
        randomButton = stage.GetNode<Button>("RandomAttack");
        precisionButton = stage.GetNode<Button>("PrecisionAttack");
        speedTwo = stage.GetNode<Button>("Speed1");
        speedFour = stage.GetNode<Button>("Speed2");
        detailsToggle = stage.GetNode<Button>("DetailsToggle");
        statusDisplay = stage.GetNode<BattleStatusDisplay>("StatusDisplay");
        randomButton.Pressed += RandomAttack;
        precisionButton.Pressed += ToggleTargeting;
        randomButton.GuiInput += input => ShowAttackInputTip(input);
        precisionButton.GuiInput += input => ShowAttackInputTip(input);
        speedTwo.Pressed += () => SelectSpeed(2);
        speedFour.Pressed += () => SelectSpeed(4);
        detailsToggle.Pressed += ToggleDetails;
        stage.GetNode<Button>("PlayerHUD/Backpack").Pressed += OpenBag;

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
        hitFlashTexture = GD.Load<Texture2D>($"{ArtPath}battle_hit_flash.png");
        hitFlashLayer = new Node2D { Name = "HitFlashes" };
        stage.AddChild(hitFlashLayer);
        if (player != null)
            player.GetItem += RefreshPlayerData;
        RefreshPlayerData();
        RefreshTurnControls();
        UpdateMarkers();
    }

    public override void _Process(double delta)
    {
        if (OverlayOpen || phase == Phase.Closed)
            return;

        double elapsed = delta * speed;
        playerHealthBar.AdvanceTrail(elapsed);
        playerArmorBar.AdvanceTrail(elapsed);
        foreach (var limb in limbs)
            limb.Health.AdvanceTrail(elapsed);
        if (resolutionEffectsTween != null && !resolutionEffectsTween.CustomStep(elapsed))
            resolutionEffectsTween = null;

        if (phase is Phase.Player or Phase.Targeting)
            return;
        if (phase == Phase.Resolving)
        {
            stepDelay -= elapsed;
            if (stepDelay <= 0 || Mathf.IsZeroApprox(stepDelay))
                AdvanceResolution();
            return;
        }
        if (EndBattleIfDefeated())
            return;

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
            BeginResolution(ResolvePlayerTurnStart());
            return;
        }
        else if (step >= enemySeconds)
        {
            enemyProgress = 1;
            BeginResolution(ResolveEnemyTurn());
            return;
        }
        UpdateMarkers();
    }

    private IEnumerator<double> ResolvePlayerTurnStart()
    {
        foreach (var status in statusDisplay.PlayerStatusOrder())
        {
            double armorBefore = encounter.PlayerArmor;
            double healthBefore = player?.Hp ?? 0;
            if (encounter.ResolvePlayerStatus(status) <= 0)
                continue;

            bool hitOnlyArmor = encounter.PlayerArmor < armorBefore && player?.Hp == healthBefore;
            PlayHitFlash(hitOnlyArmor ? playerArmorIcon : playerHealthIcon, BleedFlashTint, 1.08f);
            yield return StepDelay;
        }

        encounter.ApplyPlayerTurnStartEffects();
        session.PlayerTurnStarted(player);
        usedItemThisTurn = false;
        phase = Phase.Player;
    }

    private IEnumerator<double> ResolveEnemyTurn()
    {
        foreach (var status in statusDisplay.EnemyStatusOrder(encounter))
        {
            foreach (var target in encounter.ResolveEnemyStatus(status))
                PlayHitFlash(limbs.Find(limb => limb.Target == target).Card, BleedFlashTint, 0.72f);
            yield return StepDelay;
        }

        foreach (var _ in encounter.ResolveEnemyActionSteps(statusDisplay.EnemyActionOrder()))
            yield return StepDelay;

        encounter.FinishEnemyTurn();
        enemyProgress = 0;
        phase = Phase.Advancing;
    }

    private void BeginResolution(IEnumerator<double> steps)
    {
        phase = Phase.Resolving;
        resolutionSteps = steps;
        AdvanceResolution();
    }

    private void AdvanceResolution()
    {
        if (!deferAttackVitals && EndBattleIfDefeated())
            return;

        if (resolutionSteps.MoveNext())
        {
            // 结算后留出动画时长，再推进下一个步骤。
            stepDelay = resolutionSteps.Current;
        }
        else
        {
            resolutionSteps.Dispose();
            resolutionSteps = null;
        }

        RefreshPlayerData();
        RefreshTurnControls();
        UpdateMarkers();
    }

    public override void _ExitTree()
    {
        resolutionSteps?.Dispose();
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
            chargeIcons[index] = stage.GetNode<TextureRect>($"UsesSymbol{number}");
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
            ThemeTypeVariation = "BattleSpeed",
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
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
        int level = Math.Clamp(enemy.Level, 0, 5);
        int fontSize = nameLabel.Text.Length >= 6 ? 33 : 45;
        nameLabel.AddThemeFontSizeOverride("font_size", fontSize);
        float nameWidth = Mathf.Ceil(nameLabel.GetThemeFont("font").GetStringSize(enemyName, fontSize: fontSize).X);
        float groupWidth = nameWidth + (level > 0 ? 74 + 53 * level : 0);
        float left = Mathf.Round((header.Size.X - groupWidth) / 2);
        nameLabel.Position = new Vector2(left, nameLabel.Position.Y);
        nameLabel.Size = new Vector2(nameWidth, nameLabel.Size.Y);
        var divider = header.GetNode<Control>("Divider");
        divider.Visible = level > 0;
        divider.Position = new Vector2(left + nameWidth + 36, divider.Position.Y);
        var skull = GD.Load<Texture2D>($"{ArtPath}battle_main_danger.tres");
        for (int index = 0; index < level; index++)
        {
            var badge = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = skull,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
            };
            header.AddChild(badge);
            badge.Position = new Vector2(left + nameWidth + 76 + index * 53, 19);
            badge.Size = new Vector2(48, 51);
        }
        string imagePath = $"{ArtPath}{enemy.Image}.png";
        if (!string.IsNullOrWhiteSpace(enemy.Image) && ResourceLoader.Exists(imagePath))
            stage.GetNode<TextureRect>("EnemyPresentation/EnemySprite").Texture = GD.Load<Texture2D>(imagePath);
    }

    private void AddLimbs(PackedScene cardScene, BattlePart part, int count, List<double> hitPoints, bool previewMissingArm)
    {
        // 每类部位在立绘两侧排布，按行预留晃动、残缺标签和流血提示的空间。
        const float rowHeight = 241;
        int rows = Math.Max(1, (count + 1) / 2);
        float fit = 1f / rows;
        int partIndex = (int)part;
        float inset = part switch { BattlePart.Head => 108, BattlePart.Body => 80, _ => 64 };
        float laneTop = 309 + partIndex * rowHeight;
        if (part == BattlePart.Body && count == 1 && enemy.HeadNum == 1)
            laneTop = 480;
        for (int index = 0; index < count; index++)
        {
            double configuredHp = hitPoints != null && index < hitPoints.Count ? Math.Max(0, hitPoints[index]) : 0;
            var card = cardScene.Instantiate<Button>();
            card.Name = $"{part}{index + 1}";
            partContainer.AddChild(card);
            card.Scale = Vector2.One * fit;
            card.PivotOffset = card.Size / 2;
            bool right = (index % 2 == 1) != (part == BattlePart.Body);
            float x = inset + card.Size.X / 2;
            float y = laneTop + card.Size.Y / 2 + ((index / 2) - (rows - 1) / 2f) * rowHeight * fit;
            card.Position = new Vector2(right ? partContainer.Size.X - x : x, y) - card.PivotOffset;
            string displayName = part == BattlePart.Arm && count == 2
                ? (index == 0 ? "左臂" : "右臂")
                : count > 1 ? $"{PartNames[partIndex]} {index + 1}" : PartNames[partIndex];
            card.SetMeta("fit", fit);
            var target = encounter.AddLimb(part, configuredHp, previewMissingArm && index == 1);
            var bleed = card.GetNode<BaseButton>("LimbStatuses/Bleed");
            var brokenLimb = card.GetNode<BaseButton>("MissingBadge");
            statusDisplay.RegisterBadge(bleed);
            statusDisplay.RegisterBadge(brokenLimb);
            var health = card.GetNode<BattleDamageBar>("Health/Bar");
            var label = card.GetNode<Label>("PartName");
            label.Text = displayName;
            if (count > 1 && !(part == BattlePart.Arm && count == 2))
                label.AddThemeFontSizeOverride("font_size", 30);
            var limb = new LimbCard(target, displayName, card, health, bleed, brokenLimb);
            limbs.Add(limb);
            card.Pressed += () => PrecisionAttack(limb);
            card.GuiInput += input => ShowAttackInputTip(input, isLimb: true);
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
        SetVital(playerHealthBar, player?.Hp ?? 100, player?.MaxHp ?? 100);
        SetVital(playerArmorBar, encounter.PlayerArmor, player?.MaxArmor ?? 100);
        playerArmorBar.Visible = playerArmorBar.Value > 0;
        string damageText = player == null ? "—" : $"{encounter.BaseAttackDamage:0.#}";
        randomButton.GetNode<Label>("DamageValue").Text = damageText;
        precisionButton.GetNode<Label>("DamageValue").Text = damageText;
        statusDisplay.Refresh(encounter);
    }

    private void SetVital(BattleDamageBar bar, double current, double maximum)
    {
        if (deferAttackVitals)
            return;

        bar.SetAmount(current, maximum);
        bar.GetParent().GetNode<Label>("Value").Text = $"{current:0.#} / {maximum:0.#}";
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
            chargeIcons[index].SelfModulate = count == 0 ? new Color(1, 1, 1, 0.55f) : Colors.White;
            chargeLabels[index].Text = $"{count}/{capacity}";
            chargeLabels[index].AddThemeColorOverride("font_color", count == 0 ? Red : Pale);
            cooldownLabels[index].Text = count >= capacity ? "已满" : $"◷ {session.Remaining(Parts[index])}回合";
        }
    }

    private void SetAttackAvailability(Button button, bool available)
    {
        button.Disabled = !available;
        string suffix = available ? "" : "_disabled";
        button.GetNode<TextureRect>("Symbol").SelfModulate = available ? Colors.White : new Color(1, 1, 1, 0.47f);
        button.GetNode<TextureRect>("DamageIcon").Texture = GD.Load<Texture2D>($"{ArtPath}battle_main_swords{suffix}.png");
        var muted = new Color("#98adbb");
        button.GetNode<Label>("ActionName").AddThemeColorOverride("font_color", available ? Gold : muted);
        button.GetNode<Label>("DamageValue").AddThemeColorOverride("font_color", available ? Ivory : muted);
    }

    private void RenderLimb(LimbCard limb, bool selectable)
    {
        var button = limb.Card;
        var target = limb.Target;
        bool missing = !target.Alive;
        button.Disabled = !selectable;
        button.ThemeTypeVariation = missing ? "BattlePartMissing" : selectable ? "BattlePartSelectable" : "BattlePartUnavailable";
        button.RotationDegrees = 0;
        // 残缺部位偶尔仍可用来打断行动，保留灰色卡面，用底线提示可以点选。
        button.GetNode<Control>("InterruptAccent").Visible = missing && selectable;
        statusDisplay.RefreshLimbStatuses(encounter, target, limb.Bleed, limb.BrokenLimb);
        button.GetNode<TextureRect>("Symbol").Texture = (missing ? missingIcons : partIcons)[(int)target.Part];
        button.GetNode<Label>("PartName").AddThemeColorOverride("font_color", missing ? new Color("#c2ccd2") : Ivory);
        button.GetNode<Control>("Health/EmptyTrack").Visible = missing;
        var value = button.GetNode<Label>("Health/Value");
        value.Position = new Vector2(value.Position.X, selectable ? 15 : 19);
        value.AddThemeColorOverride("font_color", missing ? new Color("#b4c1cb") : Ivory);
        SetVital(limb.Health, target.Hp, target.MaxHp);
    }

    private bool CanTarget(LimbCard limb) => session.Charges(limb.Target.Part) > 0 &&
        (limb.Target.Alive || (limb.Target.MaxHp > 0 && encounter.CanInterrupt(limb.Target.Part)));

    private void AnimateTargets()
    {
        var targets = limbs.Where(CanTarget).ToArray();
        if (targets.Length == 0)
            return;

        targetingTween = CreateTween().SetLoops();
        foreach (float angle in new[] { -5f, 5f, -5f, 5f, 0f })
        {
            targetingTween.TweenProperty(targets[0].Card, "rotation_degrees", angle, 0.12);
            foreach (var limb in targets.Skip(1))
                targetingTween.Parallel().TweenProperty(limb.Card, "rotation_degrees", angle, 0.12);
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
        backdrop.OffsetBottom += details ? 16 : -16;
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

    private void ShowAttackInputTip(InputEvent input, bool isLimb = false)
    {
        if (OverlayOpen || input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            return;

        if (WaitingForPlayerTurn)
            UIManager.Instance?.ShowCommonTips2(WaitForPlayerTurnTip, allowClickThrough: true);
        else if (isLimb && phase == Phase.Player)
            UIManager.Instance?.ShowCommonTips2(ChooseAttackModeTip, allowClickThrough: true);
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

    private void CommitAttack(string mode, LimbCard limb) => BeginResolution(ResolvePlayerAttack(mode, limb));

    private IEnumerator<double> ResolvePlayerAttack(string mode, LimbCard limb)
    {
        deferAttackVitals = true;
        var livingBeforeAttack = limbs.Where(card => card.Target.Alive).ToArray();
        var result = encounter.Attack(limb.Target);
        GD.Print($"攻击：玩家/{mode}/{limb.DisplayName}，主伤扣血 {result.MainDamageTaken:0.#}");
        PlayHitFlash(limb.Card, HitFlashTint, 1.8f, AttackHitFlashDuration);

        var brokenLimbs = livingBeforeAttack.Where(card => !card.Target.Alive).ToArray();
        foreach (var broken in brokenLimbs)
            PlayLimbBreak(broken.Card);
        if (!brokenLimbs.Contains(limb))
            ShakeHitLimb(limb.Card, LimbShakeDuration);

        double attackEffectsDuration = brokenLimbs.Length > 0 ? LimbBreakDuration : LimbShakeDuration;
        yield return attackEffectsDuration;

        resolutionEffectsTween?.CustomStep(attackEffectsDuration);
        resolutionEffectsTween = null;
        deferAttackVitals = false;
        yield return BattleDamageBar.TrailDuration;

        playerProgress = Math.Clamp(result.PlayerProgress, 0, 1);
        enemyProgress = Math.Max(0, enemyProgress - result.EnemyProgressLoss);
        phase = Phase.Advancing;
    }

    private void PlayHitFlash(Control target, Color tint, float coverage, double duration = HitFlashDuration)
    {
        if (hitFlashTexture == null)
            return;

        var targetToStage = stage.GetGlobalTransformWithCanvas().AffineInverse() * target.GetGlobalTransformWithCanvas();
        float size = Math.Min(target.Size.X, target.Size.Y) * targetToStage.X.Length() * coverage;
        Vector2 expandedScale = Vector2.One * (size / hitFlashTexture.GetWidth());
        var flash = new Sprite2D
        {
            Texture = hitFlashTexture,
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            Position = targetToStage * (target.Size / 2),
            Scale = expandedScale * 0.56f,
            Modulate = tint,
        };
        hitFlashLayer.AddChild(flash);

        var tween = GetResolutionEffectsTween();
        tween.TweenProperty(flash, "scale", expandedScale, duration)
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(flash, "modulate:a", 0f, duration - HitFlashHold)
            .SetDelay(HitFlashHold).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(flash.QueueFree)).SetDelay(duration);
    }

    private void PlayLimbBreak(Button card)
    {
        ShakeHitLimb(card, LimbBreakDuration);
        var cover = new ColorRect
        {
            Name = "LimbBreakFlash",
            Color = Colors.White,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        card.AddChild(cover);
        cover.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var tween = GetResolutionEffectsTween();
        tween.TweenProperty(cover, "modulate:a", 0f, LimbBreakDuration).SetTrans(Tween.TransitionType.Linear);
        tween.TweenCallback(Callable.From(cover.QueueFree)).SetDelay(LimbBreakDuration);
    }

    private void ShakeHitLimb(Button card, double duration)
    {
        float amplitude = 12f * (float)card.GetMeta("fit");
        float oscillations = 12f * (float)duration;
        Vector2 rest = card.Position;
        card.Position = rest + new Vector2(amplitude, 0);
        GetResolutionEffectsTween().TweenMethod(Callable.From<float>(progress =>
        {
            float offset = amplitude * (1 - progress) * Mathf.Cos(progress * Mathf.Tau * oscillations);
            card.Position = rest + new Vector2(offset, 0);
        }), 0f, 1f, duration);
    }

    private Tween GetResolutionEffectsTween()
    {
        if (resolutionEffectsTween == null)
        {
            resolutionEffectsTween = CreateTween().SetParallel();
            // 由结算时钟推进，动画和停顿使用同一倍速。
            resolutionEffectsTween.Pause();
        }
        return resolutionEffectsTween;
    }

    private void UpdateMarkers()
    {
        var bar = track.GetRect();
        float halfWidth = Mathf.Max(playerMarker.Size.X, enemyMarker.Size.X) / 2;
        float left = bar.Position.X + halfWidth + 13;
        float right = bar.End.X - halfWidth;
        // 两个头像各自跟随真实行动进度，进度相同时允许重叠。
        float heroX = Mathf.Lerp(left, right, (float)playerProgress);
        float enemyX = Mathf.Lerp(left, right, (float)enemyProgress);
        float y = bar.GetCenter().Y;
        playerMarker.Position = new Vector2(heroX, y) - playerMarker.Size / 2;
        enemyMarker.Position = new Vector2(enemyX, y) - enemyMarker.Size / 2;
    }

    private void OpenBag()
    {
        if (OverlayOpen || phase == Phase.Closed)
            return;
        if (WaitingForPlayerTurn)
        {
            UIManager.Instance?.ShowCommonTips2(WaitForPlayerTurnTip, allowClickThrough: true);
            return;
        }
        if (player == null || GameManager.Instance == null)
            return;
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
