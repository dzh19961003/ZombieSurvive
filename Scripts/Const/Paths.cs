// ============================================================
//  UIPaths — 所有UI面板路径统一放这里
//
//  用法：
//    UIManager.Instance.ShowPanel(UIPaths.Shop);
//    UIManager.Instance.HidePanel(UIPaths.Shop);
//
//  规则：
//    每新建一个面板.tscn，在这里加一行 public const string Xxx = "路径";
//    路径用完整的 "res://" 开头。
// ============================================================

public static class Paths
{
    //UI面板路径：
    public const string MainUI = "res://UI/MainUI.tscn";
    public const string PropertyUI = "res://UI/PropertyUI.tscn";
    public const string WarehouseUI = "res://UI/WarehouseUI.tscn";
    public const string DoorUI = "res://UI/DoorUI.tscn";
    public const string ExploreDeparture = "res://UI/Explore/ExploreDeparture.tscn";
    public const string DepartureTransition = "res://UI/Explore/DepartureTransition.tscn";
    public const string ExploreMap = "res://UI/Explore/ExploreMap.tscn";
    public const string ExploreAgain = "res://UI/Explore/ExploreAgain.tscn";
    public const string WorkstationUI = "res://UI/WorkstationUI.tscn";
    public const string TrainUI = "res://UI/TrainUI.tscn";
    public const string TentUI = "res://UI/TentUI.tscn";
    public const string PlantUI = "res://UI/PlantUI.tscn";
    public const string RadioUI = "res://UI/RadioUI.tscn";
    public const string FurnitureActivityPopup = "res://UI/FurnitureActivityPopup.tscn";
    public const string AttributeUpgradeNotice = "res://UI/AttributeUpgradeNotice.tscn";
    public const string AttributeExpNotice = "res://UI/AttributeExpNotice.tscn";
    public const string HungerGainNotice = "res://UI/HungerGainNotice.tscn";
    public const string StatusGainNotice = "res://UI/StatusGainNotice.tscn";
    public const string ItemPickupFeed = "res://UI/ItemPickupFeed.tscn";
    public const string DiaryUI = "res://UI/DiaryUI.tscn";
    public const string StartMenu = "res://UI/StartMenu.tscn";
    public const string RooftopSpeechBubble = "res://UI/RooftopSpeechBubble.tscn";

    //场景路径：
    //public const string Main = "res://Scene/main.tscn";



    // 以后每新建一个面板，就在下面继续加
}
