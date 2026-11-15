using System;
using System.Collections.Generic;
using Godot;

namespace HunDun
{
    public enum UpdateRes
    {
        Fail = -1,
        Over = 0,
        Quit = 1,
        Restart = 2,
    }

    /// <summary>流程链的一个环节：返回 Over 继续下一个，Fail/Quit/Restart 立即终止。</summary>
    public abstract class UpdateProcess
    {
        public abstract ETTask<UpdateRes> Process(UpdateTask task);
    }

    /// <summary>
    /// 顺序执行 UpdateProcess 链，语义与 TaoWu UpdateTask.process() 一致：
    /// Over = 继续下一个；Fail/Quit/Restart = 立即终止；跑完返回 Over（进游戏）。
    ///
    /// 本类只负责「流程状态 + 回调分发」，Bundle 的清单/下载/落盘全部委托给宿主层 BundleManager。
    /// </summary>
    public sealed class UpdateTask
    {
        private UpdateProcess[] list;

        public Action<long, long> OnDownloadSize;
        public Action<string> OnMessage;
        public Func<string, ETTask<bool>> ConfirmAsync;

        public string Channel;
        public int AppVer = 1;
        public int LocalVersion;
        public int MaxVersion = -1;
        public bool ForceUpdate;
        public bool AppUpdateRequired;
        public string AppUpdateUrl = "";

        /// <summary>首包内置只读基线（Bundle 框架提供）。</summary>
        public BuiltinBaseline Baseline;
        /// <summary>当前生效的本地快照。</summary>
        public VersionManifest LocalManifest;
        /// <summary>本次要更新到的远端快照。</summary>
        public VersionManifest RemoteManifest;

        public List<BundleDiff> Diffs = new List<BundleDiff>();
        public long TotalBytes;
        public bool NeedRestart;

        public void Init(Action<long, long> onDownloadSize, Action<string> onMessage,
            Func<string, ETTask<bool>> confirmAsync, params UpdateProcess[] processes)
        {
            InitCdnRoot();

            OnDownloadSize = onDownloadSize;
            OnMessage = onMessage;
            ConfirmAsync = confirmAsync;
            list = processes;

            Channel = BundleCdn.GetChannel();
            Baseline = BundleManager.LoadBaseline();
            LocalManifest = BundleManager.LoadLocal(Baseline);
            LocalVersion = LocalManifest.V;
        }

        /// <summary>
        /// 从 ServerConfig 读出 CDN 根地址，作为一个普通 string 交给宿主层 BundleCdn。
        /// 宿主 Mono 不能反向引用 Code 的配置类型，也不持有 Code 的方法引用，只持有这个值。
        /// </summary>
        private void InitCdnRoot()
        {
            try
            {
                ServerConfigCategory cat = ServerConfigCategory.Instance;
                ServerConfig cfg = cat == null ? null : cat.Get(1);
                BundleCdn.Root = cfg == null ? "" : (cfg.RouterListUrl ?? "").TrimEnd('/');
            }
            catch (Exception e)
            {
                BundleCdn.Root = "";
                Log.Warning("读取 ServerConfig.RouterListUrl 失败: " + e.Message);
            }
        }

        public async ETTask<UpdateRes> Process()
        {
            if (list == null)
            {
                Log.Error("UpdateTask 未 Init");
                return UpdateRes.Fail;
            }

            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null)
                {
                    continue;
                }
                UpdateRes res = await list[i].Process(this);
                switch (res)
                {
                    case UpdateRes.Fail:
                        Log.Error("Update Fail: " + list[i].GetType().Name);
                        return UpdateRes.Fail;
                    case UpdateRes.Quit:
                        return UpdateRes.Quit;
                    case UpdateRes.Restart:
                        return UpdateRes.Restart;
                    default:
                        break;
                }
            }
            return UpdateRes.Over;
        }

        public void SetDownloadSize(long total, long current)
        {
            OnDownloadSize?.Invoke(total, current);
        }

        public void SetMessage(string message)
        {
            OnMessage?.Invoke(message);
        }

        public async ETTask<bool> Confirm(string message)
        {
            if (ConfirmAsync == null)
            {
                return true;
            }
            return await ConfirmAsync(message);
        }
    }
}
