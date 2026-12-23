using Godot;
using MyProject;

public partial class States : Control
{
    private const int DefaultNameFontSize = 25;
    private const int MinNameFontSize = 18;
    private static readonly Color PositiveTopStripe = Color.FromHtml("#62c484");
    private static readonly Color NegativeTopStripe = Color.FromHtml("#d95b55");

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
        bool positive = state.Positive == 1;
        StateName.Text = state.Name;
        FitStateName(state.Name);
        HitArea.TooltipText = state.Name;
        Background.ThemeTypeVariation = positive ? "PropertyPositive" : "PropertyNegative";
        StateName.AddThemeColorOverride("font_color",
            Color.FromHtml(positive ? "#e8f9ee" : "#ffeae8"));

        var topAccent = Background.GetNodeOrNull<ColorRect>("TopAccent");
        if (topAccent != null)
            topAccent.Color = positive ? PositiveTopStripe : NegativeTopStripe;

        int remaining = PlayerManager.Instance != null ? PlayerManager.Instance.GetStateRemainingDays(ID) : state.Time;
        TimeLen.Text = $"{remaining} 天";
        var durationColor = Color.FromHtml(positive ? "#a8e0b6" : "#f5b8b4");
        TimeLen.AddThemeColorOverride("font_color", durationColor);
        DurationIcon.Modulate = durationColor;
    }

    private void FitStateName(string text)
    {
        var font = StateName.GetThemeFont("font");
        float availWidth = Mathf.Max(CustomMinimumSize.X, Size.X) - 18f;
        int fontSize = DefaultNameFontSize;
        while (fontSize > MinNameFontSize && font.GetStringSize(text, fontSize: fontSize).X > availWidth)
            fontSize--;
        StateName.AddThemeFontSizeOverride("font_size", fontSize);
    }

    private void OpenDetails()
    {
        if (!Visible || UIManager.Instance == null) return;
        var details = (DetailsState)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsState.tscn");
        details.Initail(ID);
    }
}
