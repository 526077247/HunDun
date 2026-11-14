using System;
using System.Collections.Generic;

namespace HunDun
{
    public class ConfigManager : IManager
    {
        public static ConfigManager Instance { get; private set; }
        public IConfigLoader ConfigLoader { get; set; }

        public Dictionary<Type, object> AllConfig = new Dictionary<Type, object>();

        /// <summary>
        /// 启动时只缓存配置字节，反序列化推迟到首次访问 XxxCategory.Instance。
        /// </summary>
        private static Dictionary<string, byte[]> cachedBytes;

        #region override

        public void Init()
        {
            Instance = this;
            ConfigLoader = new ConfigLoader();
        }

        public void Destroy()
        {
            Instance = null;
            ConfigLoader = null;
            AllConfig.Clear();
            cachedBytes?.Clear();
            cachedBytes = null;
        }

        #endregion

        /// <summary>
        /// 懒加载入口：命中已反序列化对象直接返回，否则从字节缓存按需反序列化并缓存。
        /// ReleaseConfig 只移除对象，字节仍在，再次访问会重新反序列化。
        /// </summary>
        public static T GetConfig<T>() where T : ProtoObject
        {
            if (Instance == null) return null;

            Type type = TypeInfo<T>.Type;
            if (Instance.AllConfig.TryGetValue(type, out var obj))
                return obj as T;

            if (cachedBytes != null && cachedBytes.TryGetValue(type.Name, out var bytes))
            {
                obj = ProtobufHelper.FromBytes(type, bytes, 0, bytes.Length);
                lock (Instance.AllConfig)
                {
                    Instance.AllConfig[type] = obj;
                }
                return obj as T;
            }

            Log.Error($"配置字节未缓存: {type.Name}");
            return null;
        }

        public async ETTask<T> LoadOneConfig<T>(string name = "", bool cache = false) where T : ProtoObject
        {
            Type configType = TypeInfo<T>.Type;
            if (string.IsNullOrEmpty(name))
                name = configType.Name;

            byte[] oneConfigBytes = await this.ConfigLoader.GetOneConfigBytes(name);
            if (oneConfigBytes == null || oneConfigBytes.Length == 0)
            {
                Log.Error($"配置字节为空: {name}");
                return null;
            }

            object category = ProtobufHelper.FromBytes(configType, oneConfigBytes, 0, oneConfigBytes.Length);
            if (cache)
                this.AllConfig[configType] = category;

            return category as T;
        }

        public async ETTask LoadAsync()
        {
            this.AllConfig.Clear();
            cachedBytes = new Dictionary<string, byte[]>();
            await this.ConfigLoader.GetAllConfigBytes(cachedBytes);
        }

        public void ReleaseConfig<T>() where T : ProtoObject, IMerge
        {
            AllConfig.Remove(TypeInfo<T>.Type);
        }
    }
}
