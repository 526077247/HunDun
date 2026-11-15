using System;
using System.Collections.Generic;
using Godot;

namespace HunDun
{
    /// <summary>
    /// Godot 侧配置字节读取。配置名单由运行期反射得出：语言配置取 LangType 枚举值，
    /// 业务配置取带 [Config] 标记的类型名；key 必须与配置类型的 Name 一致
    /// （GetConfig&lt;T&gt; 依赖此约定）。使用 res:// 而非文件系统相对路径，
    /// 保证导出 PCK 后仍可读取；不枚举目录，避免依赖 DirAccess 对挂载后 res:// 的可见性。
    /// </summary>
    public class ConfigLoader : IConfigLoader
    {
        private const string ConfigRoot = "res://AssetsPackage/Config";

        public ETTask GetAllConfigBytes(Dictionary<string, byte[]> output)
        {
            ETTask task = ETTask.Create(true);

            HashSet<string> names = new HashSet<string>();
            foreach (string lang in Enum.GetNames(TypeInfo<LangType>.Type))
            {
                names.Add(lang);
            }

            Dictionary<string, Type> allTypes = AssemblyManager.Instance?.GetTypes();
            if (allTypes != null)
            {
                // GetTypes 的 key 是 FullName，配置 key 必须用 type.Name。
                foreach (var pair in allTypes)
                {
                    Type type = pair.Value;
                    if (type.IsDefined(TypeInfo<ConfigAttribute>.Type, false))
                    {
                        names.Add(type.Name);
                    }
                }
            }
            else
            {
                Log.Warning("AssemblyManager 尚未初始化，跳过 [Config] 配置扫描");
            }

            foreach (string name in names)
            {
                string path = $"{ConfigRoot}/{name}.bytes";
                if (!FileAccess.FileExists(path))
                {
                    // 名单由代码推导，导表未跑时可能多出名字，不能像 GetOneConfigBytes 那样 Error。
                    Log.Warning($"配置名单中的文件缺失: {path}");
                    continue;
                }

                output[name] = FileAccess.GetFileAsBytes(path);
            }

            task.SetResult();
            return task;
        }

        public ETTask<byte[]> GetOneConfigBytes(string configName)
        {
            string path = $"{ConfigRoot}/{configName}.bytes";
            ETTask<byte[]> task = ETTask<byte[]>.Create(true);
            if (!FileAccess.FileExists(path))
            {
                Log.Error($"配置文件不存在: {path}");
                task.SetResult(null);
                return task;
            }

            task.SetResult(FileAccess.GetFileAsBytes(path));
            return task;
        }
    }
}
