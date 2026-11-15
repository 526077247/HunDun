using System;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 拉 update_{platform}.list → 算 maxVer（渠道 / 尾号灰度 / AppVer→MaxResVer 限制）。
    /// 这一步是纯粹的版本业务决策，故留在 Update 流程；URL 与 HTTP 能力来自 Bundle 框架。
    /// 失败一律降级进游戏。
    /// </summary>
    public sealed class SetUpdateListProcess : UpdateProcess
    {
        public override async ETTask<UpdateRes> Process(UpdateTask task)
        {
            if (!BundleCdn.HasRoot)
            {
                Log.Warning("未配置更新根地址（ServerConfig.RouterListUrl 为空），跳过资源更新");
                return UpdateRes.Over;
            }

            task.SetMessage("正在检查更新...");
            byte[] bytes = await BundleDownloader.GetBytes(BundleCdn.GetUpdateListUrl());
            if (bytes == null || bytes.Length == 0)
            {
                Log.Warning("update list 拉取失败，使用内置资源");
                return UpdateRes.Over;
            }

            try
            {
                ServerConfigManager.Instance.SetUpdateList(System.Text.Encoding.UTF8.GetString(bytes));
            }
            catch (Exception e)
            {
                Log.Warning("update list 解析失败: " + e.Message);
                return UpdateRes.Over;
            }

            int maxVer = ServerConfigManager.Instance.FindMaxUpdateResVer(task.Channel, task.Channel, task.AppVer);
            if (maxVer <= task.LocalVersion)
            {
                task.MaxVersion = -1;
                return UpdateRes.Over;
            }

            task.MaxVersion = maxVer;
            task.ForceUpdate = ServerConfigManager.Instance.IsForceUpdate(task.Channel, maxVer);
            // MaxResVer 是「当前 AppVer 最多可用到哪个资源版本」的截断上限，
            // 已由 FindMaxUpdateResVer 内部处理，不代表需要整包升级。
            return UpdateRes.Over;
        }
    }
}
