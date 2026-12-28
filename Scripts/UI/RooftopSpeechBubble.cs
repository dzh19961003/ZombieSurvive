using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// 楼顶角色头顶气泡对话框（方案 A · 暖米纸签风）。
/// 锚点 (0, 0) 为底部尖角尖端，自动贴合当前唯一显示的角色动画头顶，
/// 逐字打印并根据当前已打印行数实时撑高气泡高度，同时在贴近屏幕左右边缘时自动防裁切。
/// </summary>
public partial class RooftopSpeechBubble : Node2D
{
    [Export] private Panel _card;
    [Export] private Label _label;
    [Export] private Polygon2D _tailBorder;
    [Export] private Polygon2D _tailFill;

    private const float PadX = 20f;
    private const float PadY = 12f;
    private const float TailHeight = 11f;
    private const float TailHalfWidth = 9f;
    private const float TailCornerMargin = 22f;
    private const float HeadGapY = 10f;
    private const float MinBoxWidth = 108f;
    private const float MaxInnerWidth = 310f; // 约 11~12 个汉字/行，自然换行为 2 排
    private const float ScreenWidth = 1080f;
    private const float ScreenEdgeMargin = 20f;
    private const float FadeInSeconds = 0.18f;
    private const float FadeOutSeconds = 0.35f;
    private const float PopRisePixels = 6f;

    private enum BubbleState { Hidden, Typing, Holding, FadingOut }

    private BubbleState _state = BubbleState.Hidden;
    private Node2D _targetHero;
    private string _fullText = "";
    private int _shownChars;
    private double _charAccum;
    private double _stateTimer;
    private double _fadeInTimer;
    private float _boxWidth = MinBoxWidth;
    private float _boxHeight = 56f;

    public bool IsActive => _state != BubbleState.Hidden;
    internal bool IsRepeating { get; private set; }

    public override void _Ready()
    {
        Visible = false;
        SetProcess(false);
    }

    public void SpeakAbove(Node2D heroNode, string text, bool repeat = false)
    {
        if (heroNode == null || !IsInstanceValid(heroNode) || !heroNode.IsVisibleInTree() || string.IsNullOrWhiteSpace(text))
        {
            HideImmediately();
            return;
        }

        _targetHero = heroNode;
        _fullText = text.Trim();
        IsRepeating = repeat;
        _shownChars = 1;
        _charAccum = 0.0;
        _stateTimer = 0.0;
        _fadeInTimer = 0.0;
        _state = BubbleState.Typing;

        ApplyDisplayedText(_fullText.Substring(0, 1));
        UpdateAnchorPosition(PopRisePixels);
        Modulate = new Color(1f, 1f, 1f, 0f);
        Visible = true;
        SetProcess(true);
    }

    public void HideImmediately()
    {
        _state = BubbleState.Hidden;
        IsRepeating = false;
        _targetHero = null;
        _fullText = "";
        _shownChars = 0;
        if (_label != null) _label.Text = "";
        Visible = false;
        SetProcess(false);
    }

    public override void _Process(double delta)
    {
        if (_state == BubbleState.Hidden)
        {
            SetProcess(false);
            return;
        }

        if (_targetHero == null || !IsInstanceValid(_targetHero) || !_targetHero.IsVisibleInTree())
        {
            HideImmediately();
            return;
        }

        // 柔和淡入上浮
        float riseOffset = 0f;
        if (_fadeInTimer < FadeInSeconds)
        {
            _fadeInTimer = Math.Min(FadeInSeconds, _fadeInTimer + delta);
            float t = (float)(_fadeInTimer / FadeInSeconds);
            float eased = 1f - MathF.Pow(1f - t, 3f);
            riseOffset = PopRisePixels * (1f - eased);
            if (_state != BubbleState.FadingOut)
                Modulate = new Color(1f, 1f, 1f, eased);
        }
        else if (_state != BubbleState.FadingOut)
        {
            Modulate = Colors.White;
        }

        switch (_state)
        {
            case BubbleState.Typing:
                _charAccum += delta * Math.Max(1.0, Consts.RooftopBubbleTypeCharsPerSecond);
                int step = (int)_charAccum;
                if (step > 0)
                {
                    _charAccum -= step;
                    int next = Math.Min(_fullText.Length, _shownChars + step);
                    if (next != _shownChars)
                    {
                        _shownChars = next;
                        ApplyDisplayedText(_fullText.Substring(0, _shownChars));
                    }
                }
                if (_shownChars >= _fullText.Length)
                {
                    _state = BubbleState.Holding;
                    _stateTimer = 0.0;
                }
                break;

            case BubbleState.Holding:
                _stateTimer += delta;
                if (_stateTimer >= Consts.RooftopBubbleHoldSeconds)
                {
                    _state = BubbleState.FadingOut;
                    _stateTimer = 0.0;
                }
                break;

            case BubbleState.FadingOut:
                _stateTimer += delta;
                float a = Mathf.Clamp(1f - (float)(_stateTimer / FadeOutSeconds), 0f, 1f);
                Modulate = new Color(1f, 1f, 1f, a);
                if (a <= 0.001f)
                {
                    if (IsRepeating) SpeakAbove(_targetHero, _fullText, repeat: true);
                    else HideImmediately();
                    return;
                }
                break;
        }

        UpdateAnchorPosition(riseOffset);
    }

