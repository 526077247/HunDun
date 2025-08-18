using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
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

		private int assemblyVer;
		private Assembly assembly;

		public CodeMode CodeMode { get; set; }

		private MemoryStream assStream;
		private MemoryStream pdbStream;
		
		public async ETTask Start()
		{
			if ((Define.Debug || OS.IsDebugBuild()) && PlayerPrefs.GetInt("DEBUG_LoadFromUrl", 0) == 1)
			{
				CodeMode = CodeMode.LoadFromUrl;
			}

			switch (this.CodeMode)
			{
				// case CodeMode.BuildIn:
				// {
				// 	foreach (var item in AppDomain.CurrentDomain.GetAssemblies())
				// 	{
				// 		Log.Info(item.FullName);
				// 		if (item.FullName.Contains("Unity.Code"))
				// 		{
				// 			assembly = item;
				// 			Log.Info("Get AOT Dll Success");
				// 			break;
				// 		}
				// 	}
				//
				// 	if (assembly == null)
				// 	{
				// 		Log.Error("Get AOT Dll Fail, 请将Init上的CodeMode改为LoadDll，或者在打包选项上开启热更代码打AOT");
				// 	}
				//
				// 	break;
				// }
				case CodeMode.LoadDll:
				{
					byte[] assBytes = null;
					byte[] pdbBytes = null;
// 					int version = PackageManager.Instance.Config.GetPackageMaxVersion(Define.DefaultName);
// 					if (this.assemblyVer != version) //dll版本不同
// 					{
// 						assembly = null;
// #if TOOLS
// 						//和内置包版本一致，检查是否有可用AOT代码
// 						if (PackageManager.Instance.CdnConfig.BuildHotfixAssembliesAOT &&
// 						    PackageManager.Instance.BuildInPackageConfig.GetBuildInPackageVersion(Define.DefaultName)
// 						    == version)
// 						{
							// foreach (var item in AppDomain.CurrentDomain.GetAssemblies())
							// {
							// 	if (item.FullName.Contains("Unity.Code"))
							// 	{
							// 		assembly = item;
							// 		Log.Info("Get AOT Dll Success");
							// 		break;
							// 	}
							// }
// 						}
// #endif
// 					}

					//没有内置AOTdll，或者热更完dll版本不同
					if (this.assembly == null)
					{
						(assBytes, pdbBytes) = await GetBytes();
						if (assBytes != null)
						{
							assembly = Assembly.Load(assBytes, pdbBytes);
							Log.Info("Get Dll Success !");
						}
						else
						{
							Log.Error("Get Dll Fail");
						}
					}

					// this.assemblyVer = version; //记录当前dll版本
					break;
				}
				case CodeMode.LoadFromUrl:
				{
					// int version = PackageManager.Instance.Config.GetPackageMaxVersion(Define.DefaultName);
					// var path = PlayerPrefs.GetString("DEBUG_LoadFromUrlPath", "http://127.0.0.1:8081/cdn/");
					// path += $"Code{version}.dll.bytes";
					//
					// UnityWebRequest www = UnityWebRequest.Get(path);
					// ETTask task = ETTask.Create();
					// var op = www.SendWebRequest();
					// op.completed += (a) => { task.SetResult(); };
					// await task;
					// if (www.result == UnityWebRequest.Result.Success)
					// {
					// 	assembly = Assembly.Load(www.downloadHandler.data);
					// }
					// else
					// {
					// 	Log.Error("下载dll失败： url: " + path);
					// }
				
					break;
				}
			}

			if (assembly != null)
			{
				// this.assemblyVer = PackageManager.Instance.Config.GetPackageMaxVersion(Define.DefaultName); //记录当前dll版本
				AssemblyManager.Instance.AddAssembly(GetType().Assembly);
				AssemblyManager.Instance.AddHotfixAssembly(assembly);
				IStaticAction start = new MonoStaticAction(assembly, "HunDun.Entry", "Start");
				start.Run();
			}
			else
			{
				Log.Error("assembly == null");
			}
		}

		private async ETTask<(byte[], byte[])> GetBytes()
		{
			// int version = PackageManager.Instance.Config.GetPackageMaxVersion(Define.DefaultName);
			byte[] assBytes = null, pdbBytes = null;
			// if (PackageManager.Instance.PlayMode != EPlayMode.EditorSimulateMode)
			// {
			// 	var op = PackageManager.Instance.LoadAssetAsync<TextAsset>(
			// 		$"{Define.HotfixLoadDir}Code{version}.dll.bytes", Define.DefaultName);
			// 	await op.Task;
			// 	assBytes = (op.AssetObject as TextAsset)?.bytes;
			// 	op.Release();
			// 	if (Define.Debug)
			// 	{
			// 		op = PackageManager.Instance.LoadAssetAsync<TextAsset>(
			// 			$"{Define.HotfixLoadDir}Code{version}.pdb.bytes", Define.DefaultName);
			// 		await op.Task;
			// 		pdbBytes = (op.AssetObject as TextAsset)?.bytes;
			// 		op.Release();
			// 	}
			// }
#if TOOLS
			// else
			{
				assBytes = File.ReadAllBytes($"{Define.HotfixDir}Code.dll");
				pdbBytes = File.ReadAllBytes($"{Define.HotfixDir}Code.pdb");
			}
#endif
			return (assBytes, pdbBytes);
		}

		public bool isReStart = false;

		public void ReStart()
		{
			isReStart = true;
		}
	}
}