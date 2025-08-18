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
        #region override

        public void Init()
        {
            allAssembly = new Dictionary<string, Assembly>();
            foreach (var item in AppDomain.CurrentDomain.GetAssemblies())
            {
                allAssembly.Add(item.FullName, item);
                // Log.Info(item.FullName);
            }
            AppDomain.CurrentDomain.AssemblyResolve += (sender, args) => 
            {
                if (allAssembly.TryGetValue(args.Name, out var assembly))
                {
                    return assembly;
                }
                Log.Error(args.Name);
                return null;
            };
            Instance = this;
            temp = new HashSet<Assembly>();
            hotfixTemp = new HashSet<Assembly>();
            allTypes = new Dictionary<string, Type>();
            mapTypes = new UnOrderMultiMap<Assembly, Type>();
        }

        public void Destroy()
        {
            Instance = null;
            allAssembly.Clear();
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
            if (!temp.Contains(assembly))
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
                if (mapTypes.TryGetValue(assembly, out var types))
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