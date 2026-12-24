using Godot;
using System;

public partial class BattleAttackCard : Control
{
    private const string Art = "res://Assets/Images/UI/Battle/Main/";
    private static readonly Shader GrayShader = new()
    {
        Code = "shader_type canvas_item; void fragment() { vec4 c = texture(TEXTURE, UV); float v = dot(c.rgb, vec3(0.30, 0.60, 0.10)); COLOR = vec4(vec3(v * 0.74 + 0.10, v * 0.77 + 0.11, v * 0.82 + 0.13), c.a * COLOR.a); }"
    };
    private static readonly Color UnavailableBorder = new("#606c77");
    private static readonly Color UnavailableLip = new("#283038");
    private static readonly Color UnavailableFill = new("#1a2027");
    private static readonly Color UnavailableInnerLine = new("#3a444e");
    private static readonly Color UnavailableText = new("#a2adb6");
    private static readonly Color UnavailableSubText = new("#737f8a");
    private static readonly Color Ivory = new("#fcf7e6");
    private static readonly Color Amber = new("#ffb959");
    private static readonly Color PaleBlue = new("#b2cfe2");

    private sealed partial class ChargeDotStrip : Control
    {
        private int count;
        private int capacity = 2;
        private bool muted;

        public ChargeDotStrip()
        {
            CustomMinimumSize = new Vector2(72, 24);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public void SetState(int current, int max, bool isMuted)
        {
            count = Math.Max(0, current);
            capacity = Math.Max(1, max);
            muted = isMuted;
            QueueRedraw();
        }

        public override void _Draw()
        {
            const float radius = 6.8f;
            float spacing = capacity <= 3 ? 21f : 16f;
            float totalWidth = (capacity - 1) * spacing;
            float startX = (Size.X - totalWidth) * 0.5f;
            float centerY = Size.Y * 0.5f;

            for (int i = 0; i < capacity; i++)
            {
                var center = new Vector2(startX + i * spacing, centerY);
                bool filled = i < count;
                if (filled)
                {
                    Color fill = muted ? new Color("#88949e") : Amber;
                    Color rim = muted ? new Color("#5a656f") : new Color("#fff1c2");
                    DrawCircle(center, radius + 2.2f, new Color(fill.R, fill.G, fill.B, muted ? 0.14f : 0.36f));
                    DrawCircle(center, radius, fill);
                    DrawArc(center, radius, 0, Mathf.Tau, 20, rim, 1.5f, true);
                }
                else
                {
                    Color ring = muted ? new Color("#59646f") : new Color("#7c8ea4");
                    DrawCircle(center, radius - 1f, new Color(0.06f, 0.08f, 0.12f, 0.72f));
                    DrawArc(center, radius, 0, Mathf.Tau, 20, ring, 2.2f, true);
                }
            }
        }
    }

    [Export] private bool precision;

    public bool IsPrecision => precision;
    public bool IsAvailable { get; private set; }
    public bool ShowingDetails { get; private set; }
    public Vector2 VisualBobOffset => cardVisual?.Position ?? Vector2.Zero;
    public float VisualSwayDegrees => cardVisual?.RotationDegrees ?? 0f;
    public float HoverAmount => hoverAmount;
    public bool IsDraggingVisual => isDraggingCard;
    // public Button AnimationToggle { get; private set; }
    public event Action<BattleAttackCard, Vector2> PressStarted;

    private readonly TextureRect[] detailSymbols = new TextureRect[3];
    private readonly Label[] detailValues = new Label[3];
    private readonly Label[] detailSubs = new Label[3];
    private readonly TextureRect[] dotIcons = new TextureRect[3];
    private readonly ChargeDotStrip[] dotStrips = new ChargeDotStrip[3];
    private readonly int[] cachedCharges = new int[3];
    private readonly int[] cachedCapacities = { 2, 2, 2 };

    private Color activeBorderColor;
    private Color activeHighlightColor;
    private Color activeLipColor;
    private Color activeFillColor;
    private Color activeInnerLineColor;
    private Color activeHintColor;
    private ShaderMaterial grayIconMaterial;
    private bool armedActive;
    private bool armedStrong;
    private bool isDraggingCard;
    private bool isHovered;
    private double floatTime;
    private float hoverAmount;

