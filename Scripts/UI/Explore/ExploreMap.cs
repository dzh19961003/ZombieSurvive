using Godot;
using Godot.Collections;

public partial class ExploreMap : Control
{
    [Export] public Buildings[] buildings;
    [Export] public TextureButton backBtn;

    public override void _Ready()
    {
        if (GameManager.Instance == null)
            return;

        backBtn.Pressed += ConfirmReturnToBase;
        InitialMap(new Array<int> { 5, 4, 3, 2, 1 });
    }

    public void InitialMap(Array<int> buildingArry)
    {
        GameManager.Instance.exploreState = 1;
        GameManager.Instance.exploreLayer = 1;
        for (int i = 0; i < buildingArry.Count; i++)
            buildings[i].InitialBuilding(buildingArry[i]);
    }

    private void ConfirmReturnToBase()
    {
        var game = GameManager.Instance;
        var ui = UIManager.Instance;
        string message = game.CurrentTimePeriod == 3
            ? "已经晚上了，赶紧回基地吧"
            : "确定返回基地吗？（时间将切换到夜晚）";
        CommonTips tips = ui.ShowCommonTips("返回基地", message);
        var rooftop = GetTree().GetFirstNodeInGroup("base_facility_anchors");
        tips.OnConfirm = rooftop.GetNode<Door>("Door").ReturnToBase;
    }
}
