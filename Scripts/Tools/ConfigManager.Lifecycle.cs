namespace MyProject;

// 配置表脚本由插件生成。重载主场景时释放旧单例，允许新场景重新初始化配置。
public partial class ConfigManager
{
    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
    }
}
