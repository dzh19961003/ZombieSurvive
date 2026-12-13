using Godot;
using System;

public partial class Door : Area2D
{
	// Called when the node enters the scene tree for the first time.
	public override void _Ready()
	{
		this.InputEvent += OnMousePressed;
	}

  
    // Called every frame. 'delta' is the elapsed time since the previous frame.
    public override void _Process(double delta)
	{
	}
    private void OnMousePressed(Node viewport, InputEvent @event, long shapeIdx)
    {
		if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.Left )
		{
			// 有全屏面板（探索界面等）盖在上面时，忽略这次点击
			if (UIManager.Instance.IsSceneClickBlocked()) return;
			OpenDoor();
        }
    }


    public void OpenDoor()
    {
        var game = GameManager.Instance;
        if (game.CurrentTimePeriod != GameManager.MaxTimePeriod)
        {
            var tips = (CommonTips)UIManager.Instance.ShowUI(Paths.ExploreDeparture);
            string current = game.CurrentTimePeriodName;
            string next = game.GetTimePeriodName(game.CurrentTimePeriod + 1);
            tips.SpawnTips("外出探索", $"现在出发，时间将从{current}推进到{next}。");
            tips.GetNode<Label>("%Before").Text = current;
            tips.GetNode<Label>("%After").Text = next;
            // 用 = 赋值（覆盖），不要用 += 累加，避免重复连接信号报错
            tips.OnConfirm = () =>
            {
                GameManager.Instance.BeginExplorationBattleSession();
                UIManager.Instance.HideUI(Paths.MainUI);
                UIManager.Instance.ShowUI("res://UI/Explore/ExploreMap.tscn");
                GameManager.Instance.AdvanceTime();
            };
            // 背包按钮：打开出门装物品界面（仓库+背包组合）
            tips.SetBagBtnVisible(true);
            tips.OnBag = () =>
            {
                UIManager.Instance.CreateUI("res://UI/Explore/Warehouse2UI.tscn");
            };
        }
        else
        {
            CommonTips tips = UIManager.Instance.ShowCommonTips("探索提示", "已经晚上了，外面非常危险，明天白天再探索吧");
            // 用 = 赋值（覆盖），不要用 += 累加，避免重复连接信号报错
            tips.OnConfirm = () =>
            {
                UIManager.Instance.HideUI("res://UI/CommonTips.tscn");
            };
        }
    }
}
