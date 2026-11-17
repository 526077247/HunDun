using System;
using System.Collections.Generic;

namespace HunDun
{
    /// <summary>单个 bundle 在清单里的三元组，对应 CDN 上 B[name] = [hash, builtin, size]。</summary>
    public sealed class BundleInfo
    {
        public string Hash = "";
        public bool Builtin;
        public long Size;
    }

    /// <summary>
    /// 清单接收结构：强类型接收 {version}.bytes 的 JSON（大驼峰，字段名一致，无需 JsonNode）。
    /// B 的值是异构三元组 [string, bool, number]，LitJson 无法直接映射成具名对象，
    /// 故按 Dictionary&lt;string, JsonData&gt; 接收，解析时在 Parse 里转成 BundleInfo。
    /// </summary>
    internal sealed class ManifestData
    {
        public int V;
        public Dictionary<string, LitJson.JsonData> B = new Dictionary<string, LitJson.JsonData>();
        public ManifestExtData Ext = new ManifestExtData();
        public HashSet<string> Optional = new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>清单 Ext 段：签名/加密预留字段。</summary>
    internal sealed class ManifestExtData
    {
        public string HashAlgo = "sha256";
        public string Sig = "";
        public string SigAlgo = "";
        public string KeyId = "";
        public Dictionary<string, string> Crypto = new Dictionary<string, string>();
    }

    /// <summary>
    /// 全量快照清单，对应 CDN 上的 {version}.bytes（纯 JSON，不是 protobuf 配置）。
    /// B 的三元组 [hash, builtin, size]；Ext 承载签名/加密预留字段。
    /// </summary>
    public sealed class VersionManifest
    {
        public int V;
        public Dictionary<string, BundleInfo> B = new Dictionary<string, BundleInfo>(StringComparer.Ordinal);
        public HashSet<string> Optional = new HashSet<string>(StringComparer.Ordinal);

        public string HashAlgo = "sha256";
        public string Sig = "";
        public string SigAlgo = "";
        public string KeyId = "";
        public string CryptoMode = "none";

        /// <summary>原文，落盘 active.json 时原样写回，保证签名可复核。</summary>
        public string RawJson = "";

        public static VersionManifest Parse(string json)
        {
            VersionManifest m = new VersionManifest { RawJson = json };
            if (string.IsNullOrWhiteSpace(json))
            {
                return m;
            }

            ManifestData data;
            try
            {
                data = JsonHelper.FromJson<ManifestData>(json);
            }
            catch (Exception)
            {
                return m;
            }
            if (data == null)
            {
                return m;
            }

            m.V = data.V;
            if (data.B != null)
            {
                foreach (KeyValuePair<string, LitJson.JsonData> kv in data.B)
                {
                    LitJson.JsonData arr = kv.Value;
                    if (arr == null || !arr.IsArray || arr.Count < 3)
                    {
                        continue;
                    }
                    m.B[kv.Key] = new BundleInfo
                    {
                        Hash = arr[0] != null && arr[0].IsString ? ((string)arr[0] ?? "") : "",
                        Builtin = arr[1] != null && arr[1].IsBoolean && (bool)arr[1],
                        Size = ToLong(arr[2]),
                    };
                }
            }

            if (data.Optional != null)
            {
                m.Optional = data.Optional;
            }

            ManifestExtData ext = data.Ext;
            if (ext != null)
            {
                m.HashAlgo = string.IsNullOrEmpty(ext.HashAlgo) ? "sha256" : ext.HashAlgo;
                m.Sig = ext.Sig ?? "";
                m.SigAlgo = ext.SigAlgo ?? "";
                m.KeyId = ext.KeyId ?? "";
                if (ext.Crypto != null && ext.Crypto.TryGetValue("mode", out string mode)
                    && !string.IsNullOrEmpty(mode))
                {
                    m.CryptoMode = mode;
                }
            }
            return m;
        }

        /// <summary>LitJson 把 JSON 数字按大小解析为 IsInt/IsLong/IsDouble，需分类型安全取整型。</summary>
        internal static long ToLong(LitJson.JsonData v)
        {
            if (v == null)
            {
                return 0;
            }
            if (v.IsLong)
            {
                return (long)v;
            }
            if (v.IsInt)
            {
                return (int)v;
            }
            if (v.IsDouble)
            {
                return (long)(double)v;
            }
            if (v.IsString && long.TryParse((string)v, out long parsed))
            {
                return parsed;
            }
            return 0;
        }
    }
}
