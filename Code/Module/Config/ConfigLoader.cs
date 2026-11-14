using System.Collections.Generic;
using Godot;

namespace HunDun
{
    /// <summary>
    /// Godot 侧配置字节读取。固定从 res://AssetsPackage/Config 枚举，
    /// key 为不带扩展名的文件名，必须与配置类型的 Name 一致（GetConfig&lt;T&gt; 依赖此约定）。
    /// 使用 res:// 而非文件系统相对路径，保证导出 PCK 后仍可读取。
    /// </summary>
    public class ConfigLoader : IConfigLoader
    {
        private const string ConfigRoot = "res://AssetsPackage/Config";

        public ETTask GetAllConfigBytes(Dictionary<string, byte[]> output)
        {
            ETTask task = ETTask.Create(true);
            DirAccess dir = DirAccess.Open(ConfigRoot);
            if (dir == null)
            {
                Log.Error($"配置目录不存在: {ConfigRoot}");
                task.SetResult();
                return task;
            }

            foreach (string file in dir.GetFiles())
            {
                if (!file.EndsWith(".bytes")) continue;
                string key = file.Substring(0, file.Length - ".bytes".Length);
                output[key] = FileAccess.GetFileAsBytes($"{ConfigRoot}/{file}");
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