    private Control cardVisual;
    private Control summaryFace;
    private Control detailFace;
    private TextureRect summarySymbol;
    private Label summaryTitle;
    private Control damageRow;
    private Label summaryDamageTitle;
    private TextureRect summaryDamageIcon;
    private Label summaryDamageValue;
    private Label summaryHint;
    private TextureRect detailMiniSymbol;
    private Label detailTitle;
    private TextureRect detailDamageIcon;
    private Label detailDamageValue;
    private ColorRect detailDivider;
    private Label detailHint;
    private Label precisionDragHint;
    private Tween flipTween;

    public override void _Ready()
    {
        PivotOffset = Size / 2f;
        // 错开两张卡的初始漂浮相位，避免左右同步机械起伏（类似小丑牌的手牌律动）
        floatTime = precision ? 1.55 : 0.0;

        activeBorderColor = new Color(precision ? "#be7eff" : "#5bc4fb");
        activeHighlightColor = new Color(precision ? "#e6c7ff" : "#b8ecff");
        activeLipColor = new Color(precision ? "#4c2873" : "#1b557a");
        activeFillColor = new Color(precision ? "#231234" : "#0e2333");
        activeInnerLineColor = new Color(precision ? "#6d4594" : "#2d6d91");
        activeHintColor = new Color(precision ? "#ac97cb" : "#80aec7");
        grayIconMaterial = new ShaderMaterial { Shader = GrayShader };

        cardVisual = GetNode<Control>("CardVisual");
        cardVisual.PivotOffset = Size / 2f;
        cardVisual.Draw += DrawCardVisual;

        MouseEntered += () => { isHovered = true; };
        MouseExited += () => { isHovered = false; };

        summaryFace = cardVisual.GetNode<Control>("SummaryFace");
        detailFace = cardVisual.GetNode<Control>("DetailFace");

        summarySymbol = summaryFace.GetNode<TextureRect>("Symbol");
        summaryTitle = summaryFace.GetNode<Label>("Title");
        damageRow = summaryFace.GetNode<Control>("DamageRow");
        summaryDamageTitle = damageRow.GetNode<Label>("DamageTitle");
        summaryDamageIcon = damageRow.GetNode<TextureRect>("DamageIcon");
        summaryDamageValue = damageRow.GetNode<Label>("DamageValue");
        summaryHint = summaryFace.GetNode<Label>("SummaryHint");

        var detailHeader = detailFace.GetNode<Control>("DetailHeader");
        detailMiniSymbol = detailHeader.GetNode<TextureRect>("MiniSymbol");
        detailTitle = detailHeader.GetNode<Label>("Title");
        detailDamageIcon = detailHeader.GetNode<TextureRect>("DamageIcon");
        detailDamageValue = detailHeader.GetNode<Label>("DamageValue");
        detailDivider = detailFace.GetNode<ColorRect>("Divider");
        detailHint = detailFace.GetNode<Label>("DetailHint");
        // AnimationToggle = detailFace.GetNode<Button>("AnimationToggle");
        precisionDragHint = detailFace.GetNode<Label>("PrecisionDragHint");

        string titleText = precision ? "精准攻击" : "随机攻击";
        summaryTitle.Text = titleText;
        detailTitle.Text = titleText;

        var symbolTex = GD.Load<Texture2D>(Art + (precision ? "action_target.png" : "action_dice.png"));
        summarySymbol.Texture = symbolTex;
        detailMiniSymbol.Texture = symbolTex;

        if (precision)
        {
            summarySymbol.Position = new Vector2(82, 26);
            summarySymbol.Size = new Vector2(188, 166);
            summaryTitle.Position = new Vector2(16, 198);
            damageRow.Position = new Vector2(16, 256);
            summaryDamageTitle.AddThemeFontSizeOverride("font_size", 28);
            summaryDamageIcon.CustomMinimumSize = new Vector2(42, 36);
            summaryDamageValue.AddThemeFontSizeOverride("font_size", 32);
            SetupChargeDots();
            precisionDragHint.Text = "拖拽卡片瞄准部位";
            precisionDragHint.Show();
        }
        else
        {
            precisionDragHint.Text = "向上拖动随机攻击";
            precisionDragHint.Show();
            // AnimationToggle.Show();
            // AnimationToggle.Draw += DrawAnimationCheck;
            // AnimationToggle.Toggled += _ => AnimationToggle.QueueRedraw();
        }

        for (int index = 0; index < detailSymbols.Length; index++)
        {
            var row = detailFace.GetNode<Control>($"Part{index}");
            detailSymbols[index] = row.GetNode<TextureRect>("Symbol");
            detailValues[index] = row.GetNode<Label>("Value");
            detailSubs[index] = row.GetNode<Label>("Detail");
        }

        SetDetailsVisible(false, animate: false);
        SetAvailability(false);
    }

