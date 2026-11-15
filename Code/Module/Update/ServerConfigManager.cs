using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace HunDun
{
    // 平台 / 渠道 / CDN URL 拼装已上移到宿主层 Bundle 框架：Engine/Scripts/Mono/Module/Bundle/BundleCdn.cs。
    // 本文件只保留 Update 流程的业务决策（update list 数据模型 + 版本/灰度/强更判定）。

    public sealed class ResverInfo
    {
        public List<string> Channel = new List<string>();
        public List<string> UpdateTailNumber = new List<string>();
        public int ForceUpdate;
    }

    public sealed class AppChannelInfo
    {
        public string JumpChannel = "";
        public string AppUrl = "";
        public Dictionary<int, int> AppVer = new Dictionary<int, int>();
    }

    /// <summary>update_{platform}.list 的数据模型，字段名与上游一致（_t 会被忽略）。</summary>
    public sealed class UpdateListConfig
    {
        public Dictionary<string, Dictionary<int, ResverInfo>> ResList =
            new Dictionary<string, Dictionary<int, ResverInfo>>(StringComparer.Ordinal);
        public Dictionary<string, AppChannelInfo> AppList =
            new Dictionary<string, AppChannelInfo>(StringComparer.Ordinal);

        public static UpdateListConfig Parse(string json)
        {
            UpdateListConfig cfg = new UpdateListConfig();
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("ResList", out JsonElement resList) && resList.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty channel in resList.EnumerateObject())
                    {
                        Dictionary<int, ResverInfo> map = new Dictionary<int, ResverInfo>();
                        foreach (JsonProperty ver in channel.Value.EnumerateObject())
                        {
                            if (!int.TryParse(ver.Name, out int v))
                            {
                                continue;
                            }
                            ResverInfo info = new ResverInfo();
                            info.Channel = ReadStringArray(ver.Value, "Channel");
                            info.UpdateTailNumber = ReadStringArray(ver.Value, "UpdateTailNumber");
                            if (ver.Value.TryGetProperty("ForceUpdate", out JsonElement fu))
                            {
                                int.TryParse(fu.ToString(), out info.ForceUpdate);
                            }
                            map[v] = info;
                        }
                        cfg.ResList[channel.Name] = map;
                    }
                }

                if (root.TryGetProperty("AppList", out JsonElement appList) && appList.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty channel in appList.EnumerateObject())
                    {
                        AppChannelInfo info = new AppChannelInfo();
                        if (channel.Value.TryGetProperty("JumpChannel", out JsonElement jump) &&
                            jump.ValueKind == JsonValueKind.String)
                        {
                            info.JumpChannel = jump.GetString();
                        }
                        if (channel.Value.TryGetProperty("AppUrl", out JsonElement url) &&
                            url.ValueKind == JsonValueKind.String)
                        {
                            info.AppUrl = url.GetString();
                        }
                        if (channel.Value.TryGetProperty("AppVer", out JsonElement appVer) &&
                            appVer.ValueKind == JsonValueKind.Object)
                        {
                            foreach (JsonProperty kv in appVer.EnumerateObject())
                            {
                                if (!int.TryParse(kv.Name, out int a))
                                {
                                    continue;
                                }
                                int max = 0;
                                if (kv.Value.TryGetProperty("MaxResVer", out JsonElement m))
                                {
                                    int.TryParse(m.ToString(), out max);
                                }
                                info.AppVer[a] = max;
                            }
                        }
                        cfg.AppList[channel.Name] = info;
                    }
                }
            }
            return cfg;
        }

        private static List<string> ReadStringArray(JsonElement obj, string name)
        {
            List<string> result = new List<string>();
            if (obj.TryGetProperty(name, out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in arr.EnumerateArray())
                {
                    result.Add(item.ToString());
                }
            }
            return result;
        }
    }

    /// <summary>
    /// 版本决策，逐行对齐 TaoWu ServerConfigManager.findMaxUpdateResVer /
    /// findMaxUpdateResVerThisAppVer：渠道灰度 + 账号尾号灰度 + AppVer→MaxResVer 限制。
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
            return data.AppVer.TryGetValue(appVer, out int max) ? max : 0;
        }

        /// <summary>对齐上游 findMaxUpdateAppVer：AppList 中最大的 AppVer，用于判定是否需要整包升级。</summary>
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
