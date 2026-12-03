using Godot;
using Godot.Collections;

public partial class ExploreMap : Control
{
    private const string ScenePath = "res://UI/Explore/ExploreMap.tscn";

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

    private static void ConfirmReturnToBase()
    {
        var game = GameManager.Instance;
        var ui = UIManager.Instance;
        string message = game.CurrentTimePeriod == 3
            ? "已经晚上了，赶紧回基地吧"
            : "确定返回基地吗？（时间将切换到夜晚）";
        CommonTips tips = ui.ShowCommonTips("返回基地", message);
        tips.OnConfirm = () =>
        {
            ui.HideUI(ScenePath);
            ui.ShowUI(Paths.MainUI);

            while (game.CurrentTimePeriod != 3)
                game.AdvanceTime();

            game.EndExplorationBattleSession();
        };
    }
}