    public override void _Process(double delta)
    {
        float targetHover = IsAvailable && isHovered && !isDraggingCard ? 1f : 0f;
        hoverAmount = Mathf.MoveToward(hoverAmount, targetHover, (float)delta * 8f);

        if (!isDraggingCard)
        {
            double phaseOffset = precision ? 0.9 : 0.0;
            if (IsAvailable)
            {
                floatTime += delta;
                // 舒缓沉稳的小丑牌式微漂浮与慢速摇曳
                float bobY = (float)Math.Sin(floatTime * 1.15) * 5.0f - hoverAmount * 10.0f;
                float swayDeg = (float)Math.Sin(floatTime * 0.78 + phaseOffset) * (1.25f - hoverAmount * 0.55f);
                float hoverScale = 1f + hoverAmount * 0.032f;

                cardVisual.Position = cardVisual.Position.Lerp(new Vector2(0f, bobY), Math.Min(1f, (float)delta * 14f));
                cardVisual.RotationDegrees = Mathf.Lerp(cardVisual.RotationDegrees, swayDeg, Math.Min(1f, (float)delta * 14f));
                if (flipTween == null)
                    cardVisual.Scale = cardVisual.Scale.Lerp(Vector2.One * hoverScale, Math.Min(1f, (float)delta * 14f));
            }
            else
            {
                // 灰态/不可用时也保持如人物呼吸般的轻柔缓慢起伏，与双手自然联动
                floatTime += delta * 0.72;
                float breathY = (float)Math.Sin(floatTime * 1.05) * 3.2f;
                float breathDeg = (float)Math.Sin(floatTime * 0.70 + phaseOffset) * 0.65f;

                cardVisual.Position = cardVisual.Position.Lerp(new Vector2(0f, breathY), Math.Min(1f, (float)delta * 10f));
                cardVisual.RotationDegrees = Mathf.Lerp(cardVisual.RotationDegrees, breathDeg, Math.Min(1f, (float)delta * 10f));
                if (flipTween == null)
                    cardVisual.Scale = cardVisual.Scale.Lerp(Vector2.One, Math.Min(1f, (float)delta * 12f));
            }
        }
        else
        {
            cardVisual.Position = Vector2.Zero;
            cardVisual.RotationDegrees = 0f;
            if (flipTween == null)
                cardVisual.Scale = Vector2.One * 1.03f;
        }

        if (IsAvailable)
            cardVisual.QueueRedraw();
    }

