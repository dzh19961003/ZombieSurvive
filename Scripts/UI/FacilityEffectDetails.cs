using Godot;

public partial class FacilityEffectDetails : Button
{
    [Export] private string _detailTitle;

    private Panel _panel;
    private Label _personal;
    private Label _building;

    public override void _Ready()
    {
        _panel = GetNode<Panel>("Details");
        _panel.GetNode<Label>("Title").Text = _detailTitle;
        _personal = _panel.GetNode<Label>("PersonalValue");
        _building = _panel.GetNode<Label>("BuildingValue");
        Pressed += () => _panel.Visible = !_panel.Visible;
        VisibilityChanged += () =>
        {
            if (!IsVisibleInTree()) _panel.Hide();
        };
    }

    public override void _Input(InputEvent input)
    {
        if (_panel?.IsVisibleInTree() != true) return;
        if (input is InputEventMouseButton { Pressed: true }
            && !_panel.GetGlobalRect().HasPoint(GetGlobalMousePosition())
            && !GetGlobalRect().HasPoint(GetGlobalMousePosition()))
            _panel.Hide();
    }

    internal void SetBreakdown(string personal, string building)
    {
        _personal.Text = personal;
        _building.Text = building;
    }
}
