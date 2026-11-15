using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 「一份半」里的那半份：首包内置只读基线。必须含各 bundle 的基线 hash ——
    /// 挂载与差异计算都靠它判断 builtin=true 的包是否被热更覆盖过（TaoWu fillRemoteBundleInfos 语义）。
    /// 用 .bytes 扩展名是因为现有 include_filter="*.bytes,*.dll,*.pdb" 已覆盖，无需改导出预设。
    /// </summary>
    public sealed class BuiltinBaseline
    {
        public const string ResPath = BundleSetting.BaselineResPath;

        public int BuiltinVersion;
        public Dictionary<string, string> B = new Dictionary<string, string>(StringComparer.Ordinal);

        public static BuiltinBaseline Parse(string json)
        {
            BuiltinBaseline baseline = new BuiltinBaseline();
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("builtinVersion", out JsonElement v))
                {
                    int.TryParse(v.ToString(), out baseline.BuiltinVersion);
                }
                if (root.TryGetProperty("b", out JsonElement b))
                {
                    foreach (JsonProperty prop in b.EnumerateObject())
                    {
                        baseline.B[prop.Name] = prop.Value.ToString();
                    }
                }
            }
            return baseline;
        }

        public static BuiltinBaseline LoadFromRes()
        {
            if (!FileAccess.FileExists(ResPath))
            {
                return null;
            }
            try
            {
                string json = Encoding.UTF8.GetString(FileAccess.GetFileAsBytes(ResPath));
                return Parse(json);
            }
            catch (Exception e)
            {
                Log.Warning("builtin_baseline 读取失败: " + e.Message);
                return null;
            }
        }

        /// <summary>基线的 hash 集合，供挂载阶段判断「该 pck 由首包提供、本地无需补丁文件」。</summary>
        public HashSet<string> ToHashSet()
        {
            return new HashSet<string>(B.Values, StringComparer.Ordinal);
        }
    }
}
