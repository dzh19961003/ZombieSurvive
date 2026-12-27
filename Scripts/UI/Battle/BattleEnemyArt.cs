using Godot;
using MyProject;

// 遇敌预警和正式战斗使用同一条敌人配置。不同等级的敌人可以共用同一套立绘。
internal static class BattleEnemyArt
{
    internal const string Directory = "res://Assets/Images/UI/Battle/";

    internal static string DisplayName(Enemy enemy) =>
        string.IsNullOrWhiteSpace(enemy.Des) ? "未知丧尸" : enemy.Des;

    internal static Texture2D Pose(Enemy enemy, string suffix = "")
    {
        if (string.IsNullOrWhiteSpace(enemy.Image)) return null;
        string path = Directory + enemy.Image + suffix + ".png";
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    internal static int ThreatLevel(Enemy enemy) => System.Math.Clamp(enemy.Level, 0, 5);

    internal static TextureRect CreateSkull() => new()
    {
        Texture = GD.Load<Texture2D>(Directory + "battle_main_danger.tres"),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = Control.MouseFilterEnum.Ignore,
        CustomMinimumSize = new Vector2(48, 51)
    };
}
