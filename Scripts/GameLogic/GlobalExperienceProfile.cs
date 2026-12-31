using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 全局局外成长存档（独立于 user://save.json，新游戏不会清空）。
/// 统一读写 user://experience.cfg 中的局外经验余额、夜间总结领取记录与已激活的生存天赋。
/// </summary>
public static class GlobalExperienceProfile
{
    private const string ProfilePath = "user://experience.cfg";
    private const string ExpSection = "experience";
    private const string BalanceKey = "balance";
    private const string ClaimedKey = "claimed";
    private const string TalentSection = "survival_talents";
    private const string ActivatedKey = "activated";
    private const string ProgressionSection = "progression";
    private const string NormalClearedKey = "normal_cleared";
    private const string NewGameDraftSection = "new_game_setup";
    private const string DraftActiveKey = "active";
    private const string DraftTalentsKey = "talents";
    private const string DraftFreeUsedKey = "free_used";
    private const string DraftAdUsedKey = "ad_used";
    private const string DraftPaidUsedKey = "paid_used";
    private const string DraftDifficultyKey = "difficulty";
    private const int MaxPaidPriceStep = 57;

    public readonly record struct NewGameSetupDraft(
        bool Active,
        int[] TalentIds,
        int FreeRefreshesUsed,
        int AdRefreshesUsed,
        int PaidRefreshesUsed,
        int SelectedDifficulty);

    public static event Action<long> BalanceChanged;

    public static bool IsNormalDifficultyCleared()
    {
        using var cfg = LoadConfig(throwOnError: false);
        return cfg.GetValue(ProgressionSection, NormalClearedKey, false).AsBool();
    }

    public static void MarkNormalDifficultyCleared()
    {
        using var cfg = LoadConfig(throwOnError: false);
        if (cfg.GetValue(ProgressionSection, NormalClearedKey, false).AsBool())
            return;
        cfg.SetValue(ProgressionSection, NormalClearedKey, true);
        SaveAtomic(cfg);
    }

    public static NewGameSetupDraft LoadNewGameDraft()
    {
        using var cfg = LoadConfig(throwOnError: false);
        bool active = cfg.GetValue(NewGameDraftSection, DraftActiveKey, false).AsBool();
        if (!active)
            return new NewGameSetupDraft(false, Array.Empty<int>(), 0, 0, 0, 0);

        string raw = cfg.GetValue(NewGameDraftSection, DraftTalentsKey, "").AsString();
        var ids = new List<int>();
        foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (int.TryParse(part, out int id))
                ids.Add(id);
        }

