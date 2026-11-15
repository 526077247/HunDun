using System;
using Godot;

namespace HunDun
{
    /// <summary>
    /// CDN 寻址（平台名 / 渠道 / URL 拼装）。属于 Bundle 框架，与 Update 流程的业务决策无关。
    ///
    /// Mono 是宿主层，不能反向引用 Code 层的配置（ServerConfigCategory 在可热更的 Code.dll 里）。
    /// 因此由 Code 在启动时读好配置，把根地址作为一个普通 string 直接写进 <see cref="Root"/>；
    /// 宿主只持有这个值，不持有 Code 的方法引用。
    /// </summary>
    public static class BundleCdn
    {
        /// <summary>CDN 根地址，由 Code 层启动时直接赋值（通常取 ServerConfig.RouterListUrl）。</summary>
        public static string Root = "";

        public static string GetPlatformName()
        {
            if (!string.IsNullOrEmpty(BundleSetting.PlatformOverride))
            {
                return BundleSetting.PlatformOverride;
            }
            string name = OS.GetName();
            if (name == "Android") return "android";
            if (name == "iOS") return "ios";
            if (name == "Web") return "webgl";
            // Windows / macOS / Linux / UWP 等桌面平台统一归 pc
            return "pc";
        }

        public static string GetChannel()
        {
            return string.IsNullOrEmpty(BundleSetting.Channel) ? "common" : BundleSetting.Channel;
        }

        /// <summary>根地址：Code 写入的 Root 优先，其次 FallbackRoot；都为空表示未配置更新。</summary>
        public static string GetRoot()
        {
            string url = string.IsNullOrEmpty(Root) ? BundleSetting.FallbackRoot : Root;
            return (url ?? "").TrimEnd('/');
        }

        public static bool HasRoot
        {
            get { return !string.IsNullOrEmpty(GetRoot()); }
        }

        public static string GetUpdateListUrl()
        {
            long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            return $"{GetRoot()}/update_{GetPlatformName()}.list?timestamp={stamp}";
        }

        /// <summary>{channel}_{platform}/{version}.bytes 清单。</summary>
        public static string GetManifestUrl(int version)
        {
            return $"{GetRoot()}/{GetChannel()}_{GetPlatformName()}/{version}.bytes";
        }

        /// <summary>{channel}_{platform}/{hash} 内容寻址的 bundle 本体。</summary>
        public static string GetBundleUrl(string hash)
        {
            return $"{GetRoot()}/{GetChannel()}_{GetPlatformName()}/{hash}";
        }
    }
}
