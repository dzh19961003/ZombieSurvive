using Godot;
using MyProject;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class BattleScreen : Control
{
    public const string ScenePath = "res://UI/Battle/BattleMain.tscn";
    private const string ArtPath = BattleEnemyArt.Directory;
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
    private const double PrecisionStrikeLeadIn = 0.28;
    private const double EnemyBreathPeriod = 3.2;
    private const double LimbShakeDuration = 0.5;
    private const double LimbBreakDuration = 0.75;
    private const float DragStartThreshold = 18f;
    private const float RandomConfirmThreshold = 145f;
    private const float RandomZeroAlphaDistance = 220f;
    private const float DisabledCardDrop = 10f;
    private const float PrecisionHitPadding = 22f;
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

    private enum Phase { Advancing, Player, Resolving, Victory, Closed }
    private enum DragKind { None, Random, Precision }

    private sealed partial class DragPromptControl : Control
    {
        private bool precision;
        private bool ready;

        public void SetState(bool precisionAttack, bool confirmed)
        {
            if (precision == precisionAttack && ready == confirmed) return;
            precision = precisionAttack;
            ready = confirmed;
            QueueRedraw();
        }

        public override void _Draw()
        {
            var amber = new Color("#ffcd49");
            var edge = ready ? amber : new Color("#7fd5f3");
            float w = Size.X, h = Size.Y;
            Vector2[] frame = [new(16, 0), new(w-16, 0), new(w, 16), new(w, h-16),
                new(w-16, h), new(16, h), new(0, h-16), new(0, 16), new(16, 0)];
            DrawColoredPolygon(frame[..^1], new Color(ready ? "#1c160bf5" : "#03141df5"));
            if (ready) DrawPolyline(frame, new Color("#ffbd3026"), 10);
            DrawPolyline(frame, edge, 3);

            string prefix = ready ? "" : precision ? "拖动箭头选择" : "向上拖动";
            string accent = ready ? (precision ? "松手确认攻击" : "松手攻击") : precision ? "攻击部位" : "随机攻击";
            string suffix = ready || precision ? "" : "一个肢体。";
            var font = GetThemeDefaultFont();
            int size = ready ? 42 : 38;
            float Width(string text) => font.GetStringSize(text, fontSize: size).X;
            float width = Width(prefix) + Width(accent) + Width(suffix);
            float x = (w - width) / 2 + (ready ? 0 : 27);
            float mid = h / 2;
            void Chevron(float center, float direction)
            {
                DrawPolyline([new(center - direction * 7, mid - 11), new(center + direction * 4, mid),
                    new(center - direction * 7, mid + 11)], amber, 5);
            }
            if (ready)
            {
                Chevron(x - 42, 1);
                Chevron(x + width + 42, -1);
            }
            else
            {
                foreach (float y in new[] { mid - 13, mid + 2 })
                    DrawPolyline([new(x-51, y+12), new(x-38, y), new(x-25, y+12)], Ivory, 5);
            }
            float baseline = mid + (font.GetAscent(size) - font.GetDescent(size)) / 2;
            void Segment(string text, Color color)
            {
                if (text.Length == 0) return;
                DrawString(font, new Vector2(x, baseline), text, fontSize: size, modulate: color);
                x += Width(text);
            }
            Segment(prefix, Ivory);
            Segment(accent, amber);
            Segment(suffix, Ivory);
        }
    }

    private sealed partial class DashedSlotControl : Control
    {
        public override void _Draw()
        {
            const float r = 16f;
            const float dash = 18f;
            const float gap = 12f;
            var color = new Color(0.45f, 0.72f, 0.88f, 0.38f);
            DrawDashedLine(new Vector2(r, 2), new Vector2(Size.X - r, 2), color, 3f, dash, gap);
            DrawDashedLine(new Vector2(r, Size.Y - 2), new Vector2(Size.X - r, Size.Y - 2), color, 3f, dash, gap);
            DrawDashedLine(new Vector2(2, r), new Vector2(2, Size.Y - r), color, 3f, dash, gap);
            DrawDashedLine(new Vector2(Size.X - 2, r), new Vector2(Size.X - 2, Size.Y - r), color, 3f, dash, gap);
        }

        private void DrawDashedLine(Vector2 a, Vector2 b, Color color, float width, float dash, float gap)
        {
            Vector2 dir = b - a;
            float len = dir.Length();
            if (len <= 0f) return;
            dir /= len;
            for (float d = 0f; d < len; d += dash + gap)
            {
                float end = Math.Min(len, d + dash);
                DrawLine(a + dir * d, a + dir * end, color, width, true);
            }
        }
    }

    private sealed partial class TargetingArrowControl : Control
    {
        private static readonly Color ArrowColor = new("#ff9e44");
        private const int RibbonSteps = 36;
        private const int HeadStart = (RibbonSteps + 1) * 2;
        private static readonly int[] Triangles = BuildTriangles();
        private readonly Vector2[] vertices = new Vector2[HeadStart + 4];
        private readonly Vector2[] leftEdge = new Vector2[RibbonSteps + 1];
        private readonly Vector2[] rightEdge = new Vector2[RibbonSteps + 1];

        // 每对相邻截面组成两个三角形，箭尖沿凹口拆分。阴影与本体共用索引。
        private static int[] BuildTriangles()
        {
            var indices = new int[(RibbonSteps + 1) * 6];
            for (int i = 0; i < RibbonSteps; i++)
            {
                int j = i * 6;
                int a = i * 2;
                indices[j] = a;
                indices[j + 1] = a + 1;
                indices[j + 2] = a + 2;
                indices[j + 3] = a + 2;
                indices[j + 4] = a + 1;
                indices[j + 5] = a + 3;
            }
            int h = HeadStart;
            int[] head = [h, h + 1, h + 2, h, h + 2, h + 3];
            head.CopyTo(indices, RibbonSteps * 6);
            return indices;
        }
        private Vector2 startPoint;
        private Vector2 endPoint;
        private bool locked;
        private bool active;

        public void SetPoints(Vector2 start, Vector2 end, bool isLocked)
        {
            startPoint = start;
            endPoint = end;
            locked = isLocked;
            active = (end - start).Length() > 16f;
            QueueRedraw();
        }

        public void ClearArrow()
        {
            active = false;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (!active)
                return;

            Vector2 delta = endPoint - startPoint;
            float dist = delta.Length();
            if (!float.IsFinite(dist) || dist < 24f)
                return;

            // 单弯平滑二次贝塞尔曲线：仅有一个自然拱起弧度，不产生 S 形折返。
            Vector2 mid = (startPoint + endPoint) * 0.5f;
            Vector2 bend = delta.X >= -60f
                ? new Vector2(-Mathf.Clamp(dist * 0.22f, 42f, 140f), -dist * 0.05f)
                : new Vector2(Mathf.Clamp(dist * 0.14f, 30f, 105f), -Mathf.Clamp(dist * 0.16f, 36f, 120f));
            // 短拖动时逐渐拉直，防止固定偏移让曲线折返、内侧边缘交叉。
            Vector2 control = mid + bend.LimitLength(dist * 0.24f) * Mathf.SmoothStep(40f, 100f, dist);

            const int samples = 48;
            var pts = new Vector2[samples + 1];
            var cumLen = new float[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float t = (float)i / samples;
                float inv = 1f - t;
                pts[i] = inv * inv * startPoint + 2f * inv * t * control + t * t * endPoint;
                cumLen[i] = i == 0 ? 0f : cumLen[i - 1] + pts[i].DistanceTo(pts[i - 1]);
            }

            float totalLen = cumLen[samples];
            float scale = Math.Min(1f, dist / 60f);
            float headLen = Mathf.Clamp(32f + dist * 0.018f, 34f, 44f) * scale;
            float headHalfW = headLen * 0.58f;
            float shaftEnd = totalLen - headLen + 10f * scale;

            // 动态下粗上细（底部宽厚稳重，向上平滑收窄衔接箭头）
            float baseHalfW = Mathf.Clamp(11f + dist * 0.012f, 12f, 18f);
            float neckHalfW = Mathf.Clamp(4.5f + dist * 0.002f, 4.5f, 6.0f);

            Vector2 SampleAt(float targetDist)
            {
                targetDist = Mathf.Clamp(targetDist, 0f, totalLen);
                int idx = Array.BinarySearch(cumLen, targetDist);
                if (idx >= 0) return pts[idx];
                int next = ~idx;
                if (next <= 0) return pts[0];
                if (next >= pts.Length) return pts[^1];
                float seg = cumLen[next] - cumLen[next - 1];
                float f = seg > 0.001f ? (targetDist - cumLen[next - 1]) / seg : 0f;
                return pts[next - 1].Lerp(pts[next], f);
            }

            for (int i = 0; i <= RibbonSteps; i++)
            {
                float u = (float)i / RibbonSteps;
                float d = u * shaftEnd;
                Vector2 p = SampleAt(d);
                Vector2 pPrev = SampleAt(Math.Max(0f, d - 3f));
                Vector2 pNext = SampleAt(Math.Min(totalLen, d + 3f));
                Vector2 tan = (pNext - pPrev).Normalized();
                if (tan.LengthSquared() < 0.001f)
                    tan = delta.Normalized();
                Vector2 normal = new(-tan.Y, tan.X);
                float halfW = Mathf.Lerp(baseHalfW, neckHalfW, Mathf.Pow(u, 0.85f)) * scale;
                vertices[2 * i] = leftEdge[i] = p + normal * halfW;
                vertices[2 * i + 1] = rightEdge[i] = p - normal * halfW;
            }

            Vector2 tipTangent = (endPoint - control).Normalized();
            if (tipTangent.LengthSquared() < 0.001f)
                tipTangent = delta.Normalized();
            Vector2 tipPerp = new(-tipTangent.Y, tipTangent.X);
            Vector2 baseCenter = endPoint - tipTangent * headLen;
            vertices[HeadStart] = endPoint;
            vertices[HeadStart + 1] = baseCenter + tipPerp * headHalfW;
            vertices[HeadStart + 2] = baseCenter + tipTangent * (8f * scale);
            vertices[HeadStart + 3] = baseCenter - tipPerp * headHalfW;

            Color fill = locked ? ArrowColor : new Color(ArrowColor.R, ArrowColor.G, ArrowColor.B, 0.94f);
            Color shadowColor = new(0.02f, 0.01f, 0.01f, 0.50f);
            var shadowOffset = new Vector2(0f, 4f);

            DrawSetTransform(shadowOffset);
            RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), Triangles, vertices, new[] { shadowColor });
            DrawSetTransform(Vector2.Zero);
            RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), Triangles, vertices, new[] { fill });

            // 沿外轮廓补一条 1.5px 抗锯齿描边，消除实心多边形在无 MSAA 渲染下的边缘阶梯锯齿
            DrawPolyline(leftEdge, fill, 1.5f, true);
            DrawPolyline(rightEdge, fill, 1.5f, true);
            DrawPolyline(new[] { endPoint, vertices[^3], vertices[^2], vertices[^1], endPoint }, fill, 1.5f, true);
        }
    }

    private sealed record LimbCard(BattleEncounter.Limb Target, string DisplayName, Button Card,
        BattleDamageBar Health, BaseButton Bleed, BaseButton BrokenLimb, Control RandomTargetGlow,
        Control ProbBadge, Label ProbText, ProgressBar Probability, Control NoChargesOverlay);
    // private static bool randomSelectionAnimationEnabled = true;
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
    private sealed class CardHandRig
    {
        public TextureRect Back;
        public TextureRect Thumb;
        public Vector2 RestPos;
        public bool IsPrecision;
        public float DragRelease;
        public float AvailabilityBlend;
        public float AttackFadeAlpha = 1f;
        public float CardFadeAlpha = 1f;
        public Vector2 AttackMotionOffset;
        public bool CardFollowsAttackOffset;
        public bool AttackHidden;
        public Tween AttackFadeTween;
    }

    private BattleAttackCard randomCard;
    private BattleAttackCard precisionCard;
    private Vector2 randomCardRestPos;
    private Vector2 precisionCardRestPos;
    private CardHandRig leftHandRig;
    private CardHandRig rightHandRig;
    private ColorRect dragMask;
    private DashedSlotControl slotPlaceholder;
    private TargetingArrowControl targetingArrow;
    private DragPromptControl dragPrompt;
    private Label turnHint;
    private Tween turnHintTween;
    private DragKind dragState;
    private BattleAttackCard pressedCard;
    private Vector2 pressStartStage;
    private bool randomDragConfirmed;
    private LimbCard hoveredPrecisionLimb;
    private Tween cardReturnTween;
    private AudioStreamPlayer randomTargetSound;
    private AudioStreamPlayer enemyAttackSound;
    private AudioStreamPlayer playerHitSound;
    private AudioStreamPlayer boneBreakSound;
    private Button speedTwo;
    private Button speedFour;
    private BattleStatusDisplay statusDisplay;
    private Control debugLoadoutPanel;
    private BagUI bag;
    private GameManager.Weather weather;
    private int temporaryMedicineId;
    private bool usedItemThisTurn;
    private bool deferAttackVitals;
    private Tween targetingTween;
    private Tween resolutionEffectsTween;
    private Control pulsingRandomTarget;
    private Phase phase;
    private int speed = 1;
    private double playerProgress;
    private double enemyProgress;
    private double stepDelay;
    private IEnumerator<double> resolutionSteps;

    private bool OverlayOpen => bag != null || debugLoadoutPanel?.Visible == true;
    private bool WaitingForPlayerTurn => phase is Phase.Advancing or Phase.Resolving or Phase.Victory;

    internal void Initialize(Enemy enemyData, BattleSession battleSession, Action returnToExplore,
        BattleDebugLoadout loadout = null, Action returnAfterDefeat = null, GameManager.Weather battleWeather = GameManager.Weather.Sunny)
    {
        enemy = enemyData;
        session = battleSession;
        onExit = returnToExplore;
        onDefeat = returnAfterDefeat;
        debugLoadout = loadout;
        weather = battleWeather;
        temporaryMedicineId = loadout != null ? DebugMedicineItemId : 0;
    }

    internal void UseBaseStairwellBackground()
    {
        var texture = GD.Load<Texture2D>(ArtPath + "battle_main_base_stairwell.png");
        if (texture != null)
            GetNode<TextureRect>("Background").Texture = texture;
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
        encounter = new BattleEncounter(player, enemy, debugLoadout, weather);
        session.BattleStarted(player, encounter.OpeningHeadCharges, encounter.HeadCooldownReduction);

        background = GetNode<Control>("Background");
        playerHitVignette = GetNode<ColorRect>("PlayerHitVignette");
        playerClaw = GetNode<TextureRect>("PlayerClaw");
        background.OffsetLeft -= BackgroundOverscan;
        background.OffsetTop -= BackgroundOverscan;
        background.OffsetRight += BackgroundOverscan;
        background.OffsetBottom += BackgroundOverscan;
        stage = new Control { Name = "Stage", MouseFilter = MouseFilterEnum.Ignore, Size = DesignSize };
        var scenery = GetChildren();
        AddChild(stage);
        foreach (Node child in scenery)
        {
            if (child != background && child != playerHitVignette && child != playerClaw)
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
        randomCardRestPos = randomCard.Position;
        precisionCardRestPos = precisionCard.Position;
        leftHandRig = CreateHandRig("LeftHandBack", "LeftHandThumb", isPrecision: false);
        rightHandRig = CreateHandRig("RightHandBack", "RightHandThumb", isPrecision: true);
        randomTargetSound = stage.GetNode<AudioStreamPlayer>("RandomTargetSound");
        enemyAttackSound = stage.GetNode<AudioStreamPlayer>("EnemyAttackSound");
        playerHitSound = AddImpactSound("PlayerHitSound", "battle_hit_club");
        boneBreakSound = AddImpactSound("BoneBreakSound", "battle_bone_break");
        speedTwo = stage.GetNode<Button>("Speed1");
        speedFour = stage.GetNode<Button>("Speed2");
        statusDisplay = stage.GetNode<BattleStatusDisplay>("StatusDisplay");
        randomCard.PressStarted += OnCardPressStarted;
        precisionCard.PressStarted += OnCardPressStarted;
        // randomCard.AnimationToggle.SetPressedNoSignal(randomSelectionAnimationEnabled);
        // randomCard.AnimationToggle.Toggled += enabled => randomSelectionAnimationEnabled = enabled;
        speedTwo.Pressed += () => SelectSpeed(2);
        speedFour.Pressed += () => SelectSpeed(4);
        stage.GetNode<Button>("PlayerHUD/Backpack").Pressed += OpenBag;
        CreateDragOverlays();

        CreateReadouts();
        CreateDebugButtons();
        ConfigureEnemyHeader(preview ? "外卖员感染者" : BattleEnemyArt.DisplayName(enemy));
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
        AdvanceCardHands(0.0, snap: true);
    }

    public override void _Process(double delta)
    {
        if (phase is Phase.Victory or Phase.Closed)
            return;
        AdvancePlayerHit(delta);
        AdvancePlayerClaw(delta);
        if (OverlayOpen)
            return;

        AdvanceCardHands(delta);

        double elapsed = delta * speed;
        double actionDelta = usingEnemyActionTiming ? delta : elapsed;
        AdvanceEnemyPresentation(actionDelta);
        playerHealthBar.AdvanceTrail(elapsed);
        playerArmorBar.AdvanceTrail(elapsed);
        foreach (var limb in limbs)
            limb.Health.AdvanceTrail(elapsed);
        if (resolutionEffectsTween != null && !resolutionEffectsTween.CustomStep(actionDelta))
            resolutionEffectsTween = null;

        if (phase == Phase.Player)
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
            bool limbBroken = false;
            foreach (var target in encounter.ResolveEnemyStatus(status))
            {
                limbBroken |= !target.Alive;
                PlayHitFlash(limbs.Find(limb => limb.Target == target).Card, BleedFlashTint, 0.72f);
            }
            if (limbBroken && boneBreakSound.Stream != null)
                boneBreakSound.Play();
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
        background.Position = Vector2.One * -BackgroundOverscan + displacement;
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
        int level = BattleEnemyArt.ThreatLevel(enemy);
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
        for (int index = 0; index < level; index++)
        {
            var badge = BattleEnemyArt.CreateSkull();
            header.AddChild(badge);
            badge.Position = new Vector2(left + nameWidth + 64 + index * 52, 19);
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
        enemyIdleTexture = BattleEnemyArt.Pose(enemy);
        if (enemyIdleTexture == null)
            return;

        enemyAttackTexture = BattleEnemyArt.Pose(enemy, "_attack");
        enemyBeHitTexture = BattleEnemyArt.Pose(enemy, "_behit");
        enemyBreathing = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(ArtPath + "enemy_idle_breath.gdshader")
        };
        if (enemy.Image == "enemy_8")
        {
            // 怪异游客待机图中嘴角的位置和黏液长度，单位为贴图像素。
            enemyBreathing.SetShaderParameter("drool", new Vector3(301, 128, 88));
        }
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
        const float top = 338, bottom = 968, cardHeight = 180, rowGap = 45;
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
                BattlePart.Head => 366, BattlePart.Body => 496, _ => 760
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
                card.GetNode<Control>("RandomTargetGlow"),
                card.GetNode<Control>("ProbBadge"),
                card.GetNode<Label>("ProbBadge/Caption/Text"),
                card.GetNode<ProgressBar>("ProbBadge/Gauge"),
                card.GetNode<Control>("NoChargesOverlay"));
            limbs.Add(limb);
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
            randomCard.SetReadout(index, $"{shown[index]}%", $"权重{(int)weights[index]}", weightColor);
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

    private void CreateDragOverlays()
    {
        dragMask = new ColorRect
        {
            Name = "DragMask",
            Size = DesignSize,
            Color = new Color(0f, 0f, 0f, 0.68f),
            ZIndex = 20,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        stage.AddChild(dragMask);

        slotPlaceholder = new DashedSlotControl
        {
            Name = "CardSlotPlaceholder",
            Position = randomCardRestPos,
            Size = randomCard.Size,
            ZIndex = 21,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        stage.AddChild(slotPlaceholder);

        targetingArrow = new TargetingArrowControl
        {
            Name = "TargetingArrow",
            Size = DesignSize,
            ZIndex = 30,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        stage.AddChild(targetingArrow);

        dragPrompt = new DragPromptControl
        {
            Name = "DragPrompt",
            Position = new Vector2(180, 1018),
            Size = new Vector2(720, 70),
            ZIndex = 32,
            MouseFilter = MouseFilterEnum.Ignore,
            Visible = false,
        };
        stage.AddChild(dragPrompt);

        turnHint = new Label
        {
            Name = "TurnHint",
            Text = "选择攻击方式向上拖动",
            Position = new Vector2(40f, 1084f),
            Size = new Vector2(1000f, 52f),
            ZIndex = 4,
            MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = false,
        };
        turnHint.AddThemeFontSizeOverride("font_size", 30);
        turnHint.AddThemeColorOverride("font_color", new Color("#e6f2fa"));
        turnHint.AddThemeColorOverride("font_shadow_color", new Color(0.01f, 0.03f, 0.06f, 0.9f));
        turnHint.AddThemeConstantOverride("shadow_offset_x", 2);
        turnHint.AddThemeConstantOverride("shadow_offset_y", 2);
        turnHint.AddThemeColorOverride("font_outline_color", new Color(0.01f, 0.04f, 0.07f, 0.85f));
        turnHint.AddThemeConstantOverride("outline_size", 4);
        stage.AddChild(turnHint);
    }

    private void UpdateTurnHint()
    {
        bool shouldShow = !OverlayOpen && phase == Phase.Player && dragState == DragKind.None
            && (randomCard.IsAvailable || precisionCard.IsAvailable);
        if (!shouldShow)
        {
            turnHintTween?.Kill();
            turnHintTween = null;
            turnHint.Hide();
            return;
        }
        if (turnHint.Visible && turnHintTween != null)
            return;

        turnHint.Modulate = new Color(1f, 1f, 1f, 0.35f);
        turnHint.Show();
        turnHintTween?.Kill();
        turnHintTween = CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        turnHintTween.TweenProperty(turnHint, "modulate:a", 0.96f, 0.95);
        turnHintTween.TweenProperty(turnHint, "modulate:a", 0.24f, 0.95);
    }

    private void RefreshTurnControls()
    {
        if (OverlayOpen || phase != Phase.Player)
            CancelDrag(animateReturn: false);

        targetingTween?.Kill();
        targetingTween = null;

        bool randomAvailable = !OverlayOpen && phase == Phase.Player && weights.Sum() > 0;
        bool precisionAvailable = !OverlayOpen && phase == Phase.Player && limbs.Any(CanTarget);
        randomCard.SetAvailability(randomAvailable);
        // randomCard.AnimationToggle.Disabled = OverlayOpen || phase is Phase.Resolving or Phase.Victory;
        precisionCard.SetAvailability(precisionAvailable);

        if (dragState == DragKind.None)
        {
            if (leftHandRig == null || (!leftHandRig.AttackHidden && !leftHandRig.CardFollowsAttackOffset))
            {
                cardReturnTween?.Kill();
                cardReturnTween = null;
                randomCard.Position = randomCardRestPos + new Vector2(0, randomAvailable ? 0 : DisabledCardDrop);
                randomCard.RotationDegrees = 0f;
                randomCard.Modulate = new Color(1f, 1f, 1f, leftHandRig?.CardFadeAlpha ?? 1f);
                randomCard.ZIndex = 0;
            }
            if (rightHandRig == null || (!rightHandRig.AttackHidden && !rightHandRig.CardFollowsAttackOffset))
            {
                precisionCard.Position = precisionCardRestPos + new Vector2(0, precisionAvailable ? 0 : DisabledCardDrop);
                precisionCard.RotationDegrees = 0f;
                precisionCard.Modulate = new Color(1f, 1f, 1f, rightHandRig?.CardFadeAlpha ?? 1f);
                precisionCard.ZIndex = 0;
            }
        }

        UpdateTurnHint();

        foreach (var limb in limbs)
            RenderLimb(limb, selectable: false);

        int capacity = BattleSession.Capacity(player);
        for (int index = 0; index < Parts.Length; index++)
        {
            int count = session.Charges(Parts[index]);
            string cooldown = count >= capacity ? "已满" : $"{session.Remaining(Parts[index])}回合";
            precisionCard.SetReadout(index, $"{count}/{capacity}", cooldown, Pale, count == 0 ? Red : null);
            precisionCard.SetPrecisionChargeDots(index, count, capacity);
        }
    }

    private void RenderLimb(LimbCard limb, bool selectable)
    {
        var button = limb.Card;
        var target = limb.Target;
        bool missing = !target.Alive;
        button.Disabled = !selectable;
        button.RotationDegrees = 0;
        button.ZIndex = 0;
        button.SelfModulate = Colors.White;
        button.GetNode<Control>("Health").Show();
        button.ThemeTypeVariation = selectable
            ? (missing ? "BattlePartInterrupt" : "BattlePartSelectable")
            : (missing ? "BattlePartMissing" : "BattlePartUnavailable");
        button.GetNode<Control>("TargetHighlight").Visible = selectable;
        limb.ProbBadge.Hide();
        limb.NoChargesOverlay.Hide();
        if (phase != Phase.Resolving)
            limb.RandomTargetGlow.Hide();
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

    private void SetLimbHoverHighlight(LimbCard limb, bool hovered)
    {
        if (limb == null)
            return;
        bool missing = !limb.Target.Alive;
        var button = limb.Card;
        button.ThemeTypeVariation = hovered
            ? (missing ? "BattlePartInterrupt" : "BattlePartSelectable")
            : (missing ? "BattlePartMissing" : "BattlePartUnavailable");
        button.GetNode<Control>("TargetHighlight").Visible = hovered;
        button.RotationDegrees = 0f;
    }

    private void AnimateSingleTarget(LimbCard limb)
    {
        targetingTween?.Kill();
        targetingTween = null;
        if (limb == null)
            return;

        targetingTween = CreateTween().SetLoops();
        foreach (float angle in new[] { -5f, 5f, -5f, 5f, 0f })
            targetingTween.TweenProperty(limb.Card, "rotation_degrees", angle, 0.12);
        targetingTween.TweenInterval(0.19);
    }

    private Vector2 ToStagePoint(Vector2 globalPosition) =>
        stage.GetGlobalTransformWithCanvas().AffineInverse() * globalPosition;

    private Rect2 GetLimbStageRect(LimbCard limb)
    {
        float fit = (float)limb.Card.GetMeta("fit");
        Vector2 visualSize = limb.Card.Size * fit;
        Vector2 topLeft = limb.Card.Position + limb.Card.PivotOffset * (1f - fit);
        return new Rect2(topLeft, visualSize);
    }

    private void OnCardPressStarted(BattleAttackCard card, Vector2 globalPosition)
    {
        if (OverlayOpen || phase is Phase.Victory or Phase.Closed || dragState != DragKind.None)
            return;

        statusDisplay.CloseDetails();
        cardReturnTween?.Kill();
        cardReturnTween = null;
        pressedCard = card;
        pressStartStage = ToStagePoint(globalPosition);
    }

    public override void _Input(InputEvent input)
    {
        if (pressedCard == null)
            return;

        if (input is InputEventMouseMotion motion)
        {
            Vector2 stagePos = ToStagePoint(motion.GlobalPosition);
            if (dragState == DragKind.None)
            {
                if ((stagePos - pressStartStage).Length() >= DragStartThreshold && pressedCard.IsAvailable)
                    BeginDrag(pressedCard, stagePos);
            }
            else if (dragState == DragKind.Random)
            {
                UpdateRandomDrag(stagePos);
            }
            else if (dragState == DragKind.Precision)
            {
                UpdatePrecisionDrag(stagePos);
            }
        }
        else if (input is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left } release)
        {
            Vector2 stagePos = ToStagePoint(release.GlobalPosition);
            var card = pressedCard;
            pressedCard = null;

            if (dragState == DragKind.None)
            {
                if ((stagePos - pressStartStage).Length() < 36f)
                    card.ToggleDetails();
            }
            else if (dragState == DragKind.Random)
            {
                bool confirmed = randomDragConfirmed;
                if (confirmed)
                {
                    Vector2 releasePos = randomCard.Position;
                    float releaseAlpha = randomCard.Modulate.A;
                    EndDragVisuals(animateRandomReturn: false);
                    randomCard.Position = releasePos;
                    randomCard.RotationDegrees = 0f;
                    randomCard.Modulate = new Color(1f, 1f, 1f, releaseAlpha);
                    randomCard.ZIndex = 0;
                    RandomAttack();
                    if (phase == Phase.Player)
                    {
                        randomCard.Position = randomCardRestPos;
                        randomCard.Modulate = Colors.White;
                    }
                }
                else
                {
                    EndDragVisuals(animateRandomReturn: true);
                }
            }
            else if (dragState == DragKind.Precision)
            {
                var target = hoveredPrecisionLimb;
                Vector2 releasePos = precisionCard.Position;
                EndDragVisuals(animateRandomReturn: false);
                if (target != null)
                {
                    precisionCard.Position = releasePos;
                    PrecisionAttack(target);
                    if (phase == Phase.Player)
                        precisionCard.Position = precisionCardRestPos;
                }
            }
        }
    }

    private void BeginDrag(BattleAttackCard card, Vector2 stagePos)
    {
        if (card.ShowingDetails)
            card.SetDetailsVisible(false, animate: false);

        dragMask.Show();
        dragPrompt.Show();

        if (!card.IsPrecision)
        {
            dragState = DragKind.Random;
            UpdateTurnHint();
            randomDragConfirmed = false;
            slotPlaceholder.Position = randomCardRestPos;
            slotPlaceholder.Show();
            randomCard.ZIndex = 28;
            randomCard.SetDraggingVisual(true);
            randomCard.SetArmedGlow(true, strong: false);

            UpdateLimbProbabilityBadges();
            foreach (var limb in limbs)
            {
                if (limb.Target.Alive)
                {
                    limb.Card.ZIndex = 24;
                    limb.Card.GetNode<Control>("Health").Hide();
                    limb.ProbBadge.Show();
                }
                else
                {
                    limb.Card.ZIndex = 0;
                    limb.ProbBadge.Hide();
                }
                limb.RandomTargetGlow.Hide();
            }

            UpdateRandomDrag(stagePos);
        }
        else
        {
            dragState = DragKind.Precision;
            UpdateTurnHint();
            hoveredPrecisionLimb = null;
            precisionCard.ZIndex = 28;
            precisionCard.Position = precisionCardRestPos + new Vector2(0, -12f);
            precisionCard.SetDraggingVisual(true);
            precisionCard.SetArmedGlow(true, strong: false);
            targetingArrow.Show();

            foreach (var limb in limbs)
            {
                if (CanTarget(limb))
                {
                    limb.Card.ZIndex = 25;
                    limb.NoChargesOverlay.Hide();
                    SetLimbHoverHighlight(limb, false);
                }
                else
                {
                    limb.Card.ZIndex = 0;
                    limb.NoChargesOverlay.Visible = limb.Target.Alive;
                }
            }

            UpdatePrecisionDrag(stagePos);
        }
    }

    private void UpdateLimbProbabilityBadges()
    {
        double total = weights.Sum();
        foreach (var limb in limbs)
        {
            if (!limb.Target.Alive)
                continue;
            int partIdx = (int)limb.Target.Part;
            int aliveOfPart = limbs.Count(other => other.Target.Part == limb.Target.Part && other.Target.Alive);
            double limbProb = total > 0 && aliveOfPart > 0
                ? 100.0 * (weights[partIdx] / aliveOfPart) / total
                : 0.0;
            int shownPct = limbProb > 0 ? Math.Max(1, (int)Math.Floor(limbProb + 1e-6)) : 0;
            limb.ProbText.Text = $"{shownPct}%";
            limb.Probability.Value = limbProb;
        }
    }

    private void UpdateRandomDrag(Vector2 stagePos)
    {
        Vector2 delta = stagePos - pressStartStage;
        // 锁定 X 轴仅向正上方移动，避免给玩家“可拖到特定肢体”的错觉。
        float targetY = Math.Min(randomCardRestPos.Y + 24f, randomCardRestPos.Y + delta.Y);
        randomCard.Position = new Vector2(randomCardRestPos.X, targetY);
        randomCard.RotationDegrees = 0f;

        float upDrag = Math.Max(0f, pressStartStage.Y - stagePos.Y);
        float alpha = Mathf.Lerp(1.0f, 0.0f, Mathf.Clamp(upDrag / RandomZeroAlphaDistance, 0f, 1f));
        randomCard.Modulate = new Color(1f, 1f, 1f, alpha);

        bool confirmed = upDrag >= RandomConfirmThreshold;
        if (confirmed != randomDragConfirmed)
        {
            randomDragConfirmed = confirmed;
            randomCard.SetArmedGlow(true, strong: confirmed);
            foreach (var limb in limbs)
                if (limb.Target.Alive)
                    limb.RandomTargetGlow.Visible = confirmed;
        }

        dragPrompt.SetState(false, confirmed);
    }

    private void UpdatePrecisionDrag(Vector2 stagePos)
    {
        LimbCard hit = null;
        foreach (var limb in limbs)
        {
            if (!CanTarget(limb))
                continue;
            if (GetLimbStageRect(limb).Grow(PrecisionHitPadding).HasPoint(stagePos))
            {
                hit = limb;
                break;
            }
        }

        if (hit != hoveredPrecisionLimb)
        {
            if (hoveredPrecisionLimb != null)
                SetLimbHoverHighlight(hoveredPrecisionLimb, false);
            hoveredPrecisionLimb = hit;
            if (hoveredPrecisionLimb != null)
            {
                SetLimbHoverHighlight(hoveredPrecisionLimb, true);
                AnimateSingleTarget(hoveredPrecisionLimb);
            }
            else
            {
                targetingTween?.Kill();
                targetingTween = null;
            }
        }

        Vector2 arrowStart = precisionCard.Position + new Vector2(precisionCard.Size.X * 0.5f, 8f);
        Vector2 arrowEnd = hoveredPrecisionLimb != null
            ? ComputeLimbBorderAimPoint(GetLimbStageRect(hoveredPrecisionLimb), arrowStart)
            : stagePos;
        targetingArrow.SetPoints(arrowStart, arrowEnd, isLocked: hoveredPrecisionLimb != null);
        precisionCard.SetArmedGlow(true, strong: hoveredPrecisionLimb != null);

        dragPrompt.SetState(true, hoveredPrecisionLimb != null);
    }

    private static Vector2 ComputeLimbBorderAimPoint(Rect2 rect, Vector2 from)
    {
        Vector2 center = rect.GetCenter();
        Vector2 dir = from - center;
        if (dir.LengthSquared() < 1f)
            return center;
        float halfW = rect.Size.X * 0.5f + 4f;
        float halfH = rect.Size.Y * 0.5f + 4f;
        float tx = Math.Abs(dir.X) > 0.001f ? halfW / Math.Abs(dir.X) : float.MaxValue;
        float ty = Math.Abs(dir.Y) > 0.001f ? halfH / Math.Abs(dir.Y) : float.MaxValue;
        return center + dir * Math.Min(tx, ty);
    }

    private void EndDragVisuals(bool animateRandomReturn)
    {
        dragState = DragKind.None;
        randomDragConfirmed = false;
        hoveredPrecisionLimb = null;
        targetingTween?.Kill();
        targetingTween = null;

        dragMask.Hide();
        slotPlaceholder.Hide();
        targetingArrow.ClearArrow();
        targetingArrow.Hide();
        dragPrompt.Hide();

        randomCard.SetDraggingVisual(false);
        precisionCard.SetDraggingVisual(false);
        randomCard.SetArmedGlow(false);
        precisionCard.SetArmedGlow(false);
        precisionCard.ZIndex = 0;
        precisionCard.Position = precisionCardRestPos + new Vector2(0, precisionCard.IsAvailable ? 0 : DisabledCardDrop);

        foreach (var limb in limbs)
            RenderLimb(limb, selectable: false);

        if (animateRandomReturn)
        {
            Vector2 dest = randomCardRestPos + new Vector2(0, randomCard.IsAvailable ? 0 : DisabledCardDrop);
            cardReturnTween?.Kill();
            cardReturnTween = CreateTween().SetParallel();
            cardReturnTween.TweenProperty(randomCard, "position", dest, 0.18)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            cardReturnTween.TweenProperty(randomCard, "rotation_degrees", 0f, 0.18)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            cardReturnTween.TweenProperty(randomCard, "modulate:a", 1f, 0.18)
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            cardReturnTween.Chain().TweenCallback(Callable.From(() =>
            {
                randomCard.ZIndex = 0;
                cardReturnTween = null;
            }));
        }
        else
        {
            randomCard.Modulate = Colors.White;
            randomCard.ZIndex = 0;
        }

        UpdateTurnHint();
    }

    private CardHandRig CreateHandRig(string backNode, string thumbNode, bool isPrecision)
    {
        var back = stage.GetNodeOrNull<TextureRect>(backNode);
        var thumb = stage.GetNodeOrNull<TextureRect>(thumbNode);
        if (back == null || thumb == null)
            return null;

        // 前景拇指层与底层完整手共用完全一致的尺寸、坐标和旋转枢轴，保证零缝隙严丝合缝。
        thumb.Position = back.Position;
        thumb.Size = back.Size;
        thumb.PivotOffset = back.PivotOffset;
        return new CardHandRig
        {
            Back = back,
            Thumb = thumb,
            RestPos = back.Position,
            IsPrecision = isPrecision,
        };
    }

    private void AdvanceCardHands(double delta, bool snap = false)
    {
        UpdateSingleHand(leftHandRig, randomCard, randomCardRestPos, delta, snap);
        UpdateSingleHand(rightHandRig, precisionCard, precisionCardRestPos, delta, snap);
    }

    private void UpdateSingleHand(CardHandRig rig, BattleAttackCard card, Vector2 cardRestPos, double delta, bool snap)
    {
        if (rig == null || card == null)
            return;

        float dt = (float)delta;
        float blend = snap ? 1f : Math.Min(1f, dt * 14f);
        float inward = rig.IsPrecision ? -1f : 1f;

        bool draggingRandom = !rig.IsPrecision && dragState == DragKind.Random;
        bool draggingPrecision = rig.IsPrecision && dragState == DragKind.Precision;

        float targetRelease = draggingRandom ? 1f : 0f;
        rig.DragRelease = snap ? targetRelease : Mathf.Lerp(rig.DragRelease, targetRelease, Math.Min(1f, dt * 12f));

        float targetAvail = card.IsAvailable ? 1f : 0f;
        rig.AvailabilityBlend = snap ? targetAvail : Mathf.Lerp(rig.AvailabilityBlend, targetAvail, Math.Min(1f, dt * 10f));

        // 无论可用还是双卡灰态，手部都紧随卡牌做完全一致的轻柔同步移动；随机卡向上拖出时手稳稳留在原位略微放松。
        float baseDropY = rig.AttackHidden || card.IsAvailable ? 0f : DisabledCardDrop;
        float cardDropY = draggingRandom
            ? 6f * rig.DragRelease
            : (rig.CardFollowsAttackOffset ? baseDropY : Mathf.Clamp(card.Position.Y - cardRestPos.Y, -16f, DisabledCardDrop + 6f));
        float bobY = draggingRandom ? 0f : card.VisualBobOffset.Y * 0.94f;
        float swayDeg = draggingRandom || draggingPrecision ? 0f : card.VisualSwayDegrees;

        float targetHandX = -swayDeg * 1.1f - inward * (card.HoverAmount * 4.5f) - inward * (rig.DragRelease * 4.0f);
        float targetHandY = cardDropY + bobY + (draggingPrecision ? 2f : 0f);
        float targetHandRot = swayDeg * 0.90f - inward * (rig.DragRelease * 2.0f);

        Vector2 targetPos = rig.RestPos + new Vector2(targetHandX, targetHandY) + rig.AttackMotionOffset;
        if (snap || rig.AttackFadeTween != null)
        {
            rig.Back.Position = targetPos;
            rig.Back.RotationDegrees = targetHandRot;
        }
        else
        {
            rig.Back.Position = rig.Back.Position.Lerp(targetPos, blend);
            rig.Back.RotationDegrees = Mathf.Lerp(rig.Back.RotationDegrees, targetHandRot, blend);
        }

        // 前景拇指覆层与完整手 1:1 严格锁死，彻底杜绝接缝与错位。
        rig.Thumb.Position = rig.Back.Position;
        rig.Thumb.RotationDegrees = rig.Back.RotationDegrees;

        Color dimmed = new(0.80f, 0.84f, 0.90f, 1f);
        Color handTint = dimmed.Lerp(Colors.White, rig.AvailabilityBlend);
        handTint.A = rig.AttackFadeAlpha;
        rig.Back.Modulate = handTint;
        rig.Thumb.Modulate = handTint;

        if (rig.CardFollowsAttackOffset && !draggingRandom && !draggingPrecision && (rig.IsPrecision || cardReturnTween == null))
            card.Position = cardRestPos + new Vector2(0f, baseDropY) + rig.AttackMotionOffset;

        if (!draggingRandom && (rig.IsPrecision || cardReturnTween == null))
            card.Modulate = new Color(1f, 1f, 1f, rig.CardFadeAlpha);
    }

    private void BeginAttackCardFadeOut(bool isPrecision)
    {
        CardHandRig rig = isPrecision ? rightHandRig : leftHandRig;
        BattleAttackCard card = isPrecision ? precisionCard : randomCard;
        Vector2 cardRestPos = isPrecision ? precisionCardRestPos : randomCardRestPos;
        if (rig == null || card == null)
            return;

        if (!isPrecision)
        {
            cardReturnTween?.Kill();
            cardReturnTween = null;
        }

        rig.AttackFadeTween?.Kill();
        rig.AttackHidden = true;
        card.MouseFilter = MouseFilterEnum.Ignore;

        float startHandAlpha = rig.AttackFadeAlpha;
        float startCardAlpha = card.Modulate.A;
        rig.CardFadeAlpha = startCardAlpha;

        // 精准卡从举起位随右手一同向前上方挥出淡去；随机卡已上拖透明，仅由左手挥出淡去。
        Vector2 startOffset = isPrecision ? card.Position - cardRestPos : Vector2.Zero;
        Vector2 lungeOffset = isPrecision ? new Vector2(-26f, -86f) : new Vector2(22f, -64f);
        rig.CardFollowsAttackOffset = isPrecision;
        rig.AttackMotionOffset = startOffset;

        double duration = (isPrecision ? 0.16 : 0.18) / Math.Max(1, speed);
        var tween = CreateTween();
        rig.AttackFadeTween = tween;
        tween.TweenMethod(Callable.From<float>(t =>
        {
            rig.AttackFadeAlpha = Mathf.Lerp(startHandAlpha, 0f, t);
            rig.CardFadeAlpha = Mathf.Lerp(startCardAlpha, 0f, t);
            rig.AttackMotionOffset = startOffset.Lerp(lungeOffset, t);
        }), 0f, 1f, duration).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(() =>
        {
            rig.AttackFadeAlpha = 0f;
            rig.CardFadeAlpha = 0f;
            rig.AttackMotionOffset = lungeOffset;
            rig.CardFollowsAttackOffset = false;
            card.Position = cardRestPos + new Vector2(0, card.IsAvailable ? 0 : DisabledCardDrop);
            card.RotationDegrees = 0f;
            card.ZIndex = 0;
            rig.AttackFadeTween = null;
        }));
    }

    private void BeginAttackCardFadeIn(bool isPrecision)
    {
        CardHandRig rig = isPrecision ? rightHandRig : leftHandRig;
        BattleAttackCard card = isPrecision ? precisionCard : randomCard;
        Vector2 cardRestPos = isPrecision ? precisionCardRestPos : randomCardRestPos;
        if (rig == null || card == null)
            return;

        rig.AttackFadeTween?.Kill();
        rig.AttackHidden = false;
        rig.CardFollowsAttackOffset = true;
        card.RotationDegrees = 0f;
        card.ZIndex = 0;
        card.MouseFilter = MouseFilterEnum.Stop;

        float startHandAlpha = rig.AttackFadeAlpha;
        float startCardAlpha = rig.CardFadeAlpha;
        Vector2 retractStart = isPrecision ? new Vector2(24f, 64f) : new Vector2(-24f, 64f);
        rig.AttackMotionOffset = retractStart;

        double duration = 0.30 / Math.Max(1, speed);
        var tween = CreateTween();
        rig.AttackFadeTween = tween;
        tween.TweenMethod(Callable.From<float>(t =>
        {
            rig.AttackFadeAlpha = Mathf.Lerp(startHandAlpha, 1f, t);
            rig.CardFadeAlpha = Mathf.Lerp(startCardAlpha, 1f, t);
            rig.AttackMotionOffset = retractStart.Lerp(Vector2.Zero, t);
        }), 0f, 1f, duration).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() =>
        {
            rig.AttackFadeAlpha = 1f;
            rig.CardFadeAlpha = 1f;
            rig.AttackMotionOffset = Vector2.Zero;
            rig.CardFollowsAttackOffset = false;
            card.Position = cardRestPos + new Vector2(0, card.IsAvailable ? 0 : DisabledCardDrop);
            rig.AttackFadeTween = null;
        }));
    }

    private void CancelDrag(bool animateReturn)
    {
        pressedCard = null;
        if (dragState != DragKind.None)
            EndDragVisuals(animateReturn);
    }

    private void SelectSpeed(int requested)
    {
        speed = speed == requested ? 1 : requested;
        speedTwo.Modulate = speed == 2 ? Gold : Colors.White;
        speedFour.Modulate = speed == 4 ? Gold : Colors.White;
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
        else if (dragState != DragKind.None)
            CancelDrag(animateReturn: true);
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
        if (phase == Phase.Player && !OverlayOpen && CanTarget(limb) && session.TrySpend(limb.Target.Part))
            BeginResolution(ResolvePlayerAttack(limb, random: false));
    }

    private IEnumerable<double> PlayRandomTargetSelection(LimbCard target)
    {
        /* 白框在所有肢体上滚动轮转的老逻辑（保留注释以便后续随时恢复）：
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
        */

        var targetGlow = target.RandomTargetGlow;
        targetGlow.SelfModulate = Colors.White;
        ShowRandomTargetGlow(targetGlow);
        // if (sweep)
        //     yield return RandomTargetHoldDuration;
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

    private AudioStreamPlayer AddImpactSound(string nodeName, string clip)
    {
        var sound = new AudioStreamPlayer { Name = nodeName, Bus = "Effects" };
        string path = $"res://Assets/sound/{clip}.wav";
        if (ResourceLoader.Exists(path))
            sound.Stream = GD.Load<AudioStream>(path);
        stage.AddChild(sound);
        return sound;
    }

    private IEnumerator<double> ResolvePlayerAttack(LimbCard limb, bool random)
    {
        BeginAttackCardFadeOut(isPrecision: !random);

        if (random)
        {
            foreach (double delay in PlayRandomTargetSelection(limb))
                yield return delay;
        }
        else
        {
            // 右手出招前先留出清晰的“挥出消失”节拍，再落刀触发受击特效与扣血。
            yield return PrecisionStrikeLeadIn;
        }

        deferAttackVitals = true;
        var livingBeforeAttack = limbs.Where(card => card.Target.Alive).ToArray();
        double enemyHealthBefore = livingBeforeAttack.Sum(card => card.Target.Hp);
        var result = encounter.Attack(limb.Target);
        if (livingBeforeAttack.Sum(card => card.Target.Hp) < enemyHealthBefore)
        {
            if (playerHitSound.Stream != null)
                playerHitSound.Play();
            ShowEnemyPose(enemyBeHitTexture, showSlash: true);
        }
        GD.Print($"攻击：玩家/{(random ? "随机" : "精准")}/{limb.DisplayName}，主伤扣血 {result.MainDamageTaken:0.#}");
        PlayHitFlash(limb.Card, HitFlashTint, 1.8f, AttackHitFlashDuration);

        var brokenLimbs = livingBeforeAttack.Where(card => !card.Target.Alive).ToArray();
        // 同一击可能同时打断多个部位，骨折声只叠加一次。
        if (brokenLimbs.Length > 0 && boneBreakSound.Stream != null)
            boneBreakSound.Play();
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

        BeginAttackCardFadeIn(isPrecision: !random);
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
        if (GameManager.Instance?.RunFailed == true) return true;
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
