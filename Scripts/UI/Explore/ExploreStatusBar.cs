using System;
using Godot;
using MyProject;

public partial class ExploreStatusBar : Control
{
    [Export] private Label hpLabel;
    [Export] private Label armorLabel;
    [Export] private Label staminaLabel;
    [Export] private Label bagLabel;
    [Export] private Button bagButton;
    [Export] private PackedScene bagScene;
    [Export(PropertyHint.Range, "0,100")] private int bagWarningPercent = 90;

    private static readonly Color NormalColor = new("#fcf7e6");
    private static readonly Color WarnColor = new(1f, 0.35f, 0.3f);
    private GameManager game;
    private Node bagOwner;

    internal event Action StatsRefreshed;

    internal bool BindToGame(Node owner)
    {
        game = GameManager.Instance;
        bool ready = game != null && PlayerManager.Instance != null && ConfigManager.Instance != null;
        bagButton.Disabled = !ready || UIManager.Instance == null;
        if (!ready) return false;

        bagOwner = owner;
        if (!bagButton.Disabled) bagButton.Pressed += OpenBag;
        game.BagItemsChanged += RefreshBagUsage;
        return true;
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(game))
            game.BagItemsChanged -= RefreshBagUsage;
    }

    public void RefreshStats()
    {
        var player = PlayerManager.Instance;
        hpLabel.Text = player.Hp.ToString();
        armorLabel.Text = player.Armor.ToString();
        SetStamina(player.ExploreStamina);
        RefreshBagUsage();
        StatsRefreshed?.Invoke();
    }

    public void SetStamina(int stamina)
    {
        staminaLabel.Text = stamina.ToString();
        staminaLabel.AddThemeColorOverride("font_color", new Color(stamina <= 0 ? "#ff7273" : "#ffb969"));
    }

    private void RefreshBagUsage()
    {
        int usedSlots = game.BagItemDic.Count;
        int capacity = PlayerManager.Instance.BagNum;
        bagLabel.Text = $"{usedSlots}/{capacity}";
        bool warn = usedSlots * 100L > capacity * (long)bagWarningPercent;
        bagLabel.AddThemeColorOverride("font_color", warn ? WarnColor : NormalColor);
    }

    private void OpenBag() => BagUI.OpenFor(bagOwner, bagScene, RefreshStats);
}
