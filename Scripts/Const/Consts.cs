
using System.Collections.Generic;

public static class Consts
{
    public const double UnarmedDamageMultiplier = 0.6;

    // 每天早晨起床判定当天白天是否为雨天的百分比概率（0~100，调试期先填 100）。
    public const int RainyDayChance = 100;
    // 已判定为雨天时，出现雷雨的百分比概率（0~100）。
    public const int ThunderstormChance = 30;

    // 普通探索牌二选一，调整仔细探索的百分比后，快速探索自动补足。
    public const int CarefulExploreChance = 40;
    public const int QuickExploreChance = 100 - CarefulExploreChance;

    // 选中快速探索后，普通探索事件落空的基础百分比。
    public const int QuickExploreMissChance = 30;

    // 消耗体力探索后独立判定，敌人与特殊事件卡优先。
    public const int GoldenBackpackChance = 10;
    public const int SafeHouseChancePerFlip = 2;
    public const int SafeHouseExploreStaminaRecovery = 5;
    public const double SafeHouseHealthRecovery = 0.20;

    // 有普通敌人池的房间，消耗体力探索后判定，低于强制卡和背包的优先级。
    public const int WanderingZombieChance = 20;
    public const int WanderingZombieTurns = 2;
    public const int WanderingZombieMaxPerRoom = 2;

    public const int ExploreNoiseCapacity = 10;
    public const int ExplorationNoiseEffectId = 10028;
    public const float ZombieExploreNoisePenalty = 1f;

    public static readonly List<int> carefulExploreProgress = new List<int> { 7, 8 };
    public static readonly List<int> quickExploreProgress = new List<int> { 15, 16, 17 };

    //搜索方式的展示等级：1=低 2=中 3=高
    //品质、进度是越高越好；噪音是越低越好（面板里按这个决定文字颜色）
    public static readonly int carefulQualityLevel = 2;     //仔细搜索 品质 中
    public static readonly int carefulProgressLevel = 1;    //         进度 低
    public static readonly int carefulNoiseLevel = 3;       //         噪音 高
    public static readonly int quickQualityLevel = 1;       //高效搜索 品质 低
    public static readonly int quickProgressLevel = 2;      //         进度 中
    public static readonly int quickNoiseLevel = 1;         //         噪音 低

    //把等级转成显示文字
    public static string GetLevelText(int level)
    {
        switch (level)
        {
            case 1: return "低";
            case 2: return "中";
            case 3: return "高";
            default: return "?";
        }
    }

    //每次训练基础经验值
    public static readonly int trainExp = 50;
    //每点智力增加的百分比经验获取效率
    public static readonly int expPerIntellect = 2;
    //建筑难度遇到丧尸概率
    public static int GetPropertyByDifficult(int difficulty)
    {
        int property = 0;
        switch (difficulty)
        {
            case 1:
                property = 10;
                break;
            case 2:
                property = 13;
                break;
            case 3:
                property = 16;
                break;
            case 4:
                property = 19;
                break;
            default:
                break;
        }
        return property;
    }

}
