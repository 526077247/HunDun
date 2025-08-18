using System;
using Godot;
using HunDun.LitJson.Extensions;

namespace HunDun.LitJson
{
    /// <summary>
    /// Godot内建类型拓展
    /// </summary>
    public static class GodotTypeBindings
    {
        static GodotTypeBindings()
        {
            Register();
        }

        public static void Register()
        {
            // 注册Type类型的Exporter
            JsonMapper.RegisterExporter<Type>((v, w) =>
            {
                w.Write(v.FullName);
            });

            JsonMapper.RegisterImporter<string, Type>((s) =>
            {
                return Type.GetType(s);
            });
            
            // 注册Vector2类型的Exporter
            Action<Vector2, JsonWriter> writeVector2 = (v, w) =>
            {
                w.WriteObjectStart();
                w.WriteProperty("X", v.X);
                w.WriteProperty("Y", v.Y);
                w.WriteObjectEnd();
            };

            JsonMapper.RegisterExporter<Vector2>((v, w) =>
            {
                writeVector2(v, w);
            });

            // 注册Vector3类型的Exporter
            Action<Vector3, JsonWriter> writeVector3 = (v, w) =>
            {
                w.WriteObjectStart();
                w.WriteProperty("X", v.X);
                w.WriteProperty("Y", v.Y);
                w.WriteProperty("Z", v.Z);
                w.WriteObjectEnd();
            };

            JsonMapper.RegisterExporter<Vector3>((v, w) =>
            {
                writeVector3(v, w);
            });

            // 注册Vector4类型的Exporter
            JsonMapper.RegisterExporter<Vector4>((v, w) =>
            {
                w.WriteObjectStart();
                w.WriteProperty("X", v.X);
                w.WriteProperty("Y", v.Y);
                w.WriteProperty("Z", v.Z);
                w.WriteProperty("W", v.W);
                w.WriteObjectEnd();
            });

            // 注册Quaternion类型的Exporter
            JsonMapper.RegisterExporter<Quaternion>((v, w) =>
            {
                w.WriteObjectStart();
                w.WriteProperty("X", v.X);
                w.WriteProperty("Y", v.Y);
                w.WriteProperty("Z", v.Z);
                w.WriteProperty("W", v.W);
                w.WriteObjectEnd();
            });

            // 注册Color类型的Exporter
            JsonMapper.RegisterExporter<Color>((v, w) =>
            {
                w.WriteObjectStart();
                w.WriteProperty("R", v.R);
                w.WriteProperty("G", v.G);
                w.WriteProperty("B", v.B);
                w.WriteProperty("A", v.A);
                w.WriteObjectEnd();
            });
            
        }

    }
}
