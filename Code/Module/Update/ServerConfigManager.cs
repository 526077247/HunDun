using System;
using System.Collections.Generic;
using System.Linq;

namespace HunDun
{
    // 平台 / 渠道 / CDN URL 拼装已上移到宿主层 Bundle 框架：Engine/Scripts/Mono/Module/Bundle/BundleCdn.cs。
    // 本文件只保留 Update 流程的业务决策（update list 数据模型 + 版本/灰度/强更判定）。

    /// <summary>
    /// update_{platform}.list 的资源版本项。
    /// MaxResVer 既用于 ResList（本项资源版本），也用于 AppList.AppVer 的 value
    /// （该 App 版本允许的最大资源版本），故同一模型复用。
    /// </summary>
    public sealed class ResverInfo
    {
        public List<string> Channel = new List<string>();
        public List<string> UpdateTailNumber = new List<string>();
        public int ForceUpdate;
        public int MaxResVer;
    }

    public sealed class AppChannelInfo
    {
        public string JumpChannel = "";
        public string AppUrl = "";
        /// <summary>value 是 Resver 对象（含 MaxResVer），不是裸 int。</summary>
        public Dictionary<int, ResverInfo> AppVer = new Dictionary<int, ResverInfo>();
    }

    /// <summary>update_{platform}.list 的数据模型。</summary>
    public sealed class UpdateListConfig
    {
        public Dictionary<string, Dictionary<int, ResverInfo>> ResList =
            new Dictionary<string, Dictionary<int, ResverInfo>>(StringComparer.Ordinal);
        public Dictionary<string, AppChannelInfo> AppList =
            new Dictionary<string, AppChannelInfo>(StringComparer.Ordinal);

        static UpdateListConfig()
        {
            // LitJson fork 会解释 _t 多态标记：清单用短名
            // "UpdateConfig"/"Resver"，需注册到实际类型，否则 FromJson 抛「丢失类型」。
            // 与清单序列化格式保持一致，不改 CDN 产物。
            LitJson.JsonMapper.RedirectType("UpdateConfig", typeof(UpdateListConfig));
            LitJson.JsonMapper.RedirectType("Resver", typeof(ResverInfo));
        }

        /// <summary>强类型解析：JsonHelper.FromJson&lt;T&gt;。</summary>
        public static UpdateListConfig Parse(string json)
        {
            UpdateListConfig cfg = JsonHelper.FromJson<UpdateListConfig>(json);
            if (cfg == null)
            {
                return null;
            }
            // LitJson 把空 JSON 对象 {} 映射成 null（如 android 清单的 "AppList": {}），
            // 而版本决策代码按「非 null 的空集合」使用；这里兜底，与旧手工解析语义一致。
            if (cfg.ResList == null)
            {
                cfg.ResList = new Dictionary<string, Dictionary<int, ResverInfo>>(StringComparer.Ordinal);
            }
            if (cfg.AppList == null)
            {
                cfg.AppList = new Dictionary<string, AppChannelInfo>(StringComparer.Ordinal);
            }
            return cfg;
        }
    }

    /// <summary>
    /// 版本决策：渠道灰度 + 账号尾号灰度 + AppVer→MaxResVer 限制。
    /// </summary>
    public class ServerConfigManager: IManager
    {
        public static ServerConfigManager Instance;

        public void Init()
        {
            Instance = this;
        }

        public void Destroy()
        {
            Instance = null;
        }
        public UpdateListConfig UpdateList { get; private set; }

        public void SetUpdateList(string json)
        {
            UpdateList = UpdateListConfig.Parse(json);
        }

        public  void Clear()
        {
            UpdateList = null;
        }

        private bool IsStrInList(string str, List<string> list)
        {
            return list != null && (list.Contains("all") || list.Contains(str));
        }

        private bool IsInTailNumber(List<string> list)
        {
            if (list == null)
            {
                return false;
            }
            string account = PlayerPrefs.GetString("Account", "");
            string tail = account.Length > 0 ? account.Substring(account.Length - 1) : "";
            return list.Contains("all") || (tail.Length > 0 && list.Contains(tail));
        }

        public int FindMaxUpdateResVer(string channel, string resverChannel, int appVer)
        {
            if (UpdateList == null || !UpdateList.ResList.TryGetValue(channel, out Dictionary<int, ResverInfo> verMap))
            {
                return -1;
            }

            List<int> versions = verMap.Keys.OrderByDescending(x => x).ToList();
            int lastVer = -1;
            foreach (int ver in versions)
            {
                ResverInfo resver = verMap[ver];
                if (IsStrInList(resverChannel, resver.Channel) && IsInTailNumber(resver.UpdateTailNumber))
                {
                    lastVer = ver;
                    break;
                }
            }
            if (lastVer < 0)
            {
                return -1;
            }

            int appResVer = FindMaxResVerThisAppVer(channel, appVer);
            if (appResVer > 0 && lastVer > appResVer && verMap.ContainsKey(appResVer))
            {
                return appResVer;
            }
            return lastVer;
        }

        public int FindMaxResVerThisAppVer(string channel, int appVer)
        {
            if (UpdateList == null || !UpdateList.AppList.TryGetValue(channel, out AppChannelInfo data))
            {
                return 0;
            }
            if (!string.IsNullOrEmpty(data.JumpChannel) &&
                UpdateList.AppList.TryGetValue(data.JumpChannel, out AppChannelInfo jumped))
            {
                data = jumped;
            }
            return data.AppVer.TryGetValue(appVer, out ResverInfo resver) ? resver.MaxResVer : 0;
        }

        /// <summary>AppList 中最大的 AppVer，用于判定是否需要整包升级。</summary>
        public int FindMaxUpdateAppVer(string channel)
        {
            if (UpdateList == null || !UpdateList.AppList.TryGetValue(channel, out AppChannelInfo data))
            {
                return -1;
            }
            if (!string.IsNullOrEmpty(data.JumpChannel) &&
                UpdateList.AppList.TryGetValue(data.JumpChannel, out AppChannelInfo jumped))
            {
                data = jumped;
            }
            return data.AppVer.Count > 0 ? data.AppVer.Keys.Max() : -1;
        }

        public string GetAppUrl(string channel)
        {
            return UpdateList != null && UpdateList.AppList.TryGetValue(channel, out AppChannelInfo data)
                ? data.AppUrl
                : "";
        }

        public ResverInfo GetResVerInfo(string channel, int version)
        {
            if (UpdateList != null &&
                UpdateList.ResList.TryGetValue(channel, out Dictionary<int, ResverInfo> map) &&
                map.TryGetValue(version, out ResverInfo info))
            {
                return info;
            }
            return null;
        }

        public bool IsForceUpdate(string channel, int version)
        {
            ResverInfo info = GetResVerInfo(channel, version);
            return info != null && info.ForceUpdate == 1;
        }
    }
}
