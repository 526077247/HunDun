using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 资源热更阶段 0（宿主层，首包内置、不可被热更替换）。
    ///
    /// 必须在 CodeLoader.Start() 之前执行：code bundle 里就包含 Code.dll 与更新 UI，
    /// 只有先挂载补丁 pck，后续 Assembly.Load 读到的才是新版本。
    ///
    /// 只挂 active.json 当前快照指向的 hash，不累积历史包（内容寻址 + 全量快照）。
    /// 原子性：先对全部条目做「完整性 + sha256」预检，全部通过才统一 LoadResourcePack；
    /// 任一失败就删除 active.json 整体回退首包基线，避免挂一半导致新旧资源混用。
    ///
    /// 与 Update 流程解耦：这里只依赖同目录的 BundleManifest / BuiltinBaseline / BundleState，
    /// 不引用 Code 层任何类型，因此热更换掉 Code.dll 也不影响挂载行为。
    /// </summary>
    public static class HotfixPackLoader
    {
        public const string BaselineResPath = BundleSetting.BaselineResPath;

        public static int MountedCount { get; private set; }
        public static int BuiltinCount { get; private set; }
        public static string RollbackReason { get; private set; } = "";

        public static void Apply()
        {
            MountedCount = 0;
            BuiltinCount = 0;
            RollbackReason = "";

            string active = BundleState.ActiveAbsolute;
            GD.Print("[HotfixPack] active=" + active);
            if (!File.Exists(active))
            {
                GD.Print("[HotfixPack] 无 active.json，使用首包基线");
                return;
            }

            HashSet<string> baseline = LoadBaselineHashes();

            VersionManifest manifest;
            try
            {
                manifest = VersionManifest.Parse(File.ReadAllText(active));
            }
            catch (Exception e)
            {
                Rollback("active.json 解析失败: " + e.Message);
                return;
            }

            // 预检：hash 与首包基线相同的条目由首包提供，无需本地 pck；
            // 其余必须有本地补丁文件且 sha256 与文件名一致。
            List<string> toMount = new List<string>();
            foreach (KeyValuePair<string, BundleInfo> kv in manifest.B)
            {
                string hash = kv.Value.Hash;
                string pack = BundleState.GetPackAbsolute(hash);
                if (!File.Exists(pack))
                {
                    if (baseline.Contains(hash))
                    {
                        BuiltinCount++;
                        continue;
                    }
                    Rollback($"补丁 pck 缺失 {kv.Key}/{hash}");
                    return;
                }

                string actual;
                try
                {
                    actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pack))).ToLowerInvariant();
                }
                catch (Exception e)
                {
                    Rollback($"补丁 pck 读取失败 {kv.Key}: {e.Message}");
                    return;
                }

                if (!string.Equals(actual, hash, StringComparison.OrdinalIgnoreCase))
                {
                    // 内容寻址下损坏文件会永久占位，让该 hash 再也无法通过重新下载修复，必须清掉。
                    DeleteCorruptPack(pack);
                    Rollback($"补丁 pck sha256 不匹配 {kv.Key}: 期望 {hash}, 实际 {actual}");
                    return;
                }
                toMount.Add(pack);
            }

            foreach (string pack in toMount)
            {
                bool ok = ProjectSettings.LoadResourcePack(pack, true);
                if (!ok)
                {
                    Rollback("LoadResourcePack 失败: " + pack);
                    return;
                }
                MountedCount++;
                GD.Print("[HotfixPack] MOUNT ok hash=" + Path.GetFileNameWithoutExtension(pack));
            }

            GD.Print($"[HotfixPack] 阶段0完成: 挂载补丁 {MountedCount} 个, 首包内置 {BuiltinCount} 个");
        }

        private static HashSet<string> LoadBaselineHashes()
        {
            HashSet<string> result = new HashSet<string>(StringComparer.Ordinal);
            BuiltinBaseline baseline = BuiltinBaseline.LoadFromRes();
            if (baseline == null)
            {
                GD.Print("[HotfixPack] 未找到 builtin_baseline.bytes");
                return result;
            }
            return baseline.ToHashSet();
        }

        private static void DeleteCorruptPack(string pack)
        {
            try
            {
                if (File.Exists(pack))
                {
                    File.Delete(pack);
                    GD.Print("[HotfixPack] 已删除损坏 pck: " + Path.GetFileName(pack));
                }
            }
            catch (Exception e)
            {
                GD.Print("[HotfixPack] 删除损坏 pck 失败: " + e.Message);
            }
        }

        private static void Rollback(string reason)
        {
            RollbackReason = reason;
            GD.Print("[HotfixPack] 回退首包基线: " + reason);
            if (BundleState.ClearActive())
            {
                GD.Print("[HotfixPack] 已删除 active.json，下次启动使用首包基线");
            }
        }
    }
}