    private void DrawCardVisual()
    {
        float w = cardVisual.Size.X;
        float h = cardVisual.Size.Y;
        const float ch = 16f;
        const float lipThickness = 9f;

        Color border = IsAvailable ? activeBorderColor : UnavailableBorder;
        Color highlight = IsAvailable ? activeHighlightColor : new Color("#838f9a");
        Color lipColor = IsAvailable ? activeLipColor : UnavailableLip;
        Color fill = IsAvailable ? activeFillColor : UnavailableFill;
        Color inner = IsAvailable ? activeInnerLineColor : UnavailableInnerLine;

        // 1. 多层柔和悬浮投影（可用时离地漂浮感更强，拖拽时投影更深更散，不可用时贴地平放）
        float shadowDrop = isDraggingCard ? 24f : (IsAvailable ? 16f + hoverAmount * 8f - cardVisual.Position.Y * 0.45f : 4f);
        int shadowLayers = isDraggingCard ? 4 : (IsAvailable ? 3 : 1);
        for (int s = shadowLayers; s >= 1; s--)
        {
            float spread = IsAvailable ? s * 3.5f : 1.5f;
            float alpha = IsAvailable ? (0.14f + (shadowLayers - s) * 0.06f) : 0.34f;
            var sPoly = MakeChamferRect(-spread * 0.5f, shadowDrop + s * 2.2f, w + spread, h + spread * 0.5f, ch + 2f);
            cardVisual.DrawColoredPolygon(sPoly, new Color(0.01f, 0.02f, 0.04f, alpha));
        }

        // 2. 柔和外发光光晕（可用态呼吸微光 + 拖拽蓄力光晕）
        if (IsAvailable)
        {
            Color glowBase = armedActive
                ? (precision
                    ? (armedStrong ? new Color("#ffaa4c") : new Color("#c58aff"))
                    : (armedStrong ? new Color("#e2f7ff") : new Color("#6fd4ff")))
                : border;
            float pulse = 0.88f + 0.12f * (float)Math.Sin(floatTime * 1.4);
            float baseAlpha = (armedActive ? (armedStrong ? 0.24f : 0.16f) : (0.09f + hoverAmount * 0.06f)) * pulse;
            int rings = armedActive ? (armedStrong ? 4 : 3) : 2;
            for (int r = rings; r >= 1; r--)
            {
                float pad = r * (armedActive ? 4.8f : 4.0f);
                var glowPoly = MakeChamferRect(-pad, -pad, w + pad * 2f, h + lipThickness * 0.5f + pad * 2f, ch + pad * 0.5f);
                Color ringCol = new(glowBase.R, glowBase.G, glowBase.B, baseAlpha * (rings - r + 1) / rings);
                cardVisual.DrawColoredPolygon(glowPoly, ringCol);
                DrawClosedLoop(cardVisual, glowPoly, ringCol, 1.5f, antialiased: true);
            }
        }

        // 3. 实体卡牌厚度底边（3D 战术卡板边缘，抗锯齿包边）
        float actualLip = IsAvailable ? lipThickness : 5f;
        var lipPoly = MakeChamferRect(0f, actualLip, w, h, ch);
        cardVisual.DrawColoredPolygon(lipPoly, lipColor);
        DrawClosedLoop(cardVisual, lipPoly, new Color(0.01f, 0.03f, 0.05f, 0.80f), 4.0f, antialiased: true);

        // 4. 卡面主体 + 顶部到底部平滑垂直渐变（消除生硬分界线，质感更柔和）
        var outerPoly = MakeChamferRect(0f, 0f, w, h, ch);
        Color topFill = fill.Lerp(border, IsAvailable ? 0.11f : 0.03f);
        Color bottomFill = fill.Lerp(new Color(0.01f, 0.02f, 0.04f, 1f), 0.24f);
        var fillColors = new Color[outerPoly.Length];
        for (int i = 0; i < outerPoly.Length; i++)
            fillColors[i] = topFill.Lerp(bottomFill, Mathf.Clamp(outerPoly[i].Y / h, 0f, 1f));
        cardVisual.DrawPolygon(outerPoly, fillColors);

        // 5. 加厚立体外边框（全程开启抗锯齿，旋转漂浮与缩放下均平滑无锯齿锐化）
        Color strokeColor = armedActive && armedStrong
            ? (precision ? new Color("#ffbe6b") : new Color("#def8ff"))
            : border;
        DrawClosedLoop(cardVisual, outerPoly, new Color(0.02f, 0.04f, 0.07f, 0.82f), 6.5f, antialiased: true);
        DrawClosedLoop(cardVisual, outerPoly, strokeColor, armedActive ? 4.8f : 4.2f, antialiased: true);

        // 顶部倒角柔和高光棱线
        cardVisual.DrawPolyline(
            [
                new(5f, ch + 1f),
                new(ch + 1f, 4f),
                new(w - ch - 1f, 4f),
                new(w - 5f, ch + 1f),
            ],
            new Color(highlight.R, highlight.G, highlight.B, IsAvailable ? 0.56f : 0.22f),
            1.8f,
            true);

        // 6. 内层回形切角装饰框（抗锯齿绘制）
        DrawSteppedInnerFrame(cardVisual, 15f, 15f, w - 30f, h - 30f, 13f,
            new Color(inner.R, inner.G, inner.B, IsAvailable ? 0.88f : 0.62f), 2.2f);

        // 四角金属切角小铆钉 + 顶部/底部中心战术刻度条
        Color accentColor = new(border.R, border.G, border.B, IsAvailable ? 0.62f : 0.28f);
        const float d = 19f;
        cardVisual.DrawCircle(new Vector2(d, d), 2.4f, accentColor);
        cardVisual.DrawCircle(new Vector2(w - d, d), 2.4f, accentColor);
        cardVisual.DrawCircle(new Vector2(d, h - d), 2.4f, accentColor);
        cardVisual.DrawCircle(new Vector2(w - d, h - d), 2.4f, accentColor);
        cardVisual.DrawLine(new Vector2(w * 0.5f - 28f, 10f), new Vector2(w * 0.5f + 28f, 10f), accentColor, 2.2f, true);
        cardVisual.DrawLine(new Vector2(w * 0.5f - 22f, h - 10f), new Vector2(w * 0.5f + 22f, h - 10f), accentColor, 2.2f, true);
    }

