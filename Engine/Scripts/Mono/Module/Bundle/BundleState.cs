using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace HunDun
{
    /// <summary>
    /// 「一份半」里的那一份：user://hotfix/active.json 是唯一可写的运行时状态。
    /// 这里只管清单的读 / 写 / 回滚；pck 挂载见 HotfixPackLoader。
    ///
    /// user:// 是普通文件系统路径（不是 res:// 资源），用 BCL 便于原子 rename，
    /// 也方便阶段 0 把绝对路径直接交给 ProjectSettings.LoadResourcePack。
    /// </summary>
    public static class BundleState
    {
        /// <summary>active.json 的绝对路径（不存在也算）。</summary>
        public static string ActiveAbsolute
        {
            get { return BundleSetting.ToAbsolute(BundleSetting.ActiveFile); }
        }

        public static bool HasActive
        {
            get { return File.Exists(ActiveAbsolute); }
        }

        /// <summary>读本地当前快照；active 缺失 / 损坏 / 低于基线版本时回退首包基线。</summary>
        public static VersionManifest LoadActive(BuiltinBaseline baseline)
        {
            string abs = ActiveAbsolute;
            if (File.Exists(abs))
            {
                try
                {
                    VersionManifest m = VersionManifest.Parse(File.ReadAllText(abs, Encoding.UTF8));
                    if (baseline == null || m.V >= baseline.BuiltinVersion)
                    {
                        return m;
                    }
                    Log.Warning($"active v{m.V} 低于首包基线 v{baseline.BuiltinVersion}，重置为基线");
                }
                catch (Exception e)
                {
                    Log.Warning("active.json 解析失败，回退基线: " + e.Message);
                }
            }
            return FromBaseline(baseline);
        }

        private static VersionManifest FromBaseline(BuiltinBaseline baseline)
        {
            VersionManifest m = new VersionManifest { V = baseline?.BuiltinVersion ?? 0 };
            if (baseline == null)
            {
                return m;
            }
            foreach (KeyValuePair<string, string> kv in baseline.B)
            {
                m.B[kv.Key] = new BundleInfo { Hash = kv.Value, Builtin = true };
            }
            return m;
        }

        /// <summary>先写 pending 并复核，再原子替换 active；中途失败旧版本仍生效。</summary>
        public static bool SaveActive(VersionManifest manifest)
        {
            try
            {
                EnsureDir();
                string pending = BundleSetting.ToAbsolute(BundleSetting.ActivePendingFile);
                string active = ActiveAbsolute;
                File.WriteAllText(pending, manifest.RawJson, new UTF8Encoding(false));
                // 复核：能再解析一次才算写成功，避免半个 JSON 生效。
                VersionManifest.Parse(File.ReadAllText(pending, Encoding.UTF8));
                File.Move(pending, active, true);
                return true;
            }
            catch (Exception e)
            {
                Log.Error("写入 active.json 失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 回滚：清空 active（含 pending）并重启即回到首包基线。
        /// 内容寻址下无需删除任何 pck —— 旧 hash 不会被新快照引用。
        /// </summary>
        public static bool ClearActive()
        {
            bool ok = true;
            foreach (string path in new[] { BundleSetting.ActiveFile, BundleSetting.ActivePendingFile })
            {
                try
                {
                    string abs = BundleSetting.ToAbsolute(path);
                    if (File.Exists(abs))
                    {
                        File.Delete(abs);
                    }
                }
                catch (Exception e)
                {
                    ok = false;
                    Log.Warning("清空 active 失败: " + e.Message);
                }
            }
            return ok;
        }

        /// <summary>补丁 pck 的 user:// 路径（内容寻址，文件名即 sha256）。</summary>
        public static string GetPackPath(string hash)
        {
            return BundleSetting.HotfixDir + hash + BundleSetting.PackSuffix;
        }

        public static string GetPackAbsolute(string hash)
        {
            return BundleSetting.ToAbsolute(GetPackPath(hash));
        }

        public static void EnsureDir()
        {
            string abs = BundleSetting.ToAbsolute(BundleSetting.HotfixDir);
            if (!Directory.Exists(abs))
            {
                Directory.CreateDirectory(abs);
            }
        }
    }
}
