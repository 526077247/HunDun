using System;
using System.Collections.Generic;

namespace HunDun
{
    /// <summary>
    /// 下载队列调度器：把所有待下载文件放进同一个队列并按大小降序排列，
    /// 用固定数量的下载槽消费这个队列：大文件槽从队首取（当前剩余最大的），
    /// 小文件槽从队尾取（当前剩余最小的）。每个槽下载完一个就继续从队列取下一个，
    /// 直到队列耗尽。默认 1 个大文件槽 + 4 个小文件槽 = 最多 5 个文件同时下载。
    ///
    /// 基于 ETTask 协作式协程：各槽的 HttpRequest 由引擎并发驱动，网络 IO 真正重叠；
    /// 取任务与进度累加都在主线程串行执行，无竞态，无需加锁。
    /// 所有下载仍走 BundleDownloader（Godot HttpRequest + FileAccess），
    /// 不引入 .NET 网络库与多线程库。
    /// </summary>
    public sealed class BundleDownloadQueue
    {
        private sealed class Job
        {
            public BundleDiff Diff;
            public string Url;
        }

        private readonly List<Job> jobs = new List<Job>();
        private int head;
        private int tail;
        private long totalBytes;
        private long doneBytes;
        private bool anyFailed;
        private Action<string> onMessage;
        private Action<long, long> onProgress;

        /// <summary>并行下载全部条目：全部校验通过返回 true，任一失败返回 false。</summary>
        public async ETTask<bool> Run(List<BundleDiff> diffs,
            Action<string> onMessage = null, Action<long, long> onProgress = null)
        {
            this.onMessage = onMessage;
            this.onProgress = onProgress;
            this.jobs.Clear();
            this.head = 0;
            this.tail = -1;
            this.totalBytes = 0;
            this.doneBytes = 0;
            this.anyFailed = false;

            if (diffs == null || diffs.Count == 0)
            {
                return true;
            }

            // 一个队列，按大小降序：队首是最大的，队尾是最小的
            for (int i = 0; i < diffs.Count; i++)
            {
                this.totalBytes += diffs[i].Size;
                this.jobs.Add(new Job
                {
                    Diff = diffs[i],
                    Url = BundleCdn.GetBundleUrl(diffs[i].Hash),
                });
            }
            this.jobs.Sort(delegate(Job a, Job b) { return b.Diff.Size.CompareTo(a.Diff.Size); });
            this.tail = this.jobs.Count - 1;

            this.onProgress?.Invoke(this.totalBytes, 0);

            // 同时启动所有下载槽：大文件槽从队首取，小文件槽从队尾取
            List<ETTask> slots = new List<ETTask>();
            for (int i = 0; i < BundleSetting.BigSlotCount; i++)
            {
                slots.Add(SlotLoop(true));
            }
            for (int i = 0; i < BundleSetting.SmallSlotCount; i++)
            {
                slots.Add(SlotLoop(false));
            }
            await ETTaskHelper.WaitAll(slots);

            return !this.anyFailed;
        }

        /// <summary>从队列一端取一个任务；队列耗尽或已有失败时返回 null。head/tail 在各槽间共享。</summary>
        private Job Take(bool big)
        {
            if (this.head > this.tail || this.anyFailed)
            {
                return null;
            }
            return big ? this.jobs[this.head++] : this.jobs[this.tail--];
        }

        private async ETTask SlotLoop(bool big)
        {
            while (true)
            {
                Job job = Take(big);
                if (job == null)
                {
                    return;
                }

                this.onMessage?.Invoke($"正在下载 {job.Diff.Name} ...");
                bool ok = false;
                for (int retry = 0; retry < BundleSetting.MaxRetry && !ok; retry++)
                {
                    ok = await BundleDownloader.DownloadBundle(job.Url, job.Diff.Hash);
                }
                if (!ok)
                {
                    Log.Error($"bundle 下载失败: {job.Diff.Name} ({job.Diff.Hash})");
                    this.anyFailed = true;
                    return;
                }

                this.doneBytes += job.Diff.Size;
                this.onProgress?.Invoke(this.totalBytes, this.doneBytes);
            }
        }
    }
}
