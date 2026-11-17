using Godot;

namespace HunDun
{
    /// <summary>
    /// Bundle 框架的静态配置（宿主 Mono 层，不可热更）。
    ///
    /// 边界：这里只放「文件放在哪、下载怎么重试」这类框架参数；
    /// 版本决策（更新列表 / AppVer / 渠道灰度）属于 Update 流程（Code 层），不放这里。
    /// </summary>
    public static class BundleSetting
    {
        /// <summary>补丁 pck 与清单的落盘目录。user:// 是普通文件系统，用 BCL 便于原子 rename。</summary>
        public const string HotfixDir = "user://hotfix/";
        public const string ActiveFile = HotfixDir + "active.json";
        public const string ActivePendingFile = HotfixDir + "active.pending";
        public const string PackSuffix = ".pck";

        /// <summary>
        /// 首包内置的只读基线清单（随包导出，见 include_filter="*.bytes"）。
        /// 放在 res://Resources/ 而非任何 bundle 的文件夹下：它不属于任何 bundle，
        /// 不会被补丁 pck 同名覆盖，也不参与热更；要更新只能重出完整包。
        /// </summary>
        public const string BaselineResPath = "res://Resources/builtin_baseline.bytes";

        /// <summary>渠道，影响 CDN 目录 {channel}_{platform}/。</summary>
        public static string Channel = "googleplay";

        /// <summary>非空即强制覆盖平台名（自动化测试 / 想在 PC 上拉 android 包时用）。</summary>
        public static string PlatformOverride = "";

        /// <summary>根地址兜底：BundleCdn.Root 与它都为空时，视为未配置更新。</summary>
        public static string FallbackRoot = "";

        public static int MaxRetry = 3;

        /// <summary>下载队列的槽位：1 个大文件槽（队首取最大）+ 4 个小文件槽（队尾取最小）= 最多 5 个并发。</summary>
        public static int BigSlotCount = 1;
        public static int SmallSlotCount = 4;

        public static double TimeoutSeconds = 8;

        /// <summary>user:// 路径转 BCL 绝对路径（LoadResourcePack / File.Move 都要绝对路径）。</summary>
        public static string ToAbsolute(string userPath)
        {
            return ProjectSettings.GlobalizePath(userPath);
        }
    }
}
