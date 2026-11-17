using System;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 下载层。全平台走 Godot HttpRequest 节点，网络与协程均使用引擎自带设施，
    /// 不引入 .NET 网络库与多线程库（避免回调切到非主线程）。
    ///
    /// HttpRequest 挂在 SceneTree 上由引擎驱动，用事件写状态 + 主线程轮询桥回 ETTask；
    /// 落盘统一用 Godot FileAccess 写 user:// 虚拟路径，与挂载用的绝对路径指向同一文件。
    /// </summary>
    public static class BundleDownloader
    {
        private sealed class RequestState
        {
            public bool Done;
            public long Result;
            public long Code;
            public byte[] Body;
        }

        /// <summary>拉字节（清单 / 更新列表 / bundle 都用它）；失败返回 null。</summary>
        public static async ETTask<byte[]> GetBytes(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                return null;
            }

            SceneTree tree = Engine.GetMainLoop() as SceneTree;
            if (tree == null || tree.Root == null)
            {
                Log.Error("[BundleDownloader] 无法获取 SceneTree，HttpRequest 不可用");
                return null;
            }

            Node holder = new Node();
            tree.Root.AddChild(holder);
            HttpRequest req = new HttpRequest();
            holder.AddChild(req);
            req.Timeout = BundleSetting.TimeoutSeconds;

            RequestState state = new RequestState();
            req.RequestCompleted += (long result, long code, string[] headers, byte[] body) =>
            {
                state.Result = result;
                state.Code = code;
                state.Body = body;
                state.Done = true;
            };

            try
            {
                Error err = req.Request(url);
                if (err != Error.Ok)
                {
                    Log.Warning($"HttpRequest 启动失败 {url}: code={(int)err}");
                    return null;
                }

                DateTime deadline = DateTime.UtcNow.AddSeconds(BundleSetting.TimeoutSeconds + 5);
                while (!state.Done && DateTime.UtcNow < deadline)
                {
                    await TimerManager.Instance.WaitAsync(1);
                }
                if (!state.Done)
                {
                    Log.Warning($"HttpRequest 超时 {url}");
                    return null;
                }
                if (state.Result != (long)HttpRequest.Result.Success || state.Code < 200 || state.Code >= 300)
                {
                    Log.Warning($"HttpRequest 失败 {url}: result={state.Result} code={state.Code}");
                    return null;
                }
                return state.Body;
            }
            catch (Exception e)
            {
                Log.Warning($"HttpRequest 异常 {url}: {e.Message}");
                return null;
            }
            finally
            {
                // 延迟释放，确保信号回调已完全返回。
                holder.QueueFree();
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
            string path = BundleState.GetPackPath(hash);
            byte[] existing = ReadFile(path);
            if (existing != null && existing.Length > 0)
            {
                // 内容寻址：本地已有且 hash 一致即复用，不重复下载
                if (string.Equals(BundleServices.Hash.Compute(existing), hash, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                Log.Warning($"本地 pck 校验失败，重新下载: {hash}");
                DeleteFile(path);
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
                if (!WriteFile(path, data))
                {
                    return false;
                }
                // 默认 Identity；启用加密/压缩时由宿主实现解密到可挂载的明文 pck
                BundleServices.Transform.Prepare(BundleState.GetPackAbsolute(hash));
                return true;
            }
            catch (Exception e)
            {
                Log.Error($"bundle 落盘失败 {hash}: {e.Message}");
                return false;
            }
        }

        private static byte[] ReadFile(string path)
        {
            if (!FileAccess.FileExists(path))
            {
                return null;
            }
            try
            {
                return FileAccess.GetFileAsBytes(path);
            }
            catch (Exception e)
            {
                Log.Warning($"读取失败 {path}: {e.Message}");
                return null;
            }
        }

        private static bool WriteFile(string path, byte[] data)
        {
            try
            {
                FileAccess f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
                if (f == null)
                {
                    Log.Error($"打开文件失败 {path}: code={(int)FileAccess.GetOpenError()}");
                    return false;
                }
                f.StoreBuffer(data);
                f.Close();
                return true;
            }
            catch (Exception e)
            {
                Log.Error($"写入失败 {path}: {e.Message}");
                return false;
            }
        }

        private static void DeleteFile(string path)
        {
            if (!FileAccess.FileExists(path))
            {
                return;
            }
            string dir = path.Substring(0, path.LastIndexOf('/') + 1);
            DirAccess da = DirAccess.Open(dir);
            if (da != null)
            {
                da.Remove(path.Substring(dir.Length));
            }
        }
    }
}
