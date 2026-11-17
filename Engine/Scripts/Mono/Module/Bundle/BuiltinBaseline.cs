using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 基线接收结构：强类型接收 builtin_baseline.bytes（大驼峰，字段名一致，无需 JsonNode）。
    /// B 的值是纯字符串 hash（不同于清单的三元组）。
    /// </summary>
    internal sealed class BaselineData
    {
        public int BuiltinVersion;
        public Dictionary<string, string> B = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>
    /// 「一份半」里的那半份：首包内置只读基线。必须含各 bundle 的基线 hash ——
    /// 挂载与差异计算都靠它判断 builtin=true 的包是否被热更覆盖过（fillRemoteBundleInfos 语义）。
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
            if (string.IsNullOrWhiteSpace(json))
            {
                return baseline;
            }

            BaselineData data;
            try
            {
                data = JsonHelper.FromJson<BaselineData>(json);
            }
            catch (Exception)
            {
                return baseline;
            }
            if (data == null)
            {
                return baseline;
            }

            baseline.BuiltinVersion = data.BuiltinVersion;
            if (data.B != null)
            {
                foreach (KeyValuePair<string, string> kv in data.B)
                {
                    if (!string.IsNullOrEmpty(kv.Value))
                    {
                        baseline.B[kv.Key] = kv.Value;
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
