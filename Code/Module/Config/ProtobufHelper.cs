using System;
using System.IO;
using ProtoBuf;
using ProtoBuf.Meta;

namespace HunDun
{
    /// <summary>
    /// 配置二进制序列化入口。与上游 GenshinGamePlay 一致，使用 protobuf-net 的 RuntimeTypeModel。
    /// 绑定注册放在静态构造中，保证懒加载首次反序列化之前代理类型已就绪。
    /// </summary>
    public static class ProtobufHelper
    {
        static ProtobufHelper()
        {
            GodotTypeBindings.Init();
        }

        public static void Init()
        {
            GodotTypeBindings.Init();
        }

        public static T FromBytes<T>(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return default;
            return (T)FromBytes(typeof(T), bytes, 0, bytes.Length);
        }

        public static object FromBytes(Type type, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            return FromBytes(type, bytes, 0, bytes.Length);
        }

        public static object FromBytes(Type type, byte[] bytes, int index, int count)
        {
            if (bytes == null || bytes.Length == 0) return null;
            using (MemoryStream stream = new MemoryStream(bytes, index, count))
            {
                object o = RuntimeTypeModel.Default.Deserialize(stream, null, type);
                if (o is ISupportInitialize supportInitialize)
                {
                    supportInitialize.EndInit();
                }
                return o;
            }
        }

        public static byte[] ToBytes(object message)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                Serializer.NonGeneric.Serialize(stream, message);
                return stream.ToArray();
            }
        }

        public static void ToStream(object message, MemoryStream stream)
        {
            Serializer.NonGeneric.Serialize(stream, message);
        }

        public static object FromStream(Type type, MemoryStream stream)
        {
            object o = RuntimeTypeModel.Default.Deserialize(stream, null, type);
            if (o is ISupportInitialize supportInitialize)
            {
                supportInitialize.EndInit();
            }
            return o;
        }
    }
}
