using System;
using Godot;
using MyProject;

public partial class ExploreStatusBar : Control
{
    [Export] private Label hpLabel;
    [Export] private Label armorLabel;
    [Export] private Label staminaLabel;
    [Export] private Label bagLabel;
    [Export] private ProgressBar hpBar;
    [Export] private ProgressBar armorBar;
    [Export] private ProgressBar staminaBar;
    [Export] private ProgressBar bagBar;
    [Export] private Button bagButton;
    [Export] private PackedScene bagScene;
    [Export(PropertyHint.Range, "0,100")] private int bagWarningPercent = 90;

    private static readonly Color NormalColor = new("#fcf7e6");
    private static readonly Color WarnColor = new(1f, 0.35f, 0.3f);
    private static readonly Color BagFillNormal = new(0.31f, 0.769f, 0.961f, 1f);
    private GameManager game;
    private Node bagOwner;
    private StyleBoxFlat bagFillStyle;

    internal event Action StatsRefreshed;

    public override void _Ready()
    {
        if (bagBar?.GetThemeStylebox("fill") is StyleBoxFlat fill)
        {
            bagFillStyle = (StyleBoxFlat)fill.Duplicate();
            bagBar.AddThemeStyleboxOverride("fill", bagFillStyle);
        }
    }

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
        if (hpBar != null)
        {
            hpBar.MaxValue = Math.Max(1.0, player.MaxHp);
            hpBar.Value = Math.Clamp(player.Hp, 0.0, hpBar.MaxValue);
        }

        armorLabel.Text = player.Armor.ToString();
        if (armorBar != null)
        {
            double maxArmor = player.MaxArmor;
            armorBar.MaxValue = Math.Max(1.0, maxArmor);
            armorBar.Value = maxArmor > 0 ? Math.Clamp(player.Armor, 0.0, maxArmor) : 0.0;
        }

        SetStamina(player.ExploreStamina, player.MaxexploreStamina);
        RefreshBagUsage();
        StatsRefreshed?.Invoke();
    }

    public void SetStamina(int stamina, int maxStamina = 0)
    {
        staminaLabel.Text = stamina.ToString();
        staminaLabel.AddThemeColorOverride("font_color", new Color(stamina <= 0 ? "#ff7273" : "#ffb969"));
        if (staminaBar != null)
        {
            if (maxStamina > 0) staminaBar.MaxValue = maxStamina;
            staminaBar.Value = Math.Clamp(stamina, 0, staminaBar.MaxValue);
        }
    }

    private void RefreshBagUsage()
    {
        int usedSlots = game.BagItemDic.Count;
        int capacity = PlayerManager.Instance.BagNum;
        bagLabel.Text = $"{usedSlots} / {capacity}";
        bool warn = usedSlots * 100L > capacity * (long)bagWarningPercent;
        bagLabel.AddThemeColorOverride("font_color", warn ? WarnColor : NormalColor);
        if (bagBar != null)
        {
            bagBar.MaxValue = Math.Max(1, capacity);
            bagBar.Value = Math.Clamp(usedSlots, 0, bagBar.MaxValue);
        }
        if (bagFillStyle != null)
            bagFillStyle.BgColor = warn ? WarnColor : BagFillNormal;
    }

    private void OpenBag() => BagUI.OpenFor(bagOwner, bagScene, RefreshStats);
}
