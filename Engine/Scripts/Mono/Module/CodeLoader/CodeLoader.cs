using System;
using System.Reflection;
using System.Runtime.Loader;
using Godot;

namespace HunDun
{
	public class CodeLoader
	{
		public static CodeLoader Instance = new CodeLoader();

		public Action Update;
		public Action LateUpdate;
		public Action FixedUpdate;
		public Action OnApplicationQuit;
		public Action<bool> OnApplicationFocus;

		private Assembly assembly;

		public CodeMode CodeMode { get; set; }

		public async ETTask Start()
		{
			if ((Define.Debug || OS.IsDebugBuild()) && PlayerPrefs.GetInt("DEBUG_LoadFromUrl", 0) == 1)
			{
				CodeMode = CodeMode.LoadFromUrl;
			}

			// 默认 AssemblyLoadContext 无法卸载已加载的程序集：重启时先清掉旧的类型映射，
			// 并强制重新读取 DLL。原实现因 assembly 字段一直非空会跳过加载，ReStart 等于没生效。
			AssemblyManager.Instance.RemoveHotfixAssembly();
			this.assembly = null;

			switch (this.CodeMode)
			{
				case CodeMode.LoadDll:
				{
					(byte[] assBytes, byte[] pdbBytes) = await GetBytes();
					if (assBytes == null || assBytes.Length == 0)
					{
						Log.Error($"热更 DLL 读取失败: {Define.HotfixDir}Code.dll");
						break;
					}

					try
					{
						this.assembly = LoadIntoHostContext(assBytes, pdbBytes);
						Log.Info($"Get Dll Success ! ({Define.HotfixDir}Code.dll)");
					}
					catch (Exception e)
					{
						Log.Error(e);
						this.assembly = null;
					}
					break;
				}
				case CodeMode.LoadFromUrl:
				{
					Log.Error("CodeMode.LoadFromUrl 尚未实现，请在 Init 上使用 CodeMode.LoadDll");
					break;
				}
			}

			if (this.assembly == null)
			{
				Log.Error("assembly == null");
				return;
			}

			// GetTypes() 会强制解析热更 DLL 的全部引用，把 LoaderExceptions 打全，
			// 避免只看到一条 ReflectionTypeLoadException 却不知道缺哪个程序集。
			try
			{
				AssemblyManager.Instance.AddAssembly(GetType().Assembly);
				AssemblyManager.Instance.AddHotfixAssembly(this.assembly);
				IStaticAction start = new MonoStaticAction(this.assembly, "HunDun.Entry", "Start");
				start.Run();
			}
			catch (ReflectionTypeLoadException e)
			{
				Log.Error(e);
				foreach (var loaderException in e.LoaderExceptions)
				{
					Log.Error(loaderException);
				}
			}
			catch (Exception e)
			{
				Log.Error(e);
			}
		}

		/// <summary>
		/// 把热更 DLL 加载到「宿主主程序集所在的 ALC」，而不是 Assembly.Load(byte[]) 的独立 ALC。
		///
		/// Godot 4 用 IsolatedComponentLoadContext 加载主程序集(Mono.dll)，其中 GodotSharp 的
		/// NativeFuncs 已完成 Initialize()。若改用 Assembly.Load(byte[])，热更 DLL 会进入独立的
		/// "Assembly.Load(byte[], ...)" ALC；该 ALC 无法回退到宿主 ALC，解析 GodotSharp/Mono 时会在
		/// Default ALC 里重新加载第二份。第二份 GodotSharp 的 NativeFuncs 从未初始化（函数指针全 0），
		/// 于是任何 StringName 转换都会 AccessViolationException —— 导出包必崩；编辑器内因 Default ALC
		/// 的 GodotSharp 早已初始化，所以不复现。同时 Mono.dll 也会被加载两份，Define 的静态构造执行两次，
		/// 恰好构成崩溃栈里 "Define..cctor → DisplayServer..cctor → StringName..ctor" 的形态。
		///
		/// 主 ALC 不可卸载，同名程序集也无法重复 LoadFromStream，因此进程内 ReStart 复用已加载的
		/// Code 程序集；需要加载新版本 Code.dll 时走进程级重启(UpdateRestart)。
		/// </summary>
		private static Assembly LoadIntoHostContext(byte[] assBytes, byte[] pdbBytes)
		{
			AssemblyLoadContext ctx = AssemblyLoadContext.GetLoadContext(typeof(CodeLoader).Assembly)
			                          ?? AssemblyLoadContext.Default;

			foreach (Assembly loaded in ctx.Assemblies)
			{
				if (loaded.GetName().Name == "Code")
				{
					return loaded;
				}
			}

			using (System.IO.MemoryStream ms = new System.IO.MemoryStream(assBytes))
			{
				if (pdbBytes != null && pdbBytes.Length > 0)
				{
					using (System.IO.MemoryStream pms = new System.IO.MemoryStream(pdbBytes))
					{
						return ctx.LoadFromStream(ms, pms);
					}
				}
				return ctx.LoadFromStream(ms);
			}
		}

		/// <summary>
		/// 通过 res:// 读取热更 DLL，编辑器与导出 PCK 都可用。
		/// 原实现用 File.ReadAllBytes("AssetsPackage/...") 且包在 #if TOOLS 里：
		/// 导出后既没有 TOOLS 宏、工作目录也不再是项目目录，必然返回 null。
		/// </summary>
		private static ETTask<(byte[], byte[])> GetBytes()
		{
			string dllPath = $"{Define.HotfixDir}Code.dll";
			string pdbPath = $"{Define.HotfixDir}Code.pdb";

			byte[] assBytes = FileAccess.FileExists(dllPath) ? FileAccess.GetFileAsBytes(dllPath) : null;
			byte[] pdbBytes = Define.Debug && FileAccess.FileExists(pdbPath)
				? FileAccess.GetFileAsBytes(pdbPath)
				: null;

			ETTask<(byte[], byte[])> task = ETTask<(byte[], byte[])>.Create(true);
			task.SetResult((assBytes, pdbBytes));
			return task;
		}

		public bool isReStart = false;

		public void ReStart()
		{
			isReStart = true;
		}
	}
}