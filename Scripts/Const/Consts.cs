
using System.Collections.Generic;

public static class Consts
{
    public const double UnarmedDamageMultiplier = 0.6;

    // 破门日 -> enemy.json 敌人 ID。同一套立绘，按波次从 1 级升至 4 级。
    public static readonly IReadOnlyDictionary<int, int> ZombieBreachDays = new Dictionary<int, int>
    {
        [5] = 2, [10] = 6, [15] = 14, [20] = 23
    };
    public const int ZombieGatheringDays = 2;

    public const int GuaranteedSunnyDays = 2;
    // 每天早晨起床判定当天白天是否为雨天的百分比概率（0~100）。
    public const int RainyDayChance = 20;
    // 已判定为雨天时，出现雷雨的百分比概率（0~100）。
    public const int ThunderstormChance = 30;

    // 普通探索牌二选一，调整仔细探索的百分比后，快速探索自动补足。
    public const int CarefulExploreChance = 40;
    // 快速搜索落空百分比，同房间连续落空达到上限后下次必出。
    public const int QuickExploreMissChance = 50;
    public const int QuickExploreMaxMisses = 2;
    public const double QuickSearchSeconds = 0.8;
    public const double CarefulSearchSeconds = 2.0;

    // 快速搜索独立结算。房间四类物资的 0～5 档分别换算成下列权重，未标注也能抽到。
    public static readonly int[] QuickSupplyWeights = [1, 3, 5, 9, 13, 17];
    public const int QuickEquipmentMaterialChance = 70; // 百分比，剩余为家具材料
    // 建筑星级 -> 绿、蓝、紫、橙。家具材料没有绿档，绿档也取蓝池。
    public static readonly IReadOnlyDictionary<int, int[]> QuickRarityWeightsByStars = new Dictionary<int, int[]>
    {
        [1] = [70, 20, 7, 3],
        [2] = [50, 35, 10, 5],
        [3] = [30, 45, 15, 10],
        [4] = [20, 40, 25, 15],
        [5] = [10, 30, 35, 25],
    };

    // 固定 item_pool ID 按绿、蓝、紫、橙排列。扩池只往表内对应行添加物品。
    public static readonly int[] QuickFoodPools = [9101, 9102, 9103, 9104];
    public static readonly int[] QuickMedicinePools = [9201, 9202, 9203, 9204];
    public static readonly int[] QuickEquipmentPools = [9301, 9302, 9303, 9304];
    public static readonly int[] QuickEquipmentMaterialPools = [9401, 9402, 9403, 9404];
    public static readonly int[] QuickFurnitureMaterialPools = [9502, 9502, 9503, 9504];

    // 数量权重从 1 件起依次排列。只抽一次物品，整批同种。
    public static readonly int[] QuickMaterialCounts = [65, 20, 10, 5];
    public static readonly int[] QuickFoodCounts = [80, 20];
    public static readonly int[] QuickMedicineCounts = [90, 10];
    public static readonly int[] QuickEquipmentCounts = [100];

    // 同一主题的工具变体共用首个入口 ID。只用于去重，实际抽取仍用各入口的配置权重。
    public static int CarefulThemeId(int entryId) => entryId switch
    {
        6384 => 6380, // 大厅：加厚保温配送箱
        6474 => 6470, // 制作区：翻板上的两份外卖
        6687 => 6680, // 物料仓库：红柜里的斧头
        6634 => 6630, // 冷库：自己会跑的车
        _ => entryId
    };

    // 仔细搜索和支线的事件奖励沿用原容器权重，独立于快速搜索。
    // 所有容器类别共用。键为建筑星级，四列依次对应物品稀有度 1～4。
    // 按各行权重之和计算概率，二星原始权重合计为 110。
    public static readonly IReadOnlyDictionary<int, (int Rarity1, int Rarity2, int Rarity3, int Rarity4)>
        ExploreContainerWeightsByStars = new Dictionary<int, (int, int, int, int)>
        {
            [1] = (60, 25, 10, 5),
            [2] = (40, 45, 15, 10),
            [3] = (25, 35, 25, 15),
            [4] = (15, 35, 30, 20),
            [5] = (10, 20, 40, 30),
        };

    // 消耗体力探索后独立判定，敌人与特殊事件卡优先。
    public const int GoldenBackpackChance = 10;
    public const int SafeHouseChancePerFlip = 2;
    public const int SafeHouseExploreStaminaRecovery = 5;
    public const double SafeHouseHealthRecovery = 0.20;

    // 有普通敌人池的房间，消耗体力探索后判定，与背包和安全屋同优先度。
    public const int WanderingZombieChance = 20;
    public const int WanderingZombieTurns = 2;
    public const int WanderingZombieMaxPerRoom = 2;

    public const int ExploreNoiseCapacity = 10;
    public const int ExplorationNoiseEffectId = 10031;
    public const float ZombieExploreNoisePenalty = 1f;

    //每次训练基础经验值
    public static readonly int trainExp = 50;
    //每点智力增加的百分比经验获取效率
    public static readonly int expPerIntellect = 2;
    // ========== 楼顶角色头顶对话框配置（方案 A · 暖米纸签风） ==========
    // 1. 自动触发（每 10 秒按优先度从低到高判断，优先度数值越小越优先）：
    //   （1）优先度 1：当角色饱食度为 1 时，文本：好饿...得找点吃的了
    //   （2）优先度 2：当某个家具满足解锁条件时，文本：XX（家具名）应该能够修好了
    //   （3）优先度 3：当某个家具满足升级条件时，文本：我应该可以把XX（家具名）改的更好用一些
    public const double RooftopBubbleAutoTriggerIntervalSeconds = 10.0;
    public const double RooftopBubbleTypeCharsPerSecond = 14.0;
    public const double RooftopBubbleHoldSeconds = 3.5;

    public readonly record struct RooftopDialogueRule(
        string Id,
        int Priority,
        string TriggerDescription,
        string TextTemplate
    );

    public const string RooftopDialogueIdHungry = "hungry";
    public const string RooftopDialogueIdFurnitureUnlock = "furniture_unlock";
    public const string RooftopDialogueIdFurnitureUpgrade = "furniture_upgrade";

    public const string RooftopDialogueHungryText = "好饿...得找点吃的了";
    public const string RooftopDialogueUnlockFurnitureTemplate = "{0}应该能够修好了";
    public const string RooftopDialogueUpgradeFurnitureTemplate = "我应该可以把{0}改的更好用一些";

    public static readonly IReadOnlyList<RooftopDialogueRule> RooftopAutoDialogues = new RooftopDialogueRule[]
    {
        new(
            Id: RooftopDialogueIdHungry,
            Priority: 1,
            TriggerDescription: "1.自动触发（每10秒）：当角色饱食度为1时（优先度1，越低越优先）",
            TextTemplate: RooftopDialogueHungryText
        ),
        new(
            Id: RooftopDialogueIdFurnitureUnlock,
            Priority: 2,
            TriggerDescription: "1.自动触发（每10秒）：当某个家具满足解锁条件时（优先度2，{0}为家具名）",
            TextTemplate: RooftopDialogueUnlockFurnitureTemplate
        ),
        new(
            Id: RooftopDialogueIdFurnitureUpgrade,
            Priority: 3,
            TriggerDescription: "1.自动触发（每10秒）：当某个家具满足升级条件时（优先度3，{0}为家具名）",
            TextTemplate: RooftopDialogueUpgradeFurnitureTemplate
        ),
    };

}
