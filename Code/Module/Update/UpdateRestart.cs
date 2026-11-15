using System;
using Godot;

namespace HunDun
{
    /// <summary>
    /// 重启策略扩展点。默认 A = 进程级（对齐 TaoWu game.restart() / location.reload()）。
    /// 方案 B（同进程卸载重挂 / 追加挂载）通过替换 UpdateRestart.Handler 实现，
    /// UpdateProcess 链与 UpdateLauncher 都不感知具体实现。
    /// </summary>
    public interface IUpdateRestartHandler
    {
        void Restart();
    }

    /// <summary>
    /// 默认 A：拉起一个全新的自身进程，再退出当前进程。
    /// 新进程重新走 Init → 阶段 0 挂载 → CodeLoader，因此补丁一定生效。
    /// </summary>
    public sealed class ProcessRestartHandler : IUpdateRestartHandler
    {
        /// <summary>
        /// 自动化 / CI 场景可置 false：只退出当前进程，由外部进程管理器拉起下一次启动。
        /// 与 A 语义等价（新进程 + 重新挂载），但便于采集两轮日志与退出码。
        /// 由环境变量 HUNDUN_UPDATE_NOFORK=1 控制，默认 true。
        /// </summary>
        public bool SpawnNewProcess { get; set; } = true;

        public void Restart()
        {
            if (SpawnNewProcess)
            {
                string exe = OS.GetExecutablePath();
                string[] args = OS.GetCmdlineArgs();
                // Godot 4 C# 绑定返回 int 错误码（0 = OK），不是 Error 枚举。
                int err = OS.CreateProcess(exe, args);
                if (err != 0)
                {
                    Log.Error($"[Update] 拉起新进程失败: {err}（仍退出当前进程，补丁下次启动生效）");
                }
                else
                {
                    Log.Info("[Update] A 进程级重启：已拉起新进程");
                }
            }
            else
            {
                Log.Info("[Update] A 进程级重启：退出当前进程（外部拉起下一轮）");
            }

            SceneTree tree = Engine.GetMainLoop() as SceneTree;
            if (tree != null)
            {
                tree.Quit();
            }
            else
            {
                Log.Error("[Update] 无法获取 SceneTree，重启退出失败");
            }
        }
    }

    public static class UpdateRestart
    {
        public static IUpdateRestartHandler Handler = new ProcessRestartHandler
        {
            SpawnNewProcess = System.Environment.GetEnvironmentVariable("HUNDUN_UPDATE_NOFORK") != "1",
        };

        public static void Restart()
        {
            if (Handler == null)
            {
                Log.Error("[Update] 未配置 IUpdateRestartHandler");
                return;
            }
            Handler.Restart();
        }
    }
}
