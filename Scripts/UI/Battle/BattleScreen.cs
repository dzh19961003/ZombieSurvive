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
    private const string CourierArt = "res://Assets/Images/UI/Explore/Expedition/encounter_courier.png";
    private const string MainArt = ArtPath + "Main/";
    private const int DebugMedicineItemId = 2;
    private const double StepDelay = 1.0;
    private const double HitFlashDuration = 0.26;
    private const double HitFlashHold = 0.04;
    private const double AttackHitFlashDuration = 0.25;
    private const double EnemyPoseDuration = 0.5;
    private const double PlayerHitDuration = 0.5;
    private const double PlayerClawHold = 1.0;
    private const double PlayerClawFade = 0.25;
    private const double EnemyAttackLeadIn = 0.2;
    private const double EnemyContactDuration = 0.07;
    private const float EnemyAttackSoundStart = 0.12f;
    private const double EnemyActionInterval = 1.5;
    private const double EnemyDefeatFadeDuration = 0.6;
    private const float BackgroundOverscan = 20f;
    private const double RandomTargetHoldDuration = 0.13;
    private const double RandomTargetPulseDuration = 0.72;
    private const double EnemyBreathPeriod = 3.2;
    private const double LimbShakeDuration = 0.5;
    private const double LimbBreakDuration = 0.75;
    private static readonly Vector2 DesignSize = new(1080, 1920);
    private static readonly Vector2 PlayerClawCenter = new(540f, 852f);
    private const float PlayerClawSize = 820f;
    private static readonly Vector2 ThighUpEnemyTextureSize = new(600, 638);
    private static readonly BattlePart[] Parts = Enum.GetValues<BattlePart>();
    private static readonly string[] PartNames = { "头部", "身体", "手臂" };
    private static readonly string[] PartArt = { "head", "body", "arm" };
    private static readonly Color Gold = new("#ffd08a");
    private static readonly Color Red = new("#ff8484");
    private static readonly Color Pale = new("#d8e9f5");
    private static readonly Color Ivory = new("#fcf7e6");
    private static readonly Color HitFlashTint = new("#fff1ce");
    private static readonly Color BleedFlashTint = new("#ce3446");

    private enum Phase { Advancing, Player, Targeting, Resolving, Victory, Closed }

    private sealed record LimbCard(BattleEncounter.Limb Target, string DisplayName, Button Card,
        BattleDamageBar Health, BaseButton Bleed, BaseButton BrokenLimb, Control RandomTargetGlow);
    private static bool randomSelectionAnimationEnabled = true;
    private readonly List<LimbCard> limbs = new();
    private readonly Texture2D[] partIcons = new Texture2D[3];
    private Texture2D mirroredArmIcon;
    private static readonly Shader GrayIconShader = new()
    {
        Code = "shader_type canvas_item; void fragment() { float value = dot(COLOR.rgb, vec3(0.30, 0.60, 0.10)); COLOR.rgb = vec3(value * 0.75 + 0.09, value * 0.8 + 0.12, value * 0.88 + 0.14); }"
    };
    private readonly double[] weights = new double[3];
    private readonly int[] baseWeights = new int[3];
    private Enemy enemy;
    private BattleSession session;
    private BattleDebugLoadout debugLoadout;
    private BattleEncounter encounter;
    private Action onExit;
    internal Action OnVictory;
    private Action onDefeat;
    private PlayerManager player;
    private Control stage;
    private Vector2 stageRestPosition;
    private Control background;
    private Control backgroundTint;
    private ColorRect playerHitVignette;
    private TextureRect playerClaw;
    [Export] private Texture2D playerClawSingle;
    [Export] private Texture2D playerClawCross;
    private double playerHitRemaining;
    private double playerClawRemaining;
    private bool usingEnemyActionTiming;
    private Control partContainer;
    private Control track;
    private Control playerMarker;
    private Control enemyMarker;
    private Control enemyPresentation;
    private TextureRect enemySprite;
    private ColorRect enemyHitSlash;
    private Texture2D enemyIdleTexture;
    private Texture2D enemyAttackTexture;
    private Texture2D enemyBeHitTexture;
    private ShaderMaterial enemyBreathing;
    private double breathTime;
    private double enemyPoseRemaining;
    private Control playerHealthIcon;
    private Control playerArmorIcon;
    private BattleDamageBar playerHealthBar;
    private BattleDamageBar playerArmorBar;
    private Node2D hitFlashLayer;
    private Texture2D hitFlashTexture;
    private BattleAttackCard randomCard;
    private BattleAttackCard precisionCard;
    private AudioStreamPlayer randomTargetSound;
    private AudioStreamPlayer enemyAttackSound;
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
    private Control pulsingRandomTarget;
    private Phase phase;
    private int speed = 1;
    private bool details;
    private double playerProgress;
    private double enemyProgress;
    private double stepDelay;
    private IEnumerator<double> resolutionSteps;

    private bool OverlayOpen => bag != null || debugLoadoutPanel?.Visible == true;
    private bool WaitingForPlayerTurn => phase is Phase.Advancing or Phase.Resolving or Phase.Victory;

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

        background = GetNode<Control>("Background");
        backgroundTint = GetNode<Control>("BackgroundTint");
        playerHitVignette = GetNode<ColorRect>("PlayerHitVignette");
        playerClaw = GetNode<TextureRect>("PlayerClaw");
        foreach (Control backdrop in new[] { background, backgroundTint })
        {
            backdrop.OffsetLeft -= BackgroundOverscan;
            backdrop.OffsetTop -= BackgroundOverscan;
            backdrop.OffsetRight += BackgroundOverscan;
            backdrop.OffsetBottom += BackgroundOverscan;
        }
        stage = new Control { Name = "Stage", MouseFilter = MouseFilterEnum.Ignore, Size = DesignSize };
        var scenery = GetChildren();
        AddChild(stage);
        foreach (Node child in scenery)
        {
            if (child != background && child != backgroundTint && child != playerHitVignette && child != playerClaw)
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
        randomCard = stage.GetNode<BattleAttackCard>("RandomAttack");
        precisionCard = stage.GetNode<BattleAttackCard>("PrecisionAttack");
        randomTargetSound = stage.GetNode<AudioStreamPlayer>("RandomTargetSound");
        enemyAttackSound = stage.GetNode<AudioStreamPlayer>("EnemyAttackSound");
        speedTwo = stage.GetNode<Button>("Speed1");
        speedFour = stage.GetNode<Button>("Speed2");
        detailsToggle = stage.GetNode<Button>("DetailsToggle");
        statusDisplay = stage.GetNode<BattleStatusDisplay>("StatusDisplay");
        randomCard.ActionButton.Pressed += RandomAttack;
        randomCard.AnimationToggle.SetPressedNoSignal(randomSelectionAnimationEnabled);
        randomCard.AnimationToggle.Toggled += enabled => randomSelectionAnimationEnabled = enabled;
        precisionCard.ActionButton.Pressed += ToggleTargeting;
        speedTwo.Pressed += () => SelectSpeed(2);
        speedFour.Pressed += () => SelectSpeed(4);
        detailsToggle.Pressed += ToggleDetails;
        stage.GetNode<Button>("PlayerHUD/Backpack").Pressed += OpenBag;

        CreateReadouts();
        CreateDebugButtons();
        ConfigureEnemyHeader(preview ? "外卖员感染者" :
            string.IsNullOrWhiteSpace(enemy.Des) ? "未知丧尸" : enemy.Des);
        ConfigureEnemyPresentation(preview);
        // 以胸口为中心前扑，头顶不会蹿到行动条上方。
        enemySprite.PivotOffset = enemySprite.Size * new Vector2(0.5f, 0.35f);
        var cardScene = GD.Load<PackedScene>("res://UI/Battle/Components/BattleLimbCard.tscn");
        int[] partCounts = [Math.Max(0, enemy.HeadNum), Math.Max(0, enemy.BodyNum), Math.Max(0, enemy.ArmNum)];
        int groupedRows = partCounts.Sum(count => (count + 1) / 2);
        bool groupByPart = groupedRows <= 4;
        int rowCount = groupByPart ? groupedRows : (partCounts.Sum() + 1) / 2;
        int row = 0, firstPart = 0;
        List<double>[] hitPoints = [enemy.HeadHP, enemy.BodyHP, enemy.ArmHP];
        for (int index = 0; index < Parts.Length; index++)
        {
            AddLimbs(cardScene, Parts[index], partCounts[index], hitPoints[index], preview,
                row, firstPart, rowCount, groupByPart, partCounts is [1, 1, 2]);
            row += (partCounts[index] + 1) / 2;
            firstPart += partCounts[index];
        }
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
        if (phase is Phase.Victory or Phase.Closed)
            return;
        AdvancePlayerHit(delta);
        AdvancePlayerClaw(delta);
        if (OverlayOpen)
            return;

        double elapsed = delta * speed;
        double actionDelta = usingEnemyActionTiming ? delta : elapsed;
        AdvanceEnemyPresentation(actionDelta);
        playerHealthBar.AdvanceTrail(elapsed);
        playerArmorBar.AdvanceTrail(elapsed);
        foreach (var limb in limbs)
            limb.Health.AdvanceTrail(elapsed);
        if (resolutionEffectsTween != null && !resolutionEffectsTween.CustomStep(actionDelta))
            resolutionEffectsTween = null;

        if (phase is Phase.Player or Phase.Targeting)
            return;
        if (phase == Phase.Resolving)
        {
            stepDelay -= actionDelta;
            if (pulsingRandomTarget != null)
            {
                float progress = Mathf.Clamp((float)(1.0 - stepDelay / RandomTargetPulseDuration), 0f, 1f);
                float brightness = 0.24f + 0.76f * (0.5f + 0.5f * Mathf.Cos(3f * Mathf.Tau * progress));
                pulsingRandomTarget.SelfModulate = new Color(1f, 1f, 1f, brightness);
            }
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

        foreach (var (slot, action) in encounter.EnemyActionSteps(statusDisplay.EnemyActionOrder()))
        {
            if (action == null)
            {
                yield return StepDelay;
                continue;
            }

            usingEnemyActionTiming = true;
            double timeAfterAction = EnemyActionInterval;
            if (BattleEncounter.IsDamagingEnemyAction(action))
            {
                // 音效起头时先略微后撤。攻击图已是手伸到最前面的姿势，留到命中帧切换。
                enemyAttackSound.Play(EnemyAttackSoundStart);
                GetResolutionEffectsTween().TweenProperty(enemySprite, "scale", Vector2.One * 0.96f, EnemyAttackLeadIn)
                    .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
                yield return EnemyAttackLeadIn;
                timeAfterAction -= EnemyAttackLeadIn;
                ShowEnemyStrike();
            }

            if (encounter.ResolveEnemyAction(action))
                ShowPlayerHit(slot);

            // 从起手算起留足行动间隔，包含音效先于命中的时间。
            yield return encounter.PlayerDefeated ? Math.Max(PlayerHitDuration, playerClawRemaining) : timeAfterAction;
            usingEnemyActionTiming = false;
        }

        encounter.FinishEnemyTurn();
        enemyProgress = 0;
        phase = Phase.Advancing;
    }

    private void ShowEnemyStrike()
    {
        // 切换动作时，蓄力 Tween 可能还差一帧才结束。收手动作和抓痕共用一段新的 Tween。
        resolutionEffectsTween?.Kill();
        resolutionEffectsTween = null;
        ShowEnemyPose(enemyAttackTexture);
        enemySprite.Scale = Vector2.One * 1.065f;
        // 抓痕划开前，手保持在离玩家最近的位置。
        GetResolutionEffectsTween().TweenProperty(enemySprite, "scale", Vector2.One, EnemyPoseDuration - EnemyContactDuration)
            .SetDelay(EnemyContactDuration).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    private void ShowPlayerHit(BattleEncounter.EnemyActionSlot slot)
    {
        playerHitRemaining = PlayerHitDuration;
        playerHitVignette.Show();
        ApplyPlayerHitFeedback(0f);

        bool crossed = slot != BattleEncounter.EnemyActionSlot.BasicAttack;
        playerClaw.Texture = crossed ? playerClawCross : playerClawSingle;
        // 外卖小哥从画面左侧伸手，单向抓痕也从左上方划出。
        playerClaw.FlipH = !crossed && enemy.Image == "enemy_3";
        var sweep = (ShaderMaterial)playerClaw.Material;
        sweep.SetShaderParameter("crossed", crossed);
        sweep.SetShaderParameter("progress", 0f);
        GetResolutionEffectsTween().TweenProperty(sweep, "shader_parameter/progress", 1f, EnemyContactDuration)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        playerClaw.SelfModulate = Colors.White;
        playerClawRemaining = PlayerClawHold + PlayerClawFade;
        playerClaw.Show();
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
        stageRestPosition = (Size - DesignSize * fit) / 2;
        playerClaw.Size = Vector2.One * PlayerClawSize * fit;
        playerClaw.Position = stageRestPosition + PlayerClawCenter * fit - playerClaw.Size / 2;
        if (playerHitRemaining > 0)
            ApplyPlayerHitFeedback((float)(1 - playerHitRemaining / PlayerHitDuration));
        else
            stage.Position = stageRestPosition;
    }

    private void AdvancePlayerHit(double delta)
    {
        if (playerHitRemaining <= 0)
            return;
        playerHitRemaining -= delta;
        if (playerHitRemaining <= 0 || Mathf.IsZeroApprox(playerHitRemaining))
        {
            playerHitRemaining = 0;
            playerHitVignette.Hide();
        }
        ApplyPlayerHitFeedback((float)(1 - playerHitRemaining / PlayerHitDuration));
    }

    private void AdvancePlayerClaw(double delta)
    {
        if (playerClawRemaining <= 0)
            return;
        playerClawRemaining -= delta;
        if (playerClawRemaining <= 0 || Mathf.IsZeroApprox(playerClawRemaining))
        {
            playerClawRemaining = 0;
            playerClaw.Hide();
            return;
        }
        float opacity = (float)Math.Min(1.0, playerClawRemaining / PlayerClawFade);
        playerClaw.SelfModulate = new Color(1f, 1f, 1f, opacity);
    }

    private void ApplyPlayerHitFeedback(float progress)
    {
        float fade = 1f - progress;
        float strength = fade * fade;
        playerHitVignette.SelfModulate = new Color(1f, 1f, 1f, fade * (0.6f + 0.4f * fade));

        float angle = progress * Mathf.Tau * 4.5f;
        Vector2 displacement = new Vector2(14f * Mathf.Cos(angle), 9f * Mathf.Sin(angle * 1.15f + 0.75f))
            * (strength * Math.Min(1f, stage.Scale.X));
        stage.Position = stageRestPosition + displacement;
        background.Position = backgroundTint.Position = Vector2.One * -BackgroundOverscan + displacement;
    }

    private void CreateReadouts()
    {
        for (int index = 0; index < Parts.Length; index++)
        {
            partIcons[index] = GD.Load<Texture2D>($"{MainArt}part_{PartArt[index]}.png");
            randomCard.SetPartIcon(index, partIcons[index]);
            precisionCard.SetPartIcon(index, partIcons[index]);
        }
        mirroredArmIcon = GD.Load<Texture2D>(MainArt + "part_arm_right.png");
    }

    private void CreateDebugButtons()
    {
        if (!OS.IsDebugBuild())
            return;
        AddDebugButton("DebugExit", "调试退出", 16, CloseBattle);
        if (debugLoadout != null)
            AddDebugButton("DebugLoadout", "GM 配置", 65, OpenDebugLoadout);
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
        if (OverlayOpen || phase is Phase.Victory or Phase.Closed)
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
        RefreshTurnControls();
    }

    private void CloseDebugLoadout()
    {
        debugLoadoutPanel.Hide();
        RefreshTurnControls();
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
        int fontSize = 45;
        var font = nameLabel.GetThemeFont("font");
        int badgesWidth = level > 0 ? 64 + 52 * level : 0;
        while (fontSize > 28 && font.GetStringSize(enemyName, fontSize: fontSize).X + badgesWidth > header.Size.X - 32)
            fontSize--;
        nameLabel.AddThemeFontSizeOverride("font_size", fontSize);
        float nameWidth = Mathf.Ceil(font.GetStringSize(enemyName, fontSize: fontSize).X);
        float groupWidth = nameWidth + badgesWidth;
        float left = Mathf.Round((header.Size.X - groupWidth) / 2);
        nameLabel.Position = new Vector2(left, nameLabel.Position.Y);
        nameLabel.Size = new Vector2(nameWidth, nameLabel.Size.Y);
        var divider = header.GetNode<Control>("Divider");
        divider.Visible = level > 0;
        divider.Position = new Vector2(left + nameWidth + 28, divider.Position.Y);
        var skull = GD.Load<Texture2D>($"{ArtPath}battle_main_danger.tres");
        for (int index = 0; index < level; index++)
        {
            var badge = new TextureRect
            {
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Texture = skull,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore
            };
            header.AddChild(badge);
            badge.Position = new Vector2(left + nameWidth + 64 + index * 52, 19);
            badge.Size = new Vector2(48, 51);
        }
    }

    private void ConfigureEnemyPresentation(bool preview)
    {
        enemyPresentation = stage.GetNode<Control>("EnemyPresentation");
        enemySprite = enemyPresentation.GetNode<TextureRect>("EnemySprite");
        enemyHitSlash = enemyPresentation.GetNode<ColorRect>("HitSlash");
        if (preview || enemy.Image == "enemy_3")
            ((TextureRect)enemyMarker).Texture = GD.Load<Texture2D>(MainArt + "courier_portrait.png");
        if (preview)
        {
            enemySprite.Texture = GD.Load<Texture2D>(CourierArt);
            return;
        }
        if (string.IsNullOrWhiteSpace(enemy.Image))
            return;

        string imagePath = ArtPath + enemy.Image;
        enemyIdleTexture = LoadEnemyTexture(imagePath + ".png");
        if (enemyIdleTexture == null)
            return;

        enemyAttackTexture = LoadEnemyTexture(imagePath + "_attack.png");
        enemyBeHitTexture = LoadEnemyTexture(imagePath + "_behit.png");
        enemyBreathing = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(ArtPath + "enemy_idle_breath.gdshader")
        };
        if (enemyIdleTexture.GetSize() == ThighUpEnemyTextureSize)
        {
            // 裁切版沿用原本的显示宽度和上沿，裁口落在玩家状态栏后面。
            Vector2 fullSize = enemySprite.Size;
            float height = fullSize.X * ThighUpEnemyTextureSize.Y / ThighUpEnemyTextureSize.X;
            enemySprite.Size = new Vector2(fullSize.X, height);
            enemyBreathing.SetShaderParameter("visible_height_fraction", height / fullSize.Y);
            enemyPresentation.GetNode<TextureRect>("GroundShadow").Hide();
        }
        enemySprite.Texture = enemyIdleTexture;
        enemySprite.Material = enemyBreathing;
    }

    private static Texture2D LoadEnemyTexture(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    private void ShowEnemyPose(Texture2D texture, bool showSlash = false)
    {
        if (texture == null && !showSlash)
            return;

        if (texture != null)
        {
            enemySprite.Material = null;
            enemySprite.Texture = texture;
        }
        enemyPoseRemaining = EnemyPoseDuration;
        enemyHitSlash.Visible = showSlash;
        if (showSlash)
            SetSlashProgress(0f);
    }

    private void SetSlashProgress(float progress) =>
        ((ShaderMaterial)enemyHitSlash.Material).SetShaderParameter("progress", progress);

    private void AdvanceEnemyPresentation(double elapsed)
    {
        if (enemyPoseRemaining > 0)
        {
            enemyPoseRemaining -= elapsed;
            if (enemyPoseRemaining > 0 && !Mathf.IsZeroApprox(enemyPoseRemaining))
            {
                if (enemyHitSlash.Visible)
                    SetSlashProgress((float)(1.0 - enemyPoseRemaining / EnemyPoseDuration));
                return;
            }

            enemyPoseRemaining = 0;
            enemyHitSlash.Hide();
            if (enemyIdleTexture == null || encounter.EnemyDefeated)
                return;

            breathTime = 0;
            enemyBreathing.SetShaderParameter("breath_phase", 0f);
            enemySprite.Texture = enemyIdleTexture;
            enemySprite.Material = enemyBreathing;
        }
        if (enemyBreathing != null && enemySprite.Material == enemyBreathing)
        {
            breathTime = (breathTime + elapsed) % EnemyBreathPeriod;
            enemyBreathing.SetShaderParameter("breath_phase", (float)(breathTime / EnemyBreathPeriod));
        }
    }

    private void AddLimbs(PackedScene cardScene, BattlePart part, int count, List<double> hitPoints, bool preview,
        int firstRow, int firstPart, int rowCount, bool groupByPart, bool standardLayout)
    {
        const float top = 338, bottom = 1123, cardHeight = 155, rowGap = 45;
        float fit = Math.Min(1f, (bottom - top) / (Math.Max(1, rowCount) * (cardHeight + rowGap) - rowGap));
        float step = (bottom - top - cardHeight * fit) / Math.Max(1, rowCount - 1);
        for (int index = 0; index < count; index++)
        {
            double configuredHp = hitPoints != null && index < hitPoints.Count ? Math.Max(0, hitPoints[index]) : 0;
            var card = cardScene.Instantiate<Button>();
            card.Name = $"{part}{index + 1}";
            partContainer.AddChild(card);
            card.PivotOffset = card.Size / 2;
            card.Scale = Vector2.One * fit;
            bool right = groupByPart ? (index % 2 == 1) != (part == BattlePart.Body && count == 1)
                : (firstPart + index) % 2 == 1;
            int rowIndex = groupByPart ? firstRow + index / 2 : (firstPart + index) / 2;
            float y = standardLayout ? part switch
            {
                BattlePart.Head => 358, BattlePart.Body => 528, _ => 805
            } : top + step * rowIndex;
            float margin = standardLayout ? 49 : 36;
            float x = right ? DesignSize.X - margin - card.Size.X * fit : margin;
            card.Position = new Vector2(x, y) - card.PivotOffset * (1 - fit);
            card.GetNode<TextureRect>("Symbol").Texture = part == BattlePart.Arm && right
                ? mirroredArmIcon : partIcons[(int)part];
            string displayName = part == BattlePart.Arm && count == 2
                ? (index == 0 ? "左臂" : "右臂")
                : count > 1 ? $"{PartNames[(int)part]} {index + 1}" : PartNames[(int)part];
            card.SetMeta("fit", fit);
            var target = encounter.AddLimb(part, configuredHp, preview && part == BattlePart.Arm && index == 1);
            var bleed = card.GetNode<BaseButton>("LimbStatuses/Bleed");
            var brokenLimb = card.GetNode<BaseButton>("MissingBadge");
            statusDisplay.RegisterBadge(bleed);
            statusDisplay.RegisterBadge(brokenLimb);
            var health = card.GetNode<BattleDamageBar>("Health/Bar");
            var label = card.GetNode<Label>("PartName");
            label.Text = displayName;
            if (count > 1 && !(part == BattlePart.Arm && count == 2))
                label.AddThemeFontSizeOverride("font_size", 34);
            var limb = new LimbCard(target, displayName, card, health, bleed, brokenLimb,
                card.GetNode<Control>("RandomTargetGlow"));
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
            var weightColor = weights[index] < baseWeights[index] ? Red
                : weights[index] > baseWeights[index] ? new Color("#9ce78e") : Pale;
            randomCard.SetReadout(index, $"{shown[index]}%", $"权重 {(int)weights[index]}", weightColor);
        }
        SetVital(playerHealthBar, player?.Hp ?? 100, player?.MaxHp ?? 100);
        SetVital(playerArmorBar, encounter.PlayerArmor, player?.MaxArmor ?? 100);
        playerArmorBar.Visible = playerArmorBar.Value > 0;
        string damageText = player == null ? "—" : $"{encounter.BaseAttackDamage:0.#}";
        randomCard.SetDamage(damageText);
        precisionCard.SetDamage(damageText);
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
        bool canPick = picking && limbs.Any(CanTarget);
        if (picking && !canPick)
            phase = Phase.Player;
        randomCard.SetAvailability(!OverlayOpen && phase == Phase.Player && weights.Sum() > 0);
        randomCard.AnimationToggle.Disabled = OverlayOpen || phase is Phase.Resolving or Phase.Victory;
        precisionCard.SetAvailability(!OverlayOpen && (canPick || (phase == Phase.Player && limbs.Any(CanTarget))), canPick);
        foreach (var limb in limbs)
            RenderLimb(limb, !OverlayOpen && canPick && CanTarget(limb));
        if (canPick && !OverlayOpen)
            AnimateTargets();

        int capacity = BattleSession.Capacity(player);
        for (int index = 0; index < Parts.Length; index++)
        {
            int count = session.Charges(Parts[index]);
            string cooldown = count >= capacity ? "已满" : $"{session.Remaining(Parts[index])} 回合";
            precisionCard.SetReadout(index, $"{count}/{capacity}", cooldown, Pale, count == 0 ? Red : null);
        }
    }

    private void RenderLimb(LimbCard limb, bool selectable)
    {
        var button = limb.Card;
        var target = limb.Target;
        bool missing = !target.Alive;
        button.Disabled = !selectable;
        button.RotationDegrees = 0;
        button.ThemeTypeVariation = selectable
            ? (missing ? "BattlePartInterrupt" : "BattlePartSelectable")
            : (missing ? "BattlePartMissing" : "BattlePartUnavailable");
        button.GetNode<Control>("TargetHighlight").Visible = selectable;
        statusDisplay.RefreshLimbStatuses(encounter, target, limb.Bleed, limb.BrokenLimb);
        var symbol = button.GetNode<TextureRect>("Symbol");
        if (missing && symbol.Material == null)
            symbol.Material = new ShaderMaterial { Shader = GrayIconShader };
        else if (!missing)
            symbol.Material = null;
        button.GetNode<Label>("PartName").AddThemeColorOverride("font_color", missing ? new Color("#c2ccd2") : Ivory);
        button.GetNode<Control>("Health/EmptyTrack").Visible = missing;
        var value = button.GetNode<Label>("Health/Value");
        value.AddThemeColorOverride("font_color", missing ? new Color("#b4c1cb") : Ivory);
        SetVital(limb.Health, target.Hp, target.MaxHp);
    }

    private bool CanTarget(LimbCard limb) => session.Charges(limb.Target.Part) > 0 &&
        (limb.Target.Alive || (limb.Target.MaxHp > 0 && encounter.CanInterrupt(limb.Target.Part)));

    private void AnimateTargets()
    {
        var targets = limbs.Where(limb => !limb.Card.Disabled).ToArray();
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
        detailsToggle.Text = details ? "攻击详情 ▲" : "攻击详情 ▼";
        randomCard.ShowDetails(details);
        precisionCard.ShowDetails(details);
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
            BeginResolution(ResolvePlayerAttack(targets[Random.Shared.Next(targets.Length)], random: true));
            return;
        }
    }

    private void PrecisionAttack(LimbCard limb)
    {
        if (phase == Phase.Targeting && !OverlayOpen && CanTarget(limb) && session.TrySpend(limb.Target.Part))
            BeginResolution(ResolvePlayerAttack(limb, random: false));
    }

    private IEnumerable<double> PlayRandomTargetSelection(LimbCard target)
    {
        bool sweep = randomSelectionAnimationEnabled && limbs.Count > 1;
        if (sweep)
        {
            // 先完整轮转两圈，再停到目标。倒数三格减速，抽到第一格也有停顿感。
            const int fullRounds = 2;
            int steps = fullRounds * limbs.Count + limbs.IndexOf(target);
            double fastStep = Math.Clamp(0.52 / limbs.Count, 0.09, 0.13);
            for (int index = 0; index < steps; index++)
            {
                var glow = limbs[index % limbs.Count].RandomTargetGlow;
                ShowRandomTargetGlow(glow);
                yield return (steps - index) switch
                {
                    1 => 0.36,
                    2 => 0.24,
                    3 => 0.16,
                    _ => index == 0 ? 0.20 : fastStep
                };
                glow.Hide();
            }
        }

        var targetGlow = target.RandomTargetGlow;
        targetGlow.SelfModulate = Colors.White;
        ShowRandomTargetGlow(targetGlow);
        if (sweep)
            yield return RandomTargetHoldDuration;
        pulsingRandomTarget = targetGlow;
        yield return RandomTargetPulseDuration;
        pulsingRandomTarget = null;
        targetGlow.Hide();
        targetGlow.SelfModulate = Colors.White;
    }

    private void ShowRandomTargetGlow(Control glow)
    {
        glow.Show();
        randomTargetSound.Play();
    }

    private IEnumerator<double> ResolvePlayerAttack(LimbCard limb, bool random)
    {
        if (random)
            foreach (double delay in PlayRandomTargetSelection(limb))
                yield return delay;

        deferAttackVitals = true;
        var livingBeforeAttack = limbs.Where(card => card.Target.Alive).ToArray();
        double enemyHealthBefore = livingBeforeAttack.Sum(card => card.Target.Hp);
        var result = encounter.Attack(limb.Target);
        if (livingBeforeAttack.Sum(card => card.Target.Hp) < enemyHealthBefore)
            ShowEnemyPose(enemyBeHitTexture, showSlash: true);
        GD.Print($"攻击：玩家/{(random ? "随机" : "精准")}/{limb.DisplayName}，主伤扣血 {result.MainDamageTaken:0.#}");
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
                RefreshPlayerData();
                RefreshTurnControls();
            }
        };
        stage.AddChild(bag);
        RefreshTurnControls();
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

        phase = Phase.Victory;
        RefreshTurnControls();
        var fade = CreateTween();
        fade.TweenProperty(enemyPresentation, "modulate:a", 0f, EnemyDefeatFadeDuration)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        fade.TweenCallback(Callable.From(() =>
        {
            OnVictory?.Invoke();
            OnVictory = null;
            FinishBattle(onExit);
        }));
        return true;
    }

    private void CloseBattle()
    {
        if (phase != Phase.Victory)
            FinishBattle(onExit);
    }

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
