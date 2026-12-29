using Godot;

public partial class RadioUI : Control
{
    private const float ChannelSpacing = 48f;
    private const float MaxDragAngle = 66f;
    private const float CharactersPerSecond = 32f;
    private static readonly float[] ChannelAngles = { -ChannelSpacing, 0f, ChannelSpacing };

    private static readonly Color ActiveScaleTextColor = new(1f, 0.725f, 0.38f);
    private static readonly Color InactiveScaleTextColor = new(0.55f, 0.73f, 0.84f);
    private static readonly Color LockedProgramColor = new(1f, 0.7255f, 0.4118f);
    private static readonly Color StaticProgramColor = new(0.56f, 0.72f, 0.83f);
    private static readonly Color NormalBodyTextColor = new(0.851f, 0.9137f, 0.9529f);
    private static readonly Color StaticBodyTextColor = new(0.56f, 0.69f, 0.79f);

    private StyleBoxFlat _scaleTagActiveStyle;
    private StyleBoxFlat _scaleTagInactiveStyle;
    private StyleBoxFlat _scaleTagInactiveHoverStyle;
    private readonly StyleBoxEmpty _emptyFocus = new();

    private TextureRect _knobSprite;
    private Control _knobTouchZone;
    private RadioDialOverlay _dialOverlay;
    private readonly Button[] _scaleButtons = new Button[ChannelAngles.Length];
    private readonly Label[] _scaleLabels = new Label[ChannelAngles.Length];
    private Label _programTitleLabel;
    private Label _programTextLabel;
    private ScrollContainer _textScroll;

    private float _currentAngle = ChannelAngles[0];
    private bool _isDragging;
    private bool _hasDraggedBeyondTap;
    private Vector2 _pressStartPos;
    private int _activeTouchIndex = -1;
    private float _dragGrabOffsetDeg;
    private Tween _snapTween;

    private Radio _radio;
    private AudioStreamPlayer _talk;
    private double _revealedCharacters;
    private int _characterCount;
    private int _shownDay;

    public override void _Ready()
    {
        _scaleTagActiveStyle = MakeScaleTagStyle(
            new Color(0.16f, 0.11f, 0.04f, 0.88f),
            new Color(1f, 0.69f, 0.32f, 0.92f));
        _scaleTagInactiveStyle = MakeScaleTagStyle(
            new Color(0.02f, 0.09f, 0.15f, 0.82f),
            new Color(0.27f, 0.52f, 0.67f, 0.65f));
        _scaleTagInactiveHoverStyle = MakeScaleTagStyle(
            new Color(0.06f, 0.16f, 0.25f, 0.90f),
            new Color(0.45f, 0.75f, 0.92f, 0.90f));

        var close = GetNode<Button>("Frame/closeBtn");
        ButtonPressScale.AttachWithClick(close);
        close.Pressed += () => UIManager.Instance?.HideUI(Paths.RadioUI);
        _knobSprite = GetNode<TextureRect>("Frame/RadioStageCard/KnobSprite");
        _knobTouchZone = GetNode<Control>("Frame/RadioStageCard/KnobTouchZone");
        _knobTouchZone.GuiInput += OnKnobGuiInput;
        _dialOverlay = GetNode<RadioDialOverlay>("Frame/RadioStageCard/DialOverlay");
        for (int i = 0; i < _scaleButtons.Length; i++)
        {
            int index = i;
            _scaleButtons[i] = GetNode<Button>($"Frame/RadioStageCard/ScaleTag{index}");
            ButtonPressScale.AttachWithClick(_scaleButtons[i]);
            _scaleLabels[i] = _scaleButtons[i].GetNode<Label>("Label");
            _scaleButtons[i].Pressed += () => SelectChannel(index);
        }
        _programTitleLabel = GetNode<Label>("Frame/BroadcastBox/ProgramTitle");
        _programTextLabel = GetNode<Label>("Frame/BroadcastBox/Scroll/Text");
        _textScroll = GetNode<ScrollContainer>("Frame/BroadcastBox/Scroll");

        var clip = GD.Load<AudioStreamMP3>("res://Assets/sound/talk.mp3");
        if (clip != null) clip.Loop = true;
        _talk = new AudioStreamPlayer { Name = "RadioTalk", Bus = "Effects", Stream = clip };
        AddChild(_talk);
        VisibilityChanged += OnVisibilityChanged;
        if (GameManager.Instance is { } game) game.TimeChanged += OnTimeChanged;
        SetTypingEnabled(false);
    }

    public override void _ExitTree()
    {
        if (GameManager.Instance is { } game) game.TimeChanged -= OnTimeChanged;
        if (IsInstanceValid(_radio)) _radio.TuningFinished -= RefreshChannelDisplay;
        _talk.Stop();
        _talk.Stream = null;
    }

