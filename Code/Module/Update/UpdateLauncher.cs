using System;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 阶段 1 入口：打开更新 UI → 跑 UpdateTask 三流程链 → 关 UI → 分派终态。
    /// 与 TaoWu UIUpdateView.startCheckUpdate() 的位置一致（进游戏场景之前）。
    /// </summary>
    public static class UpdateLauncher
    {
        public static async ETTask<UpdateRes> RunAsync()
        {
            UIUpdateView view = await UIManager.Instance.OpenWindow<UIUpdateView>(
                UIUpdateView.PrefabPath, UILayerNames.TopLayer);
            if (view == null)
            {
                Log.Warning("更新 UI 打开失败，跳过资源更新（使用内置资源）");
                return UpdateRes.Over;
            }

            Log.Info("[Update] 更新 UI 已打开");
            bool autoConfirm = System.Environment.GetEnvironmentVariable("HUNDUN_UPDATE_AUTO_CONFIRM") == "1";

            UpdateTask task = new UpdateTask();
            task.Init(
                (total, current) =>
                {
                    Log.Info($"[Update] progress {current}/{total}");
                    view.SetProgress(total, current);
                },
                message =>
                {
                    Log.Info("[Update] " + message);
                    view.SetMessage(message);
                },
                message =>
                {
                    Log.Info("[Update] confirm: " + message);
                    if (autoConfirm)
                    {
                        ETTask<bool> done = ETTask<bool>.Create(true);
                        done.SetResult(true);
                        return done;
                    }
                    return view.ShowConfirm(message);
                },
                new SetUpdateListProcess(),
                new AppUpdateProcess(),
                new BundleUpdateProcess(UpdateSetting.CacheDownload));

            UpdateRes res = await task.Process();
            await UIManager.Instance.CloseWindow<UIUpdateView>();

            switch (res)
            {
                case UpdateRes.Restart:
                    // 补丁已落盘且 active.json 已原子替换；A 进程级重启后由阶段 0 挂载生效。
                    Log.Info("[Update] 更新完成，执行 A 进程级重启");
                    UpdateRestart.Restart();
                    break;
                case UpdateRes.Quit:
                    Log.Info("更新流程要求退出（整包升级）");
                    break;
                case UpdateRes.Fail:
                    Log.Warning("更新失败，降级使用内置资源");
                    break;
                default:
                    break;
            }
            return res;
        }
    }
}