    private static Vector2[] MakeChamferRect(float x, float y, float w, float h, float c) =>
    [
        new(x + c, y),
        new(x + w - c, y),
        new(x + w, y + c),
        new(x + w, y + h - c),
        new(x + w - c, y + h),
        new(x + c, y + h),
        new(x, y + h - c),
        new(x, y + c),
    ];

    private static void DrawClosedLoop(CanvasItem canvas, Vector2[] poly, Color color, float width, bool antialiased = true)
    {
        var closed = new Vector2[poly.Length + 1];
        Array.Copy(poly, closed, poly.Length);
        closed[poly.Length] = poly[0];
        canvas.DrawPolyline(closed, color, width, antialiased);
    }

    private static void DrawSteppedInnerFrame(CanvasItem canvas, float x, float y, float w, float h, float n, Color color, float width)
    {
        Vector2[] loop =
        [
            new(x + n, y),
            new(x + w - n, y),
            new(x + w - n, y + n),
            new(x + w, y + n),
            new(x + w, y + h - n),
            new(x + w - n, y + h - n),
            new(x + w - n, y + h),
            new(x + n, y + h),
            new(x + n, y + h - n),
            new(x, y + h - n),
            new(x, y + n),
            new(x + n, y + n),
        ];
        DrawClosedLoop(canvas, loop, color, width, antialiased: true);
    }

    private void SetupChargeDots()
    {
        var container = summaryFace.GetNode<HBoxContainer>("ChargeDots");
        container.Show();
        for (int i = 0; i < 3; i++)
        {
            var col = new VBoxContainer
            {
                MouseFilter = MouseFilterEnum.Ignore,
                Alignment = BoxContainer.AlignmentMode.Center,
            };
            col.AddThemeConstantOverride("separation", 5);
            var icon = new TextureRect
            {
                CustomMinimumSize = new Vector2(54, 48),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            var strip = new ChargeDotStrip();
            col.AddChild(icon);
            col.AddChild(strip);
            container.AddChild(col);
            dotIcons[i] = icon;
            dotStrips[i] = strip;
        }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } mouse)
        {
            PressStarted?.Invoke(this, mouse.GlobalPosition);
            AcceptEvent();
        }
    }

    public void SetPartIcon(int index, Texture2D texture)
    {
        detailSymbols[index].Texture = texture;
        if (dotIcons[index] != null)
            dotIcons[index].Texture = texture;
    }

    public void SetDamage(string value)
    {
        summaryDamageValue.Text = value;
        detailDamageValue.Text = value;
    }

    public void SetReadout(int index, string value, string detail, Color detailColor, Color? valueColor = null)
    {
        detailValues[index].Text = value;
        detailValues[index].AddThemeColorOverride("font_color", valueColor ?? Amber);
        detailSubs[index].Text = detail;
        detailSubs[index].AddThemeColorOverride("font_color", detailColor);
        detailSymbols[index].SelfModulate = valueColor.HasValue ? new Color(0.76f, 0.78f, 0.84f) : Colors.White;
    }

    public void SetPrecisionChargeDots(int index, int count, int capacity)
    {
        cachedCharges[index] = count;
        cachedCapacities[index] = capacity;
        RefreshChargeDotVisual(index);
    }