    private void ApplyDisplayedText(string currentText)
    {
        if (_label == null || _card == null) return;

        Font font = _label.GetThemeFont("font");
        int fontSize = _label.GetThemeFontSize("font_size");
        int lineSpacing = _label.GetThemeConstant("line_spacing");

        // 直接按当前已打印文本测量折行后的真实尺寸，实现“随行数自动增高”。
        Vector2 singleSize = font.GetMultilineStringSize(
            currentText,
            HorizontalAlignment.Center,
            -1f,
            fontSize,
            -1,
            TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound
        );

        float innerW;
        Vector2 measured;
        if (singleSize.X <= MaxInnerWidth && !currentText.Contains('\n'))
        {
            innerW = singleSize.X;
            measured = singleSize;
        }
        else
        {
            innerW = MaxInnerWidth;
            measured = font.GetMultilineStringSize(
                currentText,
                HorizontalAlignment.Center,
                MaxInnerWidth,
                fontSize,
                -1,
                TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound
            );
            // 折行后若每行都比 MaxInnerWidth 略窄，再按实际宽度贴合
            innerW = Mathf.Min(MaxInnerWidth, Mathf.Max(measured.X, 1f));
        }

        // 估算行数以精确计入 line_spacing，避免 2 排或更多排时底边贴字
        float baseLineH = font.GetHeight(fontSize);
        int estLines = Mathf.Max(1, Mathf.RoundToInt(measured.Y / Mathf.Max(1f, baseLineH)));
        float innerH = Mathf.Max(measured.Y, estLines * baseLineH) + Mathf.Max(0, estLines - 1) * lineSpacing;

        _boxWidth = Mathf.Max(MinBoxWidth, Mathf.Ceil(innerW + PadX * 2f));
        _boxHeight = Mathf.Ceil(innerH + PadY * 2f);

        _label.Text = currentText;
        _card.Size = new Vector2(_boxWidth, _boxHeight);
    }

    private void UpdateAnchorPosition(float extraY)
    {
        if (_targetHero == null || _card == null) return;

        Vector2 headTop = GetHeroHeadAnchor(_targetHero);
        Vector2 anchor = new(headTop.X, headTop.Y - HeadGapY + extraY);
        GlobalPosition = anchor;

        // 水平方向保持在天台画面内，尖角仍精准指向角色头顶
        float desiredLeft = anchor.X - _boxWidth * 0.5f;
        float clampedLeft = Mathf.Clamp(desiredLeft, ScreenEdgeMargin, ScreenWidth - ScreenEdgeMargin - _boxWidth);
        float cardLocalLeft = clampedLeft - anchor.X;

        _card.Position = new Vector2(cardLocalLeft, -_boxHeight - TailHeight);

        float tailCenterX = Mathf.Clamp(0f, cardLocalLeft + TailCornerMargin, cardLocalLeft + _boxWidth - TailCornerMargin);
        _tailBorder.Position = new Vector2(tailCenterX, 0f);
        _tailFill.Position = new Vector2(tailCenterX, 0f);
    }

    private static Vector2 GetHeroHeadAnchor(Node2D heroNode)
    {
        bool found = false;
        Vector2 minP = new(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 maxP = new(float.NegativeInfinity, float.NegativeInfinity);

        var stack = new Stack<Node>();
        stack.Push(heroNode);
        while (stack.Count > 0)
        {
            Node cur = stack.Pop();
            foreach (Node child in cur.GetChildren())
                stack.Push(child);

            if (cur is Sprite2D sprite && sprite.Visible && sprite.Texture != null)
            {
                Vector2 sz = sprite.Texture.GetSize();
                Vector2 topLeft = (sprite.Centered ? -sz * 0.5f : Vector2.Zero) + sprite.Offset;
                AccumulateGlobalRect(sprite, new Rect2(topLeft, sz), ref minP, ref maxP, ref found);
            }
            else if (cur is AnimatedSprite2D anim && anim.Visible && anim.SpriteFrames != null)
            {
                StringName animName = anim.Animation;
                if (animName.IsEmpty && anim.SpriteFrames.GetAnimationNames().Length > 0)
                    animName = anim.SpriteFrames.GetAnimationNames()[0];
                if (anim.SpriteFrames.HasAnimation(animName) && anim.SpriteFrames.GetFrameCount(animName) > 0)
                {
                    int frame = Mathf.Clamp(anim.Frame, 0, anim.SpriteFrames.GetFrameCount(animName) - 1);
                    Texture2D tex = anim.SpriteFrames.GetFrameTexture(animName, frame);
                    if (tex != null)
                    {
                        Vector2 sz = tex.GetSize();
                        Vector2 topLeft = (anim.Centered ? -sz * 0.5f : Vector2.Zero) + anim.Offset;
                        AccumulateGlobalRect(anim, new Rect2(topLeft, sz), ref minP, ref maxP, ref found);
                    }
                }
            }
        }

        if (!found)
            return heroNode.GlobalPosition + new Vector2(0f, -150f);

        return new Vector2((minP.X + maxP.X) * 0.5f, minP.Y);
    }

    private static void AccumulateGlobalRect(Node2D node, Rect2 localRect, ref Vector2 minP, ref Vector2 maxP, ref bool found)
    {
        Vector2[] corners =
        {
            localRect.Position,
            new Vector2(localRect.End.X, localRect.Position.Y),
            new Vector2(localRect.Position.X, localRect.End.Y),
            localRect.End
        };
        foreach (Vector2 c in corners)
        {
            Vector2 gp = node.ToGlobal(c);
            minP = minP.Min(gp);
            maxP = maxP.Max(gp);
            found = true;
        }
    }
}
