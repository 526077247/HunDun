using System;
using System.Collections.Generic;
using System.IO;

namespace HunDun
{
    /// <summary>本地快照 ↔ 远端清单比出来的一个待更新条目。</summary>
    public sealed class BundleDiff
    {
        public string Name;
        public string Hash;
        public long Size;
        public bool Builtin;
        public bool Optional;
    }

    /// <summary>拉清单的结果。Manifest 非空即成功；Fatal=true 表示验签失败、不可降级。</summary>
    public sealed class ManifestFetch
    {
        public VersionManifest Manifest;
        public bool Fatal;

        public bool Ok
        {
            get { return Manifest != null; }
        }
    }

    /// <summary>
    /// Bundle 框架门面：清单获取 / 差异计算 / 下载落盘 / 原子提交 / 回滚。
    ///
    /// 这里只做「资源包的搬运与状态」，不含任何版本决策（灰度、AppVer 上限、强制更新），
    /// 也不关心 UI 与重启策略 —— 那些属于 Code 层的 Update 流程。
    /// 因此本类可被宿主与热更两侧共同调用，而热更更新 Code.dll 也不会改变它的行为。
    /// </summary>
    public static class BundleManager
    {
        // ------------------------------------------------------------------
        // 本地状态
        // ------------------------------------------------------------------

        public static BuiltinBaseline LoadBaseline()
        {
            return BuiltinBaseline.LoadFromRes();
        }

        /// <summary>当前生效的本地快照（active.json，缺失/损坏则回退首包基线）。</summary>
        public static VersionManifest LoadLocal(BuiltinBaseline baseline = null)
        {
            return BundleState.LoadActive(baseline ?? LoadBaseline());
        }

        public static bool HasLocalPack(string hash)
        {
            return !string.IsNullOrEmpty(hash) && File.Exists(BundleState.GetPackAbsolute(hash));
        }

        // ------------------------------------------------------------------
        // 远端清单
        // ------------------------------------------------------------------

        /// <summary>拉 {version}.bytes → 解析 → 验签。失败语义由调用方按 Fatal 区分。</summary>
        public static async ETTask<ManifestFetch> FetchManifestAsync(int version)
        {
            ManifestFetch result = new ManifestFetch();
            if (!BundleCdn.HasRoot)
            {
                Log.Warning("未配置 CDN 根地址，无法获取资源清单");
                return result;
            }

            byte[] raw = await BundleDownloader.GetBytes(BundleCdn.GetManifestUrl(version));
            if (raw == null || raw.Length == 0)
            {
                return result;
            }

            VersionManifest manifest;
            try
            {
                manifest = VersionManifest.Parse(System.Text.Encoding.UTF8.GetString(raw));
            }
            catch (Exception e)
            {
                Log.Warning("资源清单解析失败: " + e.Message);
                return result;
            }

            if (!BundleServices.Verifier.Verify(raw, manifest))
            {
                Log.Error("资源清单验签失败，拒绝更新");
                result.Fatal = true;
                return result;
            }

            result.Manifest = manifest;
            return result;
        }

        // ------------------------------------------------------------------
        // 差异
        // ------------------------------------------------------------------

        /// <summary>逐包比 hash，得待下载条目（内容寻址下 hash 相同即视为已就绪）。</summary>
        public static List<BundleDiff> Diff(VersionManifest local, VersionManifest remote)
        {
            List<BundleDiff> diffs = new List<BundleDiff>();
            if (remote == null)
            {
                return diffs;
            }

            foreach (KeyValuePair<string, BundleInfo> kv in remote.B)
            {
                string localHash = "";
                if (local != null && local.B.TryGetValue(kv.Key, out BundleInfo old))
                {
                    localHash = old.Hash;
                }
                if (localHash == kv.Value.Hash)
                {
                    continue;
                }
                diffs.Add(new BundleDiff
                {
                    Name = kv.Key,
                    Hash = kv.Value.Hash,
                    Size = kv.Value.Size,
                    Builtin = kv.Value.Builtin,
                    Optional = remote.Optional.Contains(kv.Key),
                });
            }
            return diffs;
        }

        /// <summary>
        /// 是否需要重启才能生效：builtin 包被覆盖、或非 optional 包有变化，都必须重新挂载 pck。
        /// optional 包（如按需下载的 ui_main）不逼重启。
        /// </summary>
        public static bool MustRestart(List<BundleDiff> diffs)
        {
            if (diffs == null)
            {
                return false;
            }
            foreach (BundleDiff d in diffs)
            {
                if (d.Builtin || !d.Optional)
                {
                    return true;
                }
            }
            return false;
        }

        public static long TotalSize(List<BundleDiff> diffs)
        {
            long total = 0;
            if (diffs != null)
            {
                foreach (BundleDiff d in diffs)
                {
                    total += d.Size;
                }
            }
            return total;
        }

        // ------------------------------------------------------------------
        // 下载 / 提交 / 回滚
        // ------------------------------------------------------------------

        /// <summary>逐个下载 + 校验；任一失败即整体失败（不提交 active，旧版本继续生效）。</summary>
        public static async ETTask<bool> DownloadAsync(List<BundleDiff> diffs,
            Action<string> onMessage = null, Action<long, long> onProgress = null)
        {
            if (diffs == null || diffs.Count == 0)
            {
                return true;
            }

            long total = TotalSize(diffs);
            long done = 0;
            onProgress?.Invoke(total, done);

            foreach (BundleDiff diff in diffs)
            {
                onMessage?.Invoke($"正在下载 {diff.Name} ...");
                bool ok = false;
                for (int retry = 0; retry < BundleSetting.MaxRetry && !ok; retry++)
                {
                    ok = await BundleDownloader.DownloadBundle(BundleCdn.GetBundleUrl(diff.Hash), diff.Hash);
                }
                if (!ok)
                {
                    Log.Error($"bundle 下载失败: {diff.Name} ({diff.Hash})");
                    return false;
                }
                done += diff.Size;
                onProgress?.Invoke(total, done);
            }
            return true;
        }

        /// <summary>全部校验通过后才原子替换 active.json；失败则本次更新不生效。</summary>
        public static bool Commit(VersionManifest remote)
        {
            if (remote == null)
            {
                return false;
            }
            if (!BundleState.SaveActive(remote))
            {
                Log.Error("写入 active.json 失败，本次更新不生效");
                return false;
            }
            return true;
        }

        /// <summary>清空 active 回退首包基线（下次启动生效）。</summary>
        public static bool Rollback()
        {
            return BundleState.ClearActive();
        }
    }
}
