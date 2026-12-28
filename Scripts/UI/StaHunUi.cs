using Godot;
using MyProject;

public partial class StaHunUi : Control
{
    [Export] private Texture2D _rainIcon;
    [Export] private Texture2D _thunderstormIcon;
    private Texture2D _sunIcon;

    private static readonly (int Id, string Fallback, Color BgColor, Color BorderColor, Color TextColor)[] HungerStates =
    [
        (5, "饥饿", new Color(0.54f, 0.20f, 0.19f, 0.92f), new Color(0.86f, 0.45f, 0.42f, 0.72f), new Color("#ffe3de")),
        (6, "空腹", new Color(0.20f, 0.30f, 0.40f, 0.92f), new Color(0.46f, 0.62f, 0.76f, 0.68f), new Color("#dfeeff")),
        (7, "半饱", new Color(0.59f, 0.41f, 0.22f, 0.92f), new Color(0.85f, 0.66f, 0.42f, 0.68f), new Color("#fcf5e5")),
        (8, "饱腹", new Color(0.27f, 0.46f, 0.24f, 0.92f), new Color(0.56f, 0.78f, 0.48f, 0.70f), new Color("#ecffe3")),
    ];

    private HBoxContainer _slots;
    private Panel _stateTag;
    private Label _stateLabel;
    private Label _hungerCount;
    private Label _staminaValue;
    private Label _dayCount;
    private Label _weatherValue;
    private TextureRect _weatherIcon;
    private PlayerManager _player;
    private GameManager _game;

    private StyleBoxFlat _pipFilledStyle;
    private StyleBoxFlat _pipEmptyStyle;
    private readonly StyleBoxFlat[] _statePillStyles = new StyleBoxFlat[4];

    private static readonly Color EmptyStaminaColor = new("#ff7c70");
    private static readonly Color StaminaColor = new("#ecb96d");

    public override void _Ready()
    {
        _pipFilledStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.533f, 0.686f, 0.416f, 1f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.686f, 0.820f, 0.561f, 0.72f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusBottomLeft = 6
        };

        _pipEmptyStyle = new StyleBoxFlat
        {
            BgColor = new Color(0.012f, 0.051f, 0.086f, 0.92f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            BorderColor = new Color(0.224f, 0.408f, 0.522f, 0.68f),
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomRight = 6,
            CornerRadiusBottomLeft = 6
        };

        for (int i = 0; i < HungerStates.Length; i++)
        {
            var (_, _, bg, border, _) = HungerStates[i];
            _statePillStyles[i] = new StyleBoxFlat
            {
                BgColor = bg,
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = border,
                CornerRadiusTopLeft = 9,
                CornerRadiusTopRight = 9,
                CornerRadiusBottomRight = 9,
                CornerRadiusBottomLeft = 9
            };
        }

        var hunger = GetNode<Button>("Hunger");
        var stamina = GetNode<Button>("Stamina");
        ButtonPressScale.AttachButtonsWithClick(hunger, stamina);
        hunger.Pressed += EnterWarehouse;
        stamina.Pressed += () => UIManager.Instance?.ShowUI(Paths.TentUI);
        GetNode<Button>("Clock").Pressed += OpenDiaryReview;
        _slots = GetNode<HBoxContainer>("Hunger/Slots");
        _stateTag = GetNode<Panel>("Hunger/State");
        _stateLabel = _stateTag.GetNode<Label>("Label");
        _hungerCount = GetNode<Label>("Hunger/Value");
        _staminaValue = GetNode<Label>("Stamina/Value");
        _dayCount = GetNode<Label>("Clock/Title");
        _weatherValue = GetNode<Label>("Clock/Value");
        _weatherIcon = GetNode<TextureRect>("Clock/WeatherIcon");
        _sunIcon = _weatherIcon.Texture;

        // 主场景所有节点完成初始化后再读取玩家。
        CallDeferred(nameof(DeferredSetup));
    }

    private void DeferredSetup()
    {
        _player = PlayerManager.Instance;
        if (_player != null)
        {
            RefreshDisplay();
            _player.GetItem += RefreshDisplay;
        }

        _game = GameManager.Instance;
        if (_game != null)
        {
            RefreshClock(_game.CurrentTimePeriod, _game.DayCount);
            _game.TimeChanged += RefreshClock;
            _game.WeatherChanged += RefreshWeather;
        }
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_player))
            _player.GetItem -= RefreshDisplay;
        if (IsInstanceValid(_game))
        {
            _game.TimeChanged -= RefreshClock;
            _game.WeatherChanged -= RefreshWeather;
        }
    }

    private void RefreshDisplay()
    {
        int hunger = Mathf.Clamp(_player.Hunger, 0, PlayerManager.MaxHunger);
        for (int i = 0; i < _slots.GetChildCount(); i++)
        {
            var slot = _slots.GetChild<Panel>(i);
            slot.AddThemeStyleboxOverride("panel", i < hunger ? _pipFilledStyle : _pipEmptyStyle);
        }

        var (stateId, fallback, _, _, textColor) = HungerStates[hunger];
        _stateTag.AddThemeStyleboxOverride("panel", _statePillStyles[hunger]);
        _stateLabel.AddThemeColorOverride("font_color", textColor);
        _stateLabel.Text = ConfigManager.Instance != null &&
            ConfigManager.Instance.stateDic.TryGetValue(stateId, out var state) &&
            !string.IsNullOrEmpty(state.Name) ? state.Name : fallback;
        _hungerCount.Text = $"{hunger}/{PlayerManager.MaxHunger}";

        int stamina = _player.BaseStamina;
        _staminaValue.Text = stamina.ToString();
        _staminaValue.AddThemeColorOverride("font_color", stamina <= 0 ? EmptyStaminaColor : StaminaColor);
    }

    private void RefreshClock(int period, int day)
    {
        _dayCount.Text = $"第{day}天";
        RefreshWeather();
    }

    internal Texture2D GetWeatherIcon(GameManager.Weather weather) => weather switch
    {
        GameManager.Weather.Rain => _rainIcon,
        GameManager.Weather.Thunderstorm => _thunderstormIcon,
        _ => _sunIcon
    };

    private void RefreshWeather()
    {
        bool isNight = _game.CurrentTimePeriod >= GameManager.MaxTimePeriod;
        var weather = _game.CurrentWeather;
        bool storm = weather == GameManager.Weather.Thunderstorm;
        _weatherValue.AddThemeFontSizeOverride("font_size", storm ? 25 : 29);
        _weatherValue.Text = $"{_game.CurrentTimePeriodName} · {GameManager.GetWeatherName(weather)}";
        _weatherIcon.Texture = GetWeatherIcon(weather);
        _weatherIcon.Modulate = isNight ? new Color(0.76f, 0.85f, 0.98f, 0.92f) : Colors.White;
    }

    private void OpenDiaryReview()
    {
        var ui = UIManager.Instance;
        if (_game == null || ui == null || ui.IsSceneClickBlocked()) return;
        if (_game.CurrentTimePeriod == GameManager.MaxTimePeriod)
        {
            ui.ShowNightSummary();
            return;
        }
        if (ui.ShowUI(Paths.DiaryUI) is DiaryUI diary)
            diary.ShowCompleted(_game.DayCount, _game.GetDiaryTextForCurrentDay());
    }

    private void EnterWarehouse()
    {
        if (UIManager.Instance?.ShowUI(Paths.WarehouseUI) is WarehouseUI warehouse)
            warehouse.OpenFoodTab();
    }
}