        int freeUsed = Math.Max(0, cfg.GetValue(NewGameDraftSection, DraftFreeUsedKey, 0).AsInt32());
        int adUsed = Math.Max(0, cfg.GetValue(NewGameDraftSection, DraftAdUsedKey, 0).AsInt32());
        int difficulty = Math.Max(0, cfg.GetValue(NewGameDraftSection, DraftDifficultyKey, 0).AsInt32());
        int paidUsed = ReadPaidRefreshesUsed(cfg);
        return new NewGameSetupDraft(true, ids.ToArray(), freeUsed, adUsed, paidUsed, difficulty);
    }

    public static void SaveNewGameDraft(IReadOnlyList<int> talentIds, int freeRefreshesUsed, int adRefreshesUsed,
        int paidRefreshesUsed, int selectedDifficulty)
    {
        using var cfg = LoadConfig(throwOnError: false);
        cfg.SetValue(NewGameDraftSection, DraftActiveKey, true);
        cfg.SetValue(NewGameDraftSection, DraftTalentsKey, talentIds == null ? "" : string.Join(",", talentIds));
        cfg.SetValue(NewGameDraftSection, DraftFreeUsedKey, Math.Max(0, freeRefreshesUsed));
        cfg.SetValue(NewGameDraftSection, DraftAdUsedKey, Math.Max(0, adRefreshesUsed));
        cfg.SetValue(NewGameDraftSection, DraftPaidUsedKey, Math.Clamp(paidRefreshesUsed, 0, MaxPaidPriceStep));
        cfg.SetValue(NewGameDraftSection, DraftDifficultyKey, Math.Max(0, selectedDifficulty));
        SaveAtomic(cfg);
    }

    public static decimal GetNewGameRefreshCost(int paidRefreshesUsed)
    {
        // 第 57 步的价格已超过经验余额可保存的上限，使用 decimal 避免翻倍溢出。
        return 100m * (1L << Math.Clamp(paidRefreshesUsed, 0, MaxPaidPriceStep));
    }

    public static bool TryPayForNewGameRefresh(IReadOnlyList<int> talentIds, out long balance)
    {
        using var cfg = LoadConfig(throwOnError: true);
        balance = Math.Max(0L, cfg.GetValue(ExpSection, BalanceKey, 0L).AsInt64());
        int paidUsed = ReadPaidRefreshesUsed(cfg);
        decimal cost = GetNewGameRefreshCost(paidUsed);
        if (balance < cost || !cfg.GetValue(NewGameDraftSection, DraftActiveKey, false).AsBool())
            return false;

        balance -= (long)cost;
        cfg.SetValue(ExpSection, BalanceKey, balance);
        cfg.SetValue(NewGameDraftSection, DraftPaidUsedKey, paidUsed + 1);
        cfg.SetValue(NewGameDraftSection, DraftTalentsKey, string.Join(",", talentIds));
        SaveAtomic(cfg);
        BalanceChanged?.Invoke(balance);
        return true;
    }

    private static int ReadPaidRefreshesUsed(ConfigFile cfg)
    {
        return Math.Clamp(cfg.GetValue(NewGameDraftSection, DraftPaidUsedKey, 0).AsInt32(), 0, MaxPaidPriceStep);
    }

    public static void ClearNewGameDraft()
    {
        using var cfg = LoadConfig(throwOnError: false);
        if (!cfg.HasSection(NewGameDraftSection))
            return;
        cfg.EraseSection(NewGameDraftSection);
        SaveAtomic(cfg);
    }

    public static long GetBalance()
    {
        using var cfg = LoadConfig(throwOnError: false);
        return Math.Max(0L, cfg.GetValue(ExpSection, BalanceKey, 0L).AsInt64());
    }

    public static HashSet<string> GetActivatedTalents()
    {
        using var cfg = LoadConfig(throwOnError: false);
        string raw = cfg.GetValue(TalentSection, ActivatedKey, "").AsString();
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
            return result;

        foreach (string id in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            result.Add(id);
        return result;
    }

    public static (long BalanceBefore, bool Awarded) SettleDailyReward(string dayKey, int totalXp)
    {
        using var cfg = LoadConfig(throwOnError: true);
        long balance = Math.Max(0L, cfg.GetValue(ExpSection, BalanceKey, 0L).AsInt64());
        if (totalXp <= 0 || cfg.GetValue(ExpSection, ClaimedKey, "").AsString() == dayKey)
            return (balance, false);

        long next = balance + totalXp;
        cfg.SetValue(ExpSection, BalanceKey, next);
        cfg.SetValue(ExpSection, ClaimedKey, dayKey);
        SaveAtomic(cfg);
        BalanceChanged?.Invoke(next);
        return (balance, true);
    }

    public static bool TryActivateTalent(string talentId, int cost, out long newBalance)
    {
        using var cfg = LoadConfig(throwOnError: false);
        long balance = Math.Max(0L, cfg.GetValue(ExpSection, BalanceKey, 0L).AsInt64());
        var activated = ParseActivated(cfg);
        if (string.IsNullOrWhiteSpace(talentId) || activated.Contains(talentId) || cost < 0 || balance < cost)
        {
            newBalance = balance;
            return false;
        }

        balance -= cost;
        activated.Add(talentId);
        cfg.SetValue(ExpSection, BalanceKey, balance);
        cfg.SetValue(TalentSection, ActivatedKey, string.Join(",", activated.OrderBy(x => x, StringComparer.Ordinal)));
        SaveAtomic(cfg);
        newBalance = balance;
        BalanceChanged?.Invoke(balance);
        return true;
    }

    public static bool TryRefundTalent(string talentId, int refund, out long newBalance)
    {
        using var cfg = LoadConfig(throwOnError: false);
        long balance = Math.Max(0L, cfg.GetValue(ExpSection, BalanceKey, 0L).AsInt64());
        var activated = ParseActivated(cfg);
        if (string.IsNullOrWhiteSpace(talentId) || !activated.Contains(talentId) || refund < 0)
        {
            newBalance = balance;
            return false;
        }

        balance += refund;
        activated.Remove(talentId);
        cfg.SetValue(ExpSection, BalanceKey, balance);
        cfg.SetValue(TalentSection, ActivatedKey, string.Join(",", activated.OrderBy(x => x, StringComparer.Ordinal)));
        SaveAtomic(cfg);
        newBalance = balance;
        BalanceChanged?.Invoke(balance);
        return true;
    }

    private static ConfigFile LoadConfig(bool throwOnError)
    {
        var cfg = new ConfigFile();
        if (FileAccess.FileExists(ProfilePath))
        {
            Error err = cfg.Load(ProfilePath);
            if (err != Error.Ok)
            {
                if (throwOnError)
                    throw new System.IO.IOException("无法读取局外经验");
                GD.PushWarning($"[GlobalExperienceProfile] 读取 {ProfilePath} 失败：{err}");
            }
        }
        return cfg;
    }

    private static HashSet<string> ParseActivated(ConfigFile cfg)
    {
        string raw = cfg.GetValue(TalentSection, ActivatedKey, "").AsString();
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(raw))
            return set;
        foreach (string id in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            set.Add(id);
        return set;
    }

    private static void SaveAtomic(ConfigFile cfg)
    {
        string tmpPath = ProfilePath + ".tmp";
        if (cfg.Save(tmpPath) != Error.Ok || DirAccess.RenameAbsolute(tmpPath, ProfilePath) != Error.Ok)
            throw new System.IO.IOException("无法保存局外经验");
    }
}
