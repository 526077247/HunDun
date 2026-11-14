namespace HunDun
{
    /// <summary>
    /// 导表工具专用桩：生成的配置类引用 ConfigManager.GetConfig&lt;T&gt;()，
    /// Roslyn 动态编译时需要该类型存在，运行时由真正的 ConfigManager 提供实现。
    /// </summary>
    public class ConfigManager
    {
        public static T GetConfig<T>() where T : ProtoObject
        {
            return default;
        }
    }
}