    internal void Open(Radio radio)
    {
        if (_radio != radio)
        {
            if (IsInstanceValid(_radio)) _radio.TuningFinished -= RefreshChannelDisplay;
            _radio = radio;
            _radio.TuningFinished += RefreshChannelDisplay;
        }

        _radio.PrepareForOpen();
        if (GameManager.Instance is not { } game) return;
        _snapTween?.Kill();
        SetKnobAngle(ChannelAngles[(int)game.SelectedRadioChannel]);
        RefreshChannelDisplay();
    }

    public void SelectChannel(int channelIndex)
    {
        if (channelIndex < 0 || channelIndex >= ChannelAngles.Length
            || !IsInstanceValid(_radio) || GameManager.Instance is not { } game) return;
        AnimateToAngle(ChannelAngles[channelIndex]);
        bool changed = (RadioChannel)channelIndex != game.SelectedRadioChannel;
        _radio.SelectChannel((RadioChannel)channelIndex, withTuningSound: true);
        if (changed) RefreshChannelDisplay();
    }

    public override void _Process(double delta)
    {
        _revealedCharacters += delta * CharactersPerSecond;
        if (_revealedCharacters >= _characterCount)
            FinishTyping();
        else
            _programTextLabel.VisibleCharacters = (int)_revealedCharacters;
    }

