using Godot;
using MyProject;

public partial class StaHunUi : Control
{
    [Export] public Texture2D FilledSlotTexture { get; set; }
    [Export] public Texture2D EmptySlotTexture { get; set; }

    private static readonly (int Id, string Fallback, Color Tint)[] HungerStates =
    [
        (5, "饥饿", new Color("#873e33")),
        (6, "空腹", new Color("#63503a")),
        (7, "半饱", new Color("#896033")),
        (8, "饱腹", new Color("#4c6437")),
    ];

    private HBoxContainer _slots;
    private TextureRect _stateTag;
    private Label _stateLabel;
    private Label _hungerCount;
    private Label _staminaValue;
    private static readonly Color EmptyStaminaColor = new("#ff7c70");

    public override void _Ready()
    {
        GetNode<Button>("Hunger").Pressed += EnterWarehouse;
        GetNode<Button>("Stamina").Pressed += () => UIManager.Instance?.ShowUI(Paths.TentUI);
        _slots = GetNode<HBoxContainer>("Hunger/Slots");
        _stateTag = GetNode<TextureRect>("Hunger/State");
        _stateLabel = _stateTag.GetNode<Label>("Label");
        _hungerCount = GetNode<Label>("Hunger/Count");
        _staminaValue = GetNode<Label>("Stamina/Readout/Value");

        // 主场景所有节点完成初始化后再读取玩家。
        CallDeferred(nameof(DeferredSetup));
    }

    private void DeferredSetup()
    {
        var player = PlayerManager.Instance;
        if (player == null)
        {
            GD.PrintErr("[StaHunUi] PlayerManager 未就绪，无法初始化状态栏");
            return;
        }

        RefreshDisplay();
        player.GetItem += RefreshDisplay;
    }

    public override void _ExitTree()
    {
        if (PlayerManager.Instance != null)
            PlayerManager.Instance.GetItem -= RefreshDisplay;
    }

    private void RefreshDisplay()
    {
        var player = PlayerManager.Instance;
        int hunger = Mathf.Clamp(player.Hunger, 0, PlayerManager.MaxHunger);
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
        int stamina = player.BaseStamina;
        _staminaValue.Text = stamina.ToString();
        if (stamina <= 0)
            _staminaValue.AddThemeColorOverride("font_color", EmptyStaminaColor);
        else
            _staminaValue.RemoveThemeColorOverride("font_color");
    }

    private void EnterWarehouse()
    {
        if (UIManager.Instance?.ShowUI(Paths.WarehouseUI) is WarehouseUI warehouse)
            warehouse.OpenFoodTab();
    }
}
