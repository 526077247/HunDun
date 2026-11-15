using System;

namespace HunDun
{
    /// <summary>
    /// 更新 UI。自身也是可热更资源：.tscn 与 Code.dll 被配进同一个 code bundle，
    /// 首包内置这份基线，补丁 hash 变化时由阶段 0 的 PCK 同名覆盖。
    /// 本次会话用旧/基线 UI 跑完下载，重启后才是新版 UI。
    /// </summary>
    public class UIUpdateView : UIBaseView, IOnCreate
    {
        public static string PrefabPath => "UI/UIUpdate/Prefabs/UIUpdateView.tscn";

        private UIText tip;
        private UIText percent;
        private UIText sizeInfo;
        private UIProgressBar progress;
        private UIButton confirm;
        private UIButton cancel;
        private ETTask<bool> confirmTask;

        public void OnCreate()
        {
            tip = AddComponent<UIText>("Tip");
            percent = AddComponent<UIText>("Percent");
            sizeInfo = AddComponent<UIText>("SizeInfo");
            progress = AddComponent<UIProgressBar>("ProgressBar");
            confirm = AddComponent<UIButton>("Confirm");
            cancel = AddComponent<UIButton>("Cancel");

            confirm.SetOnClick(() => ResolveConfirm(true));
            cancel.SetOnClick(() => ResolveConfirm(false));
            confirm.SetInteractable(false);
            cancel.SetInteractable(false);
        }

        /// <summary>UpdateTask.SetDownloadSize(total, current) 的回调。</summary>
        public void SetProgress(long total, long current)
        {
            double pct = total > 0 ? (double)current / total : 0.0;
            if (pct > 1.0) pct = 1.0;
            progress.SetNormalizedValue(pct);
            percent.SetText($"{(int)(pct * 100)}%");
            sizeInfo.SetText($"{current / 1024.0 / 1024.0:F1} / {total / 1024.0 / 1024.0:F1} MB");
        }

        public void SetMessage(string message)
        {
            tip.SetText(message);
        }

        /// <summary>弹窗确认（MB 提示 / 整包升级），由按钮点击 SetResult 恢复 ETTask。</summary>
        public ETTask<bool> ShowConfirm(string message)
        {
            sizeInfo.SetText(message);
            tip.SetText("是否继续？");
            confirmTask = ETTask<bool>.Create(true);
            confirm.SetInteractable(true);
            cancel.SetInteractable(true);
            return confirmTask;
        }

        private void ResolveConfirm(bool ok)
        {
            if (confirmTask == null)
            {
                return;
            }
            ETTask<bool> pending = confirmTask;
            confirmTask = null;
            confirm.SetInteractable(false);
            cancel.SetInteractable(false);
            pending.SetResult(ok);
        }
    }
}
