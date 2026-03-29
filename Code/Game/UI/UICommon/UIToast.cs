using Godot;

namespace HunDun
{
    public class UIToast : UIBaseView, IOnCreate,IOnEnable<string>,IOnEnable<I18NKey>,
        IOnEnable<string, int>, IOnEnable<I18NKey, int>
    {
        public const string PrefabPath = "UI/UICommon/Prefabs/UIToast.tscn";


        public UIText Text;
        public static async ETTask ShowToast(string content)
        {
            await UIManager.Instance.OpenBox<UIToast,string>(PrefabPath, content);
        }
        public static void ShowToast(I18NKey key)
        {
            UIManager.Instance.OpenBox<UIToast,I18NKey>(PrefabPath, key).Coroutine();
        }
        public void OnCreate()
        {
            GameObjectPoolManager.GetInstance().AddPersistentPrefabPath(PrefabPath);
            Text = AddComponent<UIText>("Label");
        }
        public void OnEnable(string content)
        {
            Text.SetText(content);
            OnEnableAsync().Coroutine();
        }

        public void OnEnable(I18NKey key)
        {
            Text.SetI18NKey(key);
            OnEnableAsync().Coroutine();
        }

        public void OnEnable(string content, int time)
        {
            Text.SetText(content);
            OnEnableAsync(time).Coroutine();
        }

        public void OnEnable(I18NKey key, int time)
        {
            Text.SetI18NKey(key);
            OnEnableAsync(time).Coroutine();
        }

        private async ETTask OnEnableAsync(int time = 1500)
        {
            var canvas = GetTransform();
            canvas.Modulate = new Color(1,1,1,1);
            await TimerManager.Instance.WaitAsync(time);
            var startTime = TimerManager.Instance.GetTimeNow();
            while (true)
            {
                await TimerManager.Instance.WaitAsync(1);
                var timeNow = TimerManager.Instance.GetTimeNow();
                if (timeNow > startTime + 500)
                {
                    canvas.Modulate = new Color(1,1,1,0);
                    break;
                }
                canvas.Modulate = new Color(1,1,1,Mathf.Lerp(1, 0, (timeNow - startTime) / 500f));
            }
            await CloseSelf();
        }
    }
}