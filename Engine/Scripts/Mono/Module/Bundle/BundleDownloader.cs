using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

namespace HunDun
{
    /// <summary>
    /// Godot 没有 Cocos assetManager.loadBundle 的自动下载缓存，这里自己实现。
    /// 用 System.Net.Http + 主线程轮询（TimerManager.WaitAsync）桥到 ETTask，
    /// 避免 Task.ContinueWith 把 UI 回调切到线程池线程。
    /// Web 平台若将来启用 C# 导出，需把这里换成 Godot HttpRequest 节点。
    /// </summary>
    public static class BundleDownloader
    {
        // 必须写全名：Godot 命名空间里也有 HttpClient（Godot.HTTPClient 的 C# 绑定）
        private static readonly System.Net.Http.HttpClient Client = new System.Net.Http.HttpClient
        {
            Timeout = TimeSpan.FromSeconds(BundleSetting.TimeoutSeconds)
        };

        /// <summary>拉字节（清单 / 更新列表都用它）；失败返回 null，由调用方决定降级还是致命。</summary>
        public static async ETTask<byte[]> GetBytes(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }
            try
            {
                Task<byte[]> pending = Client.GetByteArrayAsync(url);
                while (!pending.IsCompleted)
                {
                    await TimerManager.Instance.WaitAsync(1);
                }
                if (pending.IsFaulted || pending.IsCanceled)
                {
                    Exception inner = pending.Exception?.GetBaseException();
                    Log.Warning($"HTTP 失败 {url}: {inner?.Message}");
                    return null;
                }
                return pending.Result;
            }
            catch (Exception e)
            {
                Log.Warning($"HTTP 异常 {url}: {e.Message}");
                return null;
            }
        }

        /// <summary>下载 → sha256(落盘字节)==hash 校验 → 写 user://hotfix/{hash}.pck。</summary>
        public static async ETTask<bool> DownloadBundle(string url, string hash)
        {
            if (string.IsNullOrEmpty(hash))
            {
                return false;
            }

            BundleState.EnsureDir();
            string abs = BundleState.GetPackAbsolute(hash);
            if (File.Exists(abs))
            {
                // 内容寻址：本地已有且 hash 一致即复用，不重复下载
                if (BundleServices.Hash.Compute(File.ReadAllBytes(abs)) == hash)
                {
                    return true;
                }
                Log.Warning($"本地 pck 校验失败，重新下载: {hash}");
            }

            byte[] data = await GetBytes(url);
            if (data == null || data.Length == 0)
            {
                return false;
            }

            string actual = BundleServices.Hash.Compute(data);
            if (!string.Equals(actual, hash, StringComparison.OrdinalIgnoreCase))
            {
                Log.Error($"bundle hash 不匹配: 期望 {hash}, 实际 {actual}");
                return false;
            }

            try
            {
                File.WriteAllBytes(abs, data);
                // 默认 Identity；启用加密/压缩时由宿主实现解密到可挂载的明文 pck
                BundleServices.Transform.Prepare(abs);
                return true;
            }
            catch (Exception e)
            {
                Log.Error($"bundle 落盘失败 {hash}: {e.Message}");
                return false;
            }
        }
    }
}
