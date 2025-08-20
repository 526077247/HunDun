using System;
using System.Collections.Generic;
using Godot;

namespace HunDun
{
    public class ResourcesManager: IManager
    {
        public static ResourcesManager Instance { get; private set; }
        
        private HashSet<string> loadingOp;
        private HashSet<Resource> persistentAssetOperationHandles;
        public void Init()
        {
            Instance = this;
            loadingOp = new HashSet<string>();
            persistentAssetOperationHandles = new HashSet<Resource>();
        }

        public void Destroy()
        {
            Instance = null;
            ClearAssetsCache();
        }
        
        /// <summary>
        /// 是否有加载任务正在进行
        /// </summary>
        /// <returns></returns>
        public bool IsProcessRunning()
        {
            return loadingOp.Count > 0;
        }
        
        /// <summary>
        /// 异步加载Asset
        /// </summary>
        /// <param name="path"></param>
        /// <param name="callback"></param>
        /// <typeparam name="T"></typeparam>
        /// <returns></returns>
        public async ETTask<T> LoadAsync<T>(string path, Action<T> callback = null, bool isPersistent = false)
            where T : Resource
        {
            ETTask<T> res = ETTask<T>.Create(true);
            if (string.IsNullOrEmpty(path))
            {
                Log.Error("path is empty");
                callback?.Invoke(null);
                res.SetResult(null);
                return null;
            }

            if (!path.StartsWith("AssetsPackage")) path = "AssetsPackage/" + path;
            var op = ResourceLoader.LoadThreadedRequest(path);
            if (op != Error.Ok)
            {
                Log.Error("加载资源失败！" + path);
                return null;
            }
            loadingOp.Add(path);
            while (ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.InProgress)
            {
                await TimerManager.Instance.WaitAsync(1);
            }

            if (ResourceLoader.LoadThreadedGetStatus(path) == ResourceLoader.ThreadLoadStatus.Loaded)
            {
                loadingOp.Remove(path);
                var obj = ResourceLoader.LoadThreadedGet(path);
                if(isPersistent)
                    persistentAssetOperationHandles.Add(obj);
                return obj as T;
            }
            
            return null;
        }
        
        /// <summary>
        /// 释放资源
        /// </summary>
        /// <param name="pooledGo"></param>
        public void ReleaseAsset(Resource pooledGo)
        {
            persistentAssetOperationHandles.Remove(pooledGo);
        }
        
        
        /// <summary>
        /// 清理所有load出来的资源
        /// </summary>
        public void ClearAssetsCache()
        {
            persistentAssetOperationHandles.Clear();
        }
    }
}