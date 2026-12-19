using Godot;

internal sealed class FacilityUpgradeLayout
{
    private readonly Control _frame;
    private readonly Control _effectsHeading;
    private readonly Control _effectsCard;
    private readonly (Control Node, float Top, float Bottom)[] _repairControls;
    private readonly float _frameTop;
    private readonly float _frameBottom;
    private readonly float _effectsHeight;

    internal FacilityUpgradeLayout(Control panel, Control requirementsHeading, Control requirements, Control button)
    {
        _frame = panel.GetParent() as Control;
        _frameTop = _frame?.OffsetTop ?? 0f;
        _frameBottom = _frame?.OffsetBottom ?? 0f;
        _effectsHeading = panel.GetNode<Control>("EffHeading");
        _effectsCard = panel.GetNode<Control>("EffectsCard");
        _effectsHeight = requirementsHeading.OffsetTop - _effectsHeading.OffsetTop;
        _repairControls = new[]
        {
            CaptureOffsets(requirementsHeading),
            CaptureOffsets(requirements),
            CaptureOffsets(button),
        };
    }

    internal void ApplyRepairMode(bool needsRepair)
    {
        _effectsHeading.Visible = !needsRepair;
        _effectsCard.Visible = !needsRepair;

        float removedHeight = needsRepair ? _effectsHeight : 0f;
        foreach (var (node, top, bottom) in _repairControls)
        {
            if (node == null) continue;
            node.OffsetTop = top - removedHeight;
            node.OffsetBottom = bottom - removedHeight;
        }

        if (_frame == null) return;
        // 保持面板居中，并保留按钮下方原有的留白。
        _frame.OffsetTop = _frameTop + removedHeight * 0.5f;
        _frame.OffsetBottom = _frameBottom - removedHeight * 0.5f;
    }

    private static (Control, float, float) CaptureOffsets(Control control) =>
        (control, control?.OffsetTop ?? 0f, control?.OffsetBottom ?? 0f);
}