    public override void _Input(InputEvent input)
    {
        if (input is InputEventScreenTouch { Pressed: true }
            or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            FinishTyping();
    }

    private void SetTypingEnabled(bool enabled)
    {
        SetProcess(enabled);
        SetProcessInput(enabled);
    }

    private void FinishTyping()
    {
        _programTextLabel.VisibleCharacters = -1;
        _talk.Stop();
        SetTypingEnabled(false);
    }

    private void OnVisibilityChanged()
    {
        if (IsVisibleInTree()) return;
        if (!Visible) TaskManager.Instance?.OnRadioClosed();
        FinishTyping();
        _snapTween?.Kill();
        _isDragging = false;
        _activeTouchIndex = -1;
    }

    private void OnTimeChanged(int period, int day)
    {
        if (_shownDay != day || GameManager.Instance?.SelectedRadioChannel == RadioChannel.Music)
            RefreshChannelDisplay();
    }

    private void OnKnobGuiInput(InputEvent input)
    {
        Vector2 pivotInZone = _knobSprite.Position + _knobSprite.PivotOffset - _knobTouchZone.Position;
        if (input is InputEventScreenTouch touch)
        {
            if (touch.Pressed && !_isDragging)
            {
                BeginDrag(touch.Position, pivotInZone, touch.Index);
                _knobTouchZone.AcceptEvent();
            }
            else if (!touch.Pressed && _isDragging && touch.Index == _activeTouchIndex)
            {
                EndDrag(touch.Position, pivotInZone);
                _knobTouchZone.AcceptEvent();
            }
            return;
        }

        if (input is InputEventScreenDrag drag && _isDragging && drag.Index == _activeTouchIndex)
        {
            UpdateDrag(drag.Position, pivotInZone);
            _knobTouchZone.AcceptEvent();
            return;
        }

        if (input is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            if (mouse.Pressed && !_isDragging)
            {
                BeginDrag(mouse.Position, pivotInZone, -1);
                _knobTouchZone.AcceptEvent();
            }
            else if (!mouse.Pressed && _isDragging && _activeTouchIndex == -1)
            {
                EndDrag(mouse.Position, pivotInZone);
                _knobTouchZone.AcceptEvent();
            }
            return;
        }

        if (input is InputEventMouseMotion motion && _isDragging && _activeTouchIndex == -1)
        {
            UpdateDrag(motion.Position, pivotInZone);
            _knobTouchZone.AcceptEvent();
        }
    }

    private void BeginDrag(Vector2 localPos, Vector2 pivot, int touchIndex)
    {
        _snapTween?.Kill();
        _isDragging = true;
        _hasDraggedBeyondTap = false;
        _pressStartPos = localPos;
        _activeTouchIndex = touchIndex;
        _dragGrabOffsetDeg = localPos.DistanceTo(pivot) >= 12f
            ? Mathf.Wrap(PointerAngleDeg(localPos, pivot) - _currentAngle, -180f, 180f)
            : 0f;
    }

    private void UpdateDrag(Vector2 localPos, Vector2 pivot)
    {
        if (localPos.DistanceTo(_pressStartPos) >= 8f)
            _hasDraggedBeyondTap = true;
        if (localPos.DistanceTo(pivot) < 8f) return;
        float targetDeg = Mathf.Wrap(PointerAngleDeg(localPos, pivot) - _dragGrabOffsetDeg, -180f, 180f);
        SetKnobAngle(Mathf.Clamp(targetDeg, -MaxDragAngle, MaxDragAngle));
    }

    private void EndDrag(Vector2 releasePos, Vector2 pivot)
    {
        _isDragging = false;
        _activeTouchIndex = -1;
        float angle = _currentAngle;
        if (!_hasDraggedBeyondTap && releasePos.DistanceTo(pivot) >= 64f)
        {
            float tapAngle = PointerAngleDeg(releasePos, pivot);
            if (Mathf.Abs(tapAngle) <= MaxDragAngle)
                angle = tapAngle;
        }
        int index = Mathf.Clamp(Mathf.RoundToInt(angle / ChannelSpacing) + 1, 0, ChannelAngles.Length - 1);
        SelectChannel(index);
    }

    private void AnimateToAngle(float targetAngleDeg)
    {
        _snapTween?.Kill();
        _snapTween = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _snapTween.TweenMethod(Callable.From<float>(SetKnobAngle), _currentAngle, targetAngleDeg, 0.14);
    }

    private void SetKnobAngle(float angleDeg)
    {
        _currentAngle = angleDeg;
        _knobSprite.RotationDegrees = angleDeg;
    }

    private void RefreshChannelDisplay()
    {
        if (!IsVisibleInTree() || !IsInstanceValid(_radio) || GameManager.Instance is not { } game) return;
        FinishTyping();
        _shownDay = game.DayCount;
        var channel = game.SelectedRadioChannel;
        int index = (int)channel;
        _dialOverlay.ActiveTickIndex = index;
        _dialOverlay.QueueRedraw();
        for (int i = 0; i < _scaleButtons.Length; i++)
            ApplyScaleTagVisual(_scaleButtons[i], _scaleLabels[i], i == index);

        _programTitleLabel.Text = channel switch
        {
            RadioChannel.Broadcast => "FM 88.6 · 城市广播",
            RadioChannel.Music => "FM 102.4 · 城市之声",
            _ => "关闭",
        };
        bool silent = channel == RadioChannel.Off
            || channel == RadioChannel.Music && game.CurrentTimePeriod == GameManager.MaxTimePeriod;
        _programTitleLabel.AddThemeColorOverride("font_color", silent ? StaticProgramColor : LockedProgramColor);
        _programTextLabel.AddThemeColorOverride("font_color", silent ? StaticBodyTextColor : NormalBodyTextColor);
        _textScroll.ScrollVertical = 0;
        if (_radio.IsTuning)
        {
            _programTextLabel.Text = "正在调频…";
            return;
        }

        switch (channel)
        {
            case RadioChannel.Broadcast:
                StartBroadcast(game.GetRadioTextForCurrentDay());
                break;
            case RadioChannel.Music:
                _programTextLabel.Text = silent ? "滋滋滋...滋滋滋" : "请您欣赏音乐";
                break;
            default:
                _programTextLabel.Text = "收音机已关闭";
                break;
        }
    }

    private void StartBroadcast(string text)
    {
        _programTextLabel.Text = text.Length > 0 ? text : "今日暂无广播。";
        if (text.Length == 0) return;
        _revealedCharacters = 0;
        _characterCount = _programTextLabel.GetTotalCharacterCount();
        _programTextLabel.VisibleCharacters = 0;
        _talk.Play();
        SetTypingEnabled(true);
    }

    private void ApplyScaleTagVisual(Button button, Label label, bool active)
    {
        button.AddThemeStyleboxOverride("normal", active ? _scaleTagActiveStyle : _scaleTagInactiveStyle);
        button.AddThemeStyleboxOverride("hover", active ? _scaleTagActiveStyle : _scaleTagInactiveHoverStyle);
        button.AddThemeStyleboxOverride("pressed", _scaleTagActiveStyle);
        button.AddThemeStyleboxOverride("focus", _emptyFocus);
        label.AddThemeColorOverride("font_color", active ? ActiveScaleTextColor : InactiveScaleTextColor);
    }

    private static float PointerAngleDeg(Vector2 pos, Vector2 pivot)
    {
        Vector2 delta = pos - pivot;
        return Mathf.RadToDeg(Mathf.Atan2(delta.X, -delta.Y));
    }

    private static StyleBoxFlat MakeScaleTagStyle(Color bg, Color border) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthLeft = 2,
        BorderWidthTop = 2,
        BorderWidthRight = 2,
        BorderWidthBottom = 2,
        CornerRadiusTopLeft = 10,
        CornerRadiusTopRight = 10,
        CornerRadiusBottomLeft = 10,
        CornerRadiusBottomRight = 10
    };
}
