using System;
using System.Collections.Generic;
using System.Text.Json;

namespace HunDun
{
    /// <summary>单个 bundle 在清单里的三元组，对应 CDN 上 b[name] = [hash, builtin, size]。</summary>
    public sealed class BundleInfo
    {
        public string Hash = "";
        public bool Builtin;
        public long Size;
    }

    /// <summary>
    /// 全量快照清单，对应 CDN 上的 {version}.bytes（纯 JSON，不是 protobuf 配置）。
    /// b 的三元组 [hash, builtin, size] 严格对齐 TaoWu；ext 承载签名/加密预留字段。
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
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("v", out JsonElement v))
                {
                    int.TryParse(v.ToString(), out m.V);
                }
                if (root.TryGetProperty("b", out JsonElement b))
                {
                    foreach (JsonProperty prop in b.EnumerateObject())
                    {
                        JsonElement arr = prop.Value;
                        if (arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() < 3)
                        {
                            continue;
                        }
                        m.B[prop.Name] = new BundleInfo
                        {
                            Hash = arr[0].GetString(),
                            Builtin = arr[1].ValueKind == JsonValueKind.True,
                            Size = arr[2].GetInt64(),
                        };
                    }
                }
                if (root.TryGetProperty("optional", out JsonElement opt) && opt.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement item in opt.EnumerateArray())
                    {
                        m.Optional.Add(item.GetString());
                    }
                }
                if (root.TryGetProperty("ext", out JsonElement ext) && ext.ValueKind == JsonValueKind.Object)
                {
                    m.HashAlgo = GetString(ext, "hashAlgo", m.HashAlgo);
                    m.Sig = GetString(ext, "sig", "");
                    m.SigAlgo = GetString(ext, "sigAlgo", "");
                    m.KeyId = GetString(ext, "keyId", "");
                    if (ext.TryGetProperty("crypto", out JsonElement crypto) && crypto.ValueKind == JsonValueKind.Object)
                    {
                        m.CryptoMode = GetString(crypto, "mode", "none");
                    }
                }
            }
            return m;
        }

        private static string GetString(JsonElement obj, string name, string fallback)
        {
            return obj.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.String
                ? e.GetString()
                : fallback;
        }
    }
}
