namespace HunDun
{
    /// <summary>
    /// 本类只做「流程决策」（要不要下、下完要不要重启、强制更新时失败算不算致命），
    /// 清单获取、差异计算、下载落盘、原子提交、回滚全部委托给宿主层 BundleManager。
    /// 本流程不挂载 pck；挂载由宿主阶段 0（HotfixPackLoader）在下次启动时完成。
    /// </summary>
    public sealed class BundleUpdateProcess : UpdateProcess
    {
        private readonly bool cacheDownload;

        public BundleUpdateProcess(bool cacheDownload = true)
        {
            this.cacheDownload = cacheDownload;
        }

        public override async ETTask<UpdateRes> Process(UpdateTask task)
        {
            if (task.MaxVersion < 0)
            {
                return UpdateRes.Over;
            }

            task.SetMessage("正在获取资源清单...");
            ManifestFetch fetch = await BundleManager.FetchManifestAsync(task.MaxVersion);
            if (!fetch.Ok)
            {
                // 验签失败是不可降级的致命错误；拉取/解析失败按上游语义降级用内置资源。
                if (fetch.Fatal)
                {
                    return UpdateRes.Fail;
                }
                Log.Warning("资源清单不可用，使用内置资源");
                return task.ForceUpdate ? UpdateRes.Fail : UpdateRes.Over;
            }

            task.RemoteManifest = fetch.Manifest;
            task.Diffs = BundleManager.Diff(task.LocalManifest, fetch.Manifest);
            task.NeedRestart = BundleManager.MustRestart(task.Diffs);

            if (task.Diffs.Count == 0)
            {
                return UpdateRes.Over;
            }

            task.TotalBytes = BundleManager.TotalSize(task.Diffs);
            double mb = task.TotalBytes / 1024.0 / 1024.0;
            bool confirm = await task.Confirm($"发现 {task.Diffs.Count} 个资源包需要更新，共 {mb:F1} MB，是否立即下载？");
            if (!confirm)
            {
                return task.ForceUpdate ? UpdateRes.Quit : UpdateRes.Over;
            }

            // cacheDownload=false：只检查、不下载，直接请求重启由后续按需下载（对齐 TaoWu 注释语义）
            if (!cacheDownload || !UpdateSetting.CacheDownload)
            {
                return task.NeedRestart ? UpdateRes.Restart : UpdateRes.Over;
            }

            bool ok = await BundleManager.DownloadAsync(task.Diffs, task.SetMessage, task.SetDownloadSize);
            if (!ok)
            {
                return task.ForceUpdate ? UpdateRes.Fail : UpdateRes.Over;
            }

            // 全部校验通过后才原子替换 active.json；中途失败旧版本仍生效
            if (!BundleManager.Commit(fetch.Manifest))
            {
                return task.ForceUpdate ? UpdateRes.Fail : UpdateRes.Over;
            }

            task.SetMessage("更新完成，重启后生效");
            return task.NeedRestart ? UpdateRes.Restart : UpdateRes.Over;
        }
    }
}
