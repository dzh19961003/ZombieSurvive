using Godot;
using MyProject;

public partial class States : Control
{
    public int ID;

    [Export] public Panel Background;
    [Export] public Button HitArea;
    [Export] public Label StateName;
    [Export] public TextureRect DurationIcon;
    [Export] public Label TimeLen;

    public override void _Ready()
    {
        HitArea.Pressed += OpenDetails;
        InitialState();
    }

    public void InitialState()
    {
        if (ConfigManager.Instance == null || !ConfigManager.Instance.stateDic.TryGetValue(ID, out var state))
        {
            Hide();
            return;
        }

        Show();
        StateName.Text = state.Name;
        HitArea.TooltipText = state.Name;
        Background.ThemeTypeVariation = state.Positive == 1 ? "PropertyPositive" : "PropertyNegative";
        StateName.AddThemeColorOverride("font_color",
            Color.FromHtml(state.Positive == 1 ? "#d5fae0" : "#ffd8d5"));

        int remaining = PlayerManager.Instance != null ? PlayerManager.Instance.GetStateRemainingDays(ID) : state.Time;
        TimeLen.Text = $"{remaining} 天";
        var durationColor = Color.FromHtml(state.Positive == 1 ? "#b1e4b7" : "#ffc3c0");
        TimeLen.AddThemeColorOverride("font_color", durationColor);
        DurationIcon.Modulate = durationColor;
    }

    private void OpenDetails()
    {
        if (!Visible || UIManager.Instance == null) return;
        var details = (DetailsState)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsState.tscn");
        details.Initail(ID);
    }
}
