namespace HunDun
{
    /// <summary>
    /// Update 流程开关（Code 层，可随 Code.dll 热更）。
    /// Bundle 框架自身的路径/重试等参数见宿主层 BundleSetting。
    /// </summary>
    public static class UpdateSetting
    {
        /// <summary>
        /// 总开关。阶段 0 宿主挂载已在 Init.AwakeAsync() 落地，但默认仍关闭，
        /// 由发布配置决定何时开启；HUNDUN_UPDATE_ENABLED=1 可强制开启（运维 / 自动化测试）。
        /// 入口在 Entry.StartAsync()。
        /// </summary>
        public static bool Enabled = System.Environment.GetEnvironmentVariable("HUNDUN_UPDATE_ENABLED") == "1";

        /// <summary>BundleUpdateProcess(cacheDownload) 的参数，对齐 TaoWu。</summary>
        public static bool CacheDownload = true;
    }
}
