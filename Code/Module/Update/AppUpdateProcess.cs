using System;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 整包升级：跳商店/安装链接并退出。P4 接具体渠道 URL。
    /// 不涉及资源包搬运，属于纯 Update 流程。
    /// </summary>
    public sealed class AppUpdateProcess : UpdateProcess
    {
        public override async ETTask<UpdateRes> Process(UpdateTask task)
        {
            // 对齐 TaoWu AppUpdateProcess：AppList 里出现更高的 AppVer 才需要整包升级。
            int maxAppVer = ServerConfigManager.Instance.FindMaxUpdateAppVer(task.Channel);
            task.AppUpdateRequired = maxAppVer >= 0 && task.AppVer < maxAppVer;
            if (!task.AppUpdateRequired)
            {
                return UpdateRes.Over;
            }

            task.AppUpdateUrl = ServerConfigManager.Instance.GetAppUrl(task.Channel);
            task.SetMessage("当前客户端版本过旧，需要更新安装包");
            bool ok = await task.Confirm("需要更新客户端，是否前往下载？");
            if (!ok)
            {
                return task.ForceUpdate ? UpdateRes.Quit : UpdateRes.Over;
            }
            if (!string.IsNullOrEmpty(task.AppUpdateUrl))
            {
                OS.ShellOpen(task.AppUpdateUrl);
            }
            return UpdateRes.Quit;
        }
    }
}
