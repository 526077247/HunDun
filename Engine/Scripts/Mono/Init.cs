using Godot;
using System;

namespace HunDun
{
	public enum CodeMode
	{
		LoadDll = 1, //加载dll
		// BuildIn = 2, //直接打进整包

		// Wolong = 3,
		LoadFromUrl = 4,
	}
	
	public partial class Init : Node
	{
		public CodeMode CodeMode = CodeMode.LoadDll;
		private bool IsInit = false;
		
		public static Init Instance { get; private set; }
		public override void _Ready()
		{
			base._Ready();
			Instance = this;
			AwakeAsync().Coroutine();
		}
		
		private async ETTask AwakeAsync()
		{

			InitGodotSetting();

			//设置时区
			TimeInfo.Instance.TimeZone = TimeZone.CurrentTimeZone.GetUtcOffset(DateTime.Now).Hours;
			System.AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
			{
				Log.Error(e.ExceptionObject.ToString());
			};
			

			ETTask.ExceptionHandler += Log.Error;

			Log.ILog = new GodotLogger();

			// 资源热更阶段 0：必须先挂补丁 pck 再加载 Code.dll ——
			// code bundle 内含热更 DLL 与更新 UI，挂载晚了 Assembly.Load 读到的仍是旧版本。
			HotfixPackLoader.Apply();
			
// #if !UNITY_EDITOR
//             if(this.CodeMode == CodeMode.BuildIn && !PackageManager.Instance.CdnConfig.BuildHotfixAssembliesAOT)
//                 this.CodeMode = CodeMode.LoadDll;
// #endif
			RegisterManager();

			CodeLoader.Instance.CodeMode = this.CodeMode;
			IsInit = true;
			
			await CodeLoader.Instance.Start();
		}

		public override void _Process(double delta)
		{
			base._Process(delta);
			if (!IsInit) return;
			TimeInfo.Instance.Update();
			CodeLoader.Instance.Update?.Invoke();
			ManagerProvider.Update();
			if (CodeLoader.Instance.isReStart)
			{
				ReStart().Coroutine();
			}

			WaitFrameFinish();
			
			CodeLoader.Instance.LateUpdate?.Invoke();
			ManagerProvider.LateUpdate();
		}
		private void WaitFrameFinish()
		{
			int count = GodotLifeTimeHelper.FrameFinishTask.Count;
			while (count-- > 0)
			{
				ETTask task = GodotLifeTimeHelper.FrameFinishTask.Dequeue();
				task.SetResult();
			}
		}
		public async ETTask ReStart()
		{
			CodeLoader.Instance.isReStart = false;
			// Resources.UnloadUnusedAssets();
			// await PackageManager.Instance.ForceUnloadAllAssets(Define.DefaultName);
			// Resources.UnloadUnusedAssets();
			ManagerProvider.Clear();
			// await PackageManager.Instance.UpdateConfig();
			//清两次，清干净
			GC.Collect();
			GC.Collect();
			Log.Debug("ReStart");

			RegisterManager();

			CodeLoader.Instance.OnApplicationQuit?.Invoke();
			await CodeLoader.Instance.Start();
		}

		private void RegisterManager()
		{
			ManagerProvider.RegisterManager<AssemblyManager>();
		}

		public override void _PhysicsProcess(double delta)
		{
			CodeLoader.Instance.FixedUpdate?.Invoke();
			ManagerProvider.FixedUpdate();
		}

		public override void _Notification(int what)
		{
			switch ((long)what)
			{
				case NotificationCrash: 
				case NotificationWMCloseRequest:
				{
					CodeLoader.Instance.OnApplicationQuit?.Invoke();
					PlayerPrefs.Save();
					GetTree().Quit();
					break;
				}
				case NotificationApplicationPaused:
				{
					CodeLoader.Instance.OnApplicationFocus?.Invoke(false);
					break;
				}
				case NotificationApplicationResumed:
				{
					CodeLoader.Instance.OnApplicationFocus?.Invoke(true);
					break;
				}
				case NotificationApplicationFocusIn:
				{
					CodeLoader.Instance.OnApplicationFocus?.Invoke(true);
					break;
				}
				case NotificationApplicationFocusOut:
				{
					CodeLoader.Instance.OnApplicationFocus?.Invoke(false);
					break;
				}
			}
			
		}

		// 一些Godot的设置项目
		void InitGodotSetting()
		{
			//设置帧率
			Engine.MaxFps = 60;
		}
	}
}
