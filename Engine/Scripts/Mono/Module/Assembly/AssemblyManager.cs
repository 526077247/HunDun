using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace HunDun
{
    public class AssemblyManager:IManager
    {
        public static AssemblyManager Instance;
        private HashSet<Assembly> temp;
        private HashSet<Assembly> hotfixTemp;
        private Dictionary<string, Type> allTypes;
        private UnOrderMultiMap<Assembly, Type> mapTypes;
        private Dictionary<string, Assembly> allAssembly;
        private Dictionary<string, Assembly> allAssemblyByName;
        private static ResolveEventHandler assemblyResolveHandler;
        #region override

        public void Init()
        {
            allAssembly = new Dictionary<string, Assembly>();
            allAssemblyByName = new Dictionary<string, Assembly>();
            foreach (var item in AppDomain.CurrentDomain.GetAssemblies())
            {
                allAssembly[item.FullName] = item;
                string simpleName = item.GetName().Name;
                if (!string.IsNullOrEmpty(simpleName))
                {
                    allAssemblyByName[simpleName] = item;
                }
                // Log.Info(item.FullName);
            }

            // ManagerProvider.Clear() 会 Destroy 本实例再重新 Init，先注销旧委托避免重复订阅
            if (assemblyResolveHandler != null)
            {
                AppDomain.CurrentDomain.AssemblyResolve -= assemblyResolveHandler;
            }
            assemblyResolveHandler = ResolveAssembly;
            AppDomain.CurrentDomain.AssemblyResolve += assemblyResolveHandler;

            Instance = this;
            temp = new HashSet<Assembly>();
            hotfixTemp = new HashSet<Assembly>();
            allTypes = new Dictionary<string, Type>();
            mapTypes = new UnOrderMultiMap<Assembly, Type>();
        }

        /// <summary>
        /// 优先按完整名称匹配；匹配不到时按简单名回退到宿主已加载的程序集。
        /// 热更 DLL 若由不同版本的 Godot.NET.Sdk 编译，其 GodotSharp 引用版本号会与
        /// 宿主不一致，而进程里只存在宿主的这一份 GodotSharp（PublicKeyToken=null，
        /// 允许按简单名绑定）。不回退会导致 Assembly.GetTypes() 抛 ReflectionTypeLoadException。
        /// </summary>
        private Assembly ResolveAssembly(object sender, ResolveEventArgs args)
        {
            if (allAssembly.TryGetValue(args.Name, out var assembly))
            {
                return assembly;
            }

            string simpleName;
            try
            {
                simpleName = new AssemblyName(args.Name).Name;
            }
            catch (Exception)
            {
                simpleName = null;
            }

            if (!string.IsNullOrEmpty(simpleName) && allAssemblyByName.TryGetValue(simpleName, out assembly))
            {
                Log.Info($"程序集按简单名回退解析: {args.Name} -> {assembly.FullName}");
                return assembly;
            }

            Log.Error($"程序集解析失败: {args.Name}");
            return null;
        }

        public void Destroy()
        {
            if (assemblyResolveHandler != null)
            {
                AppDomain.CurrentDomain.AssemblyResolve -= assemblyResolveHandler;
                assemblyResolveHandler = null;
            }
            Instance = null;
            allAssembly.Clear();
            allAssemblyByName.Clear();
            temp.Clear();
            hotfixTemp.Clear();
            allTypes.Clear();
            mapTypes.Clear();
        }

        #endregion

        public Dictionary<string, Type> GetTypes()
        {
            return allTypes;
        }

        public void AddAssembly(Assembly assembly)
        {
            // 原实现只判断 Contains 却从不 Add，导致每次都重复遍历并重复写入类型表，
            // RemoveHotfixAssembly 里的 temp.Remove 也永远无效。
            if (temp.Add(assembly))
            {
                foreach (Type type in assembly.GetTypes())
                {
                    allTypes[type.FullName] = type;
                    mapTypes.Add(assembly,type);
                }
            }
        }
        
        public void AddHotfixAssembly(Assembly assembly)
        {
            hotfixTemp.Add(assembly);
            AddAssembly(assembly);
        }

        public void RemoveHotfixAssembly()
        {
            foreach (var assembly in hotfixTemp)
            {
                if (mapTypes.TryGetValue(assembly, out var types) && types != null)
                {
                    foreach (var type in types)
                    {
                        allTypes.Remove(type.FullName);
                    }
                }

                mapTypes.Remove(assembly);
                temp.Remove(assembly);
            }
            hotfixTemp.Clear();
        }
    }
}