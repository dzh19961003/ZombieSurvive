using Godot;
using MyProject;

public partial class ExploreRoomHeader : Control
{
    [Export] private Label hpLabel;
    [Export] private Label armorLabel;
    [Export] private Label staminaLabel;
    [Export] private Label bagLabel;
    [Export] private Button bagButton;
    [Export] private PackedScene bagScene;
    [Export] private Label titleLabel;
    [Export] private Label roomNameLabel;
    [Export] private Label roomProgressLabel;
    [Export] private ProgressBar roomProgressBar;
    [Export] private Label noiseLabel;
    [Export] private ProgressBar noiseBar;

    private static readonly Color NormalColor = new("#f4e7cd");
    private static readonly Color WarnColor = new(1f, 0.35f, 0.3f);
    private GameManager game;
    private BagUI openBag;

    public override void _Ready()
    {
        game = GameManager.Instance;
        bagButton.Disabled = game == null || PlayerManager.Instance == null
            || ConfigManager.Instance == null || UIManager.Instance == null;
        if (bagButton.Disabled) return;

        bagButton.Pressed += OpenBag;
        game.BagItemsChanged += RefreshBagUsage;
    }

    public override void _ExitTree()
    {
        if (game != null)
            game.BagItemsChanged -= RefreshBagUsage;
    }

    public void RefreshStats()
    {
        var player = PlayerManager.Instance;
        hpLabel.Text = player.Hp.ToString();
        armorLabel.Text = player.Armor.ToString();
        SetStamina(player.ExploreStamina);
        RefreshBagUsage();
    }

    private void RefreshBagUsage()
    {
        int usedSlots = game.BagItemDic.Count;
        int capacity = PlayerManager.Instance.BagNum;
        bagLabel.Text = $"{usedSlots}/{capacity}";
        bagLabel.AddThemeColorOverride("font_color", usedSlots * 10L > capacity * 9L ? WarnColor : NormalColor);
    }

    private void OpenBag()
    {
        if (IsInstanceValid(openBag)) return;

        openBag = bagScene.Instantiate<BagUI>();
        openBag.ConsumableUsed += RefreshStats;
        GetParent().AddChild(openBag);
        openBag.closeBtn.FocusMode = FocusModeEnum.All;
        openBag.closeBtn.GrabFocus();
    }

    public void SetLocation(string buildingName, string roomName)
    {
        titleLabel.Text = buildingName;
        roomNameLabel.Text = roomName;
    }

    public void SetStamina(int stamina)
    {
        staminaLabel.Text = stamina.ToString();
    }

    public void SetProgress(int remaining, int total)
    {
        total = Mathf.Max(0, total);
        int explored = total - Mathf.Clamp(remaining, 0, total);
        roomProgressBar.MaxValue = Mathf.Max(1, total);
        roomProgressBar.Value = explored;
        roomProgressLabel.Text = $"{explored}/{total}";
    }

    public void SetNoise(int noise)
    {
        noise = Mathf.Clamp(noise, 0, 100);
        noiseBar.Value = noise;
        noiseLabel.Text = $"{noise}%";
    }
}
