using System;
using System.Security.Cryptography;

namespace HunDun
{
    // ---------------------------------------------------------------------
    // 签名 / 加密 / 哈希扩展点：默认空实现，运行时可替换。
    // 重要：验签必须最终由宿主 Mono 层提供公钥实现（本层就是宿主层），
    // 放进可被热更替换的 DLL 等于没验 —— 这也是这些接口放在 Bundle 框架而非 Update 流程的原因。
    // ---------------------------------------------------------------------
    public interface IHashProvider
    {
        string Compute(byte[] data);
    }

    public interface IManifestVerifier
    {
        bool Verify(byte[] rawManifest, VersionManifest manifest);
    }

    public interface IPackTransform
    {
        /// <summary>返回可用于校验/挂载的明文 pck 路径，默认 Identity。</summary>
        string Prepare(string downloadedPath);
    }

    public sealed class Sha256HashProvider : IHashProvider
    {
        public string Compute(byte[] data)
        {
            return Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
        }
    }

    public sealed class NullManifestVerifier : IManifestVerifier
    {
        public bool Verify(byte[] rawManifest, VersionManifest manifest)
        {
            return true;
        }
    }

    public sealed class IdentityPackTransform : IPackTransform
    {
        public string Prepare(string downloadedPath)
        {
            return downloadedPath;
        }
    }

    /// <summary>Bundle 框架的服务定位点，宿主启动时可整体替换实现（如接真实签名/解密）。</summary>
    public static class BundleServices
    {
        public static IHashProvider Hash = new Sha256HashProvider();
        public static IManifestVerifier Verifier = new NullManifestVerifier();
        public static IPackTransform Transform = new IdentityPackTransform();
    }
}
