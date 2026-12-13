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
        if (_panel?.IsVisibleInTree() != true || input is not InputEventMouseButton { Pressed: true } click)
            return;

        var point = GetCanvasTransform().AffineInverse() * click.Position;
        if (!_panel.GetGlobalRect().HasPoint(point) && !GetGlobalRect().HasPoint(point))
            _panel.Hide();
    }

    internal void SetBreakdown(string personal, string building)
    {
        _personal.Text = personal;
        _building.Text = building;
    }
}
