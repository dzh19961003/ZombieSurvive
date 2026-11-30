using MyProject;
using System;
using System.Globalization;
using System.Text.RegularExpressions;

internal static class BattleDescription
{
    private static readonly Regex Placeholder = new(@"\{(?:value=)?([^{}=]+)\}");

    internal static string StatusName(BattleStatus status)
    {
        string name = status?.Description?.Split('：', 2)[0];
        return string.IsNullOrWhiteSpace(name) ? "战斗状态" : name;
    }

    public static string Format(string text, Func<string, double?> resolve)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "暂无效果说明";

        return Placeholder.Replace(text, match =>
            resolve(match.Groups[1].Value.Trim())?.ToString("0.##", CultureInfo.InvariantCulture) ?? "—");
    }

    public static double? FirstValue(string text, Func<string, double?> resolve)
    {
        foreach (Match match in Placeholder.Matches(text ?? ""))
        {
            if (resolve(match.Groups[1].Value.Trim()) is double value)
                return value;
        }
        return null;
    }
}
