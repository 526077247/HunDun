using System;
using System.Numerics;
using System.Threading;
using ProtoBuf.Meta;

namespace ProtoBuf
{
    /// <summary>
    /// protobuf-net 类型绑定：BigInteger 为通用绑定，Godot 内建类型仅在运行时（非导表工具）注册。
    /// 导表工具定义 NOT_GODOT，此时不依赖 Godot 程序集。
    /// Vector2/Vector3 同时存在于 System.Numerics 与 Godot，故 Godot 类型一律使用完全限定名。
    /// </summary>
    [ProtoContract]
    public class BigIntegerSurrogate
    {
        [ProtoMember(1, OverwriteList = true)]
        public byte[] Data { get; set; }

        public static implicit operator BigInteger(BigIntegerSurrogate surrogate)
            => surrogate == null ? default : new BigInteger(surrogate.Data);

        public static implicit operator BigIntegerSurrogate(BigInteger value)
            => new BigIntegerSurrogate { Data = value.ToByteArray() };
    }

    public static class GodotTypeBindings
    {
        private static int initialized;

        /// <summary>
        /// 幂等注册。ProtobufHelper 静态构造与导表工具入口都会调用，避免重复 Add 抛异常。
        /// </summary>
        public static void Init()
        {
            if (Interlocked.Exchange(ref initialized, 1) != 0) return;

            RuntimeTypeModel.Default.Add(typeof(BigInteger), false).SetSurrogate(typeof(BigIntegerSurrogate));
#if !NOT_GODOT
            var model = RuntimeTypeModel.Default;
            model.Add(typeof(Godot.Vector3), false).SetSurrogate(typeof(Vector3Surrogate));
            model.Add(typeof(Godot.Vector2), false).SetSurrogate(typeof(Vector2Surrogate));
            model.Add(typeof(Godot.Color), false).SetSurrogate(typeof(ColorSurrogate));
#endif
        }

#if !NOT_GODOT
        [ProtoContract]
        public class Vector3Surrogate
        {
            [ProtoMember(1)] public float X;
            [ProtoMember(2)] public float Y;
            [ProtoMember(3)] public float Z;

            public static implicit operator Godot.Vector3(Vector3Surrogate s)
                => s == null ? Godot.Vector3.Zero : new Godot.Vector3(s.X, s.Y, s.Z);

            public static implicit operator Vector3Surrogate(Godot.Vector3 v)
                => new Vector3Surrogate { X = v.X, Y = v.Y, Z = v.Z };
        }

        [ProtoContract]
        public class Vector2Surrogate
        {
            [ProtoMember(1)] public float X;
            [ProtoMember(2)] public float Y;

            public static implicit operator Godot.Vector2(Vector2Surrogate s)
                => s == null ? Godot.Vector2.Zero : new Godot.Vector2(s.X, s.Y);

            public static implicit operator Vector2Surrogate(Godot.Vector2 v)
                => new Vector2Surrogate { X = v.X, Y = v.Y };
        }

        [ProtoContract]
        public class ColorSurrogate
        {
            [ProtoMember(1)] public float R;
            [ProtoMember(2)] public float G;
            [ProtoMember(3)] public float B;
            [ProtoMember(4)] public float A;

            public static implicit operator Godot.Color(ColorSurrogate s)
                => s == null ? Godot.Colors.White : new Godot.Color(s.R, s.G, s.B, s.A);

            public static implicit operator ColorSurrogate(Godot.Color c)
                => new ColorSurrogate { R = c.R, G = c.G, B = c.B, A = c.A };
        }
#endif
    }
}
