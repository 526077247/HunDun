using System.Collections.Generic;
using Godot;
namespace HunDun
{
    public class UIToastManager: IManager
    {
        public const string PrefabPath = "UI/UICommon/Prefabs/UIToast.tscn";
        public static UIToastManager Instance;
        
        public void Init()
        {
            Instance = this;
            GameObjectPoolManager.GetInstance().AddPersistentPrefabPath(PrefabPath);
            GameObjectPoolManager.GetInstance().PreLoadGameObjectAsync(PrefabPath, 1).Coroutine();
        }

        public void Destroy()
        {
            using (ListComponent<string> temp = ListComponent<string>.Create())
            {
                temp.Add(PrefabPath);
                GameObjectPoolManager.GetInstance().CleanupWithPathArray(temp);
            }
            Instance = null;
        }
        
        public ETTask ShowToast(I18NKey i18NKey, int time = 1500)
        {
            return ShowToast(I18NManager.Instance.I18NGetText(i18NKey), time);
        }

        public async ETTask ShowToast(string content, int time = 1500)
        {
            var obj = await GameObjectPoolManager.GetInstance().GetGameObjectAsync(PrefabPath) as Control;
            obj.Reparent(UIManager.Instance.GetLayer(UILayerNames.TipLayer).Control,false);
            obj.Modulate = new Color(1, 1, 1, 1);
            var txt = obj.GetChild(0) as Label;
            txt.SetText(content);
            await TimerManager.Instance.WaitAsync(time);
            var startTime = TimerManager.Instance.GetTimeNow();
            while (true)
            {
                await TimerManager.Instance.WaitAsync(1);
                var timeNow = TimerManager.Instance.GetTimeNow();
                if (timeNow > startTime + 500)
                {
                    obj.Modulate = new Color(1, 1, 1, 0);
                    break;
                }
                obj.Modulate = new Color(1, 1, 1, Mathf.Lerp(1, 0, (timeNow - startTime) / 500f));
            }
            GameObjectPoolManager.GetInstance().RecycleGameObject(obj);
        }
    }
}