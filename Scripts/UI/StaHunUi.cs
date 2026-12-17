using Godot;
using MyProject;

public partial class StaHunUi : Control
{
    [Export] public Texture2D FilledSlotTexture { get; set; }
    [Export] public Texture2D EmptySlotTexture { get; set; }

    private static readonly (int Id, string Fallback, Color Tint)[] HungerStates =
    [
        (5, "饥饿", new Color("#ffa49e")),
        (6, "空腹", new Color("#c3cfeb")),
        (7, "半饱", Colors.White),
        (8, "饱腹", new Color("#c4ffab")),
    ];

    private HBoxContainer _slots;
    private TextureRect _stateTag;
    private Label _stateLabel;
    private Label _hungerCount;
    private Label _staminaValue;
    private Label _dayCount;
    private Label _weatherValue;
    private PlayerManager _player;
    private GameManager _game;
    private static readonly Color EmptyStaminaColor = new("#ff7c70");
    private static readonly Color StaminaColor = new("#e4ba7b");

    public override void _Ready()
    {
        GetNode<Button>("Hunger").Pressed += EnterWarehouse;
        GetNode<Button>("Stamina").Pressed += () => UIManager.Instance?.ShowUI(Paths.TentUI);
        GetNode<Button>("Clock").Pressed += OpenDiaryReview;
        _slots = GetNode<HBoxContainer>("Hunger/Slots");
        _stateTag = GetNode<TextureRect>("Hunger/State");
        _stateLabel = _stateTag.GetNode<Label>("Label");
        _hungerCount = GetNode<Label>("Hunger/Value");
        _staminaValue = GetNode<Label>("Stamina/Value");
        _dayCount = GetNode<Label>("Clock/Title");
        _weatherValue = GetNode<Label>("Clock/Value");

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
        }
    }

    public override void _ExitTree()
    {
        if (IsInstanceValid(_player))
            _player.GetItem -= RefreshDisplay;
        if (IsInstanceValid(_game))
            _game.TimeChanged -= RefreshClock;
    }

    private void RefreshDisplay()
    {
        int hunger = Mathf.Clamp(_player.Hunger, 0, PlayerManager.MaxHunger);
        for (int i = 0; i < _slots.GetChildCount(); i++)
        {
            var slot = _slots.GetChild<TextureRect>(i);
            slot.Texture = i < hunger ? FilledSlotTexture : EmptySlotTexture;
        }

        var (stateId, fallback, tint) = HungerStates[hunger];
        _stateTag.SelfModulate = tint;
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
        _weatherValue.Text = $"{_game.GetTimePeriodName(period)} · 晴";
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