    private void RefreshChargeDotVisual(int index)
    {
        if (dotStrips[index] == null)
            return;
        bool muted = !IsAvailable;
        dotStrips[index].SetState(cachedCharges[index], cachedCapacities[index], muted);
        dotIcons[index].Material = muted ? grayIconMaterial : null;
        dotIcons[index].SelfModulate = muted
            ? new Color(0.84f, 0.87f, 0.90f)
            : cachedCharges[index] > 0 ? Colors.White : new Color(0.78f, 0.82f, 0.88f);
    }

    public void ToggleDetails() => SetDetailsVisible(!ShowingDetails, animate: true);

    public void SetDetailsVisible(bool show, bool animate = false)
    {
        if (ShowingDetails == show && summaryFace.Visible == !show && detailFace.Visible == show)
            return;

        ShowingDetails = show;
        flipTween?.Kill();
        flipTween = null;

        if (!animate)
        {
            summaryFace.Visible = !show;
            detailFace.Visible = show;
            cardVisual.Scale = Vector2.One;
            return;
        }

        flipTween = CreateTween();
        flipTween.TweenProperty(cardVisual, "scale:x", 0.06f, 0.08).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        flipTween.TweenCallback(Callable.From(() =>
        {
            summaryFace.Visible = !show;
            detailFace.Visible = show;
        }));
        flipTween.TweenProperty(cardVisual, "scale:x", 1f, 0.10).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        flipTween.TweenCallback(Callable.From(() => flipTween = null));
    }

    public void SetAvailability(bool available)
    {
        IsAvailable = available;
        detailDivider.Color = available ? activeInnerLineColor : UnavailableInnerLine;

        summarySymbol.Material = available ? null : grayIconMaterial;
        detailMiniSymbol.Material = available ? null : grayIconMaterial;
        summaryDamageIcon.Material = available ? null : grayIconMaterial;
        detailDamageIcon.Material = available ? null : grayIconMaterial;

        Color titleColor = available ? Ivory : UnavailableText;
        summaryTitle.AddThemeColorOverride("font_color", titleColor);
        detailTitle.AddThemeColorOverride("font_color", titleColor);
        summaryDamageTitle.AddThemeColorOverride("font_color", available ? PaleBlue : UnavailableSubText);
        summaryDamageValue.AddThemeColorOverride("font_color", available ? Amber : UnavailableText);
        detailDamageValue.AddThemeColorOverride("font_color", available ? Amber : UnavailableText);

        Color hintColor = available ? activeHintColor : UnavailableSubText;
        summaryHint.AddThemeColorOverride("font_color", hintColor);
        detailHint.AddThemeColorOverride("font_color", hintColor);
        precisionDragHint.AddThemeColorOverride("font_color", available ? activeHintColor : UnavailableSubText);

        if (!available)
        {
            armedActive = false;
            armedStrong = false;
            isDraggingCard = false;
        }

        for (int i = 0; i < 3; i++)
            RefreshChargeDotVisual(i);
        cardVisual.QueueRedraw();
    }

    public void SetDraggingVisual(bool dragging)
    {
        isDraggingCard = dragging;
        if (!dragging)
            cardVisual.Scale = Vector2.One;
        cardVisual.QueueRedraw();
    }

    public void SetArmedGlow(bool active, bool strong = false)
    {
        armedActive = active;
        armedStrong = strong;
        cardVisual.QueueRedraw();
    }

    /* 旧版「选目标动画」复选框自绘逻辑（保留注释以便后续随时恢复）：
    private void DrawAnimationCheck()
    {
        var origin = new Vector2(12, (AnimationToggle.Size.Y - 26) / 2f);
        var tint = new Color(AnimationToggle.Disabled ? "#7a94a3" :
            AnimationToggle.ButtonPressed ? "#7ee3f2" : "#adc9db");
        AnimationToggle.DrawRect(new Rect2(origin, new Vector2(26, 26)), tint, false, 3);
        if (AnimationToggle.ButtonPressed)
        {
            AnimationToggle.DrawPolyline(new[]
            {
                origin + new Vector2(4, 13),
                origin + new Vector2(11, 19),
                origin + new Vector2(22, 6),
            }, tint, 3.5f, true);
        }
    }
    */
}
