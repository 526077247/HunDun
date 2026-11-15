using Godot;
using System;

namespace HunDun
{
	public static class Entry
	{
		public static void Start()
		{
			StartAsync().Coroutine();
		}

		private static async ETTask StartAsync()
		{
			ManagerProvider.RegisterManager<Messager>();
			ManagerProvider.RegisterManager<LogManager>();
                
			ManagerProvider.RegisterManager<AttributeManager>();
                
			ManagerProvider.RegisterManager<CoroutineLockManager>();
			ManagerProvider.RegisterManager<TimerManager>();
                
			ManagerProvider.RegisterManager<CacheManager>();

			var cm = ManagerProvider.RegisterManager<ConfigManager>();
			await cm.LoadAsync();
                
			ManagerProvider.RegisterManager<ResourcesManager>();
			ManagerProvider.RegisterManager<GameObjectPoolManager>();
			// ManagerProvider.RegisterManager<ImageLoaderManager>();
			// ManagerProvider.RegisterManager<MaterialManager>();
                
			ManagerProvider.RegisterManager<I18NManager>();
			ManagerProvider.RegisterManager<UIManager>();

			// ManagerProvider.RegisterManager<CameraManager>();
			// await CameraManager.Instance.LoadAsync();
			ManagerProvider.RegisterManager<SceneManager>();

			ManagerProvider.RegisterManager<ServerConfigManager>();

			// 资源热更阶段 1：UpdateTask 三流程链（SetUpdateList → AppUpdate → BundleUpdate）。
			// 阶段 0 的宿主 pck 挂载已在 Init.AwakeAsync() 中、加载 Code.dll 之前完成。
			// 总开关由 UpdateSetting.Enabled 控制（可由 HUNDUN_UPDATE_ENABLED=1 强制开启）。
			if (UpdateSetting.Enabled)
			{
				UpdateRes res = await UpdateLauncher.RunAsync();
				// Restart / Quit 已请求退出进程，不能再继续进游戏场景。
				if (res == UpdateRes.Restart || res == UpdateRes.Quit)
				{
					return;
				}
			}

			SceneManager.Instance.SwitchScene<LoginScene>().Coroutine();
			await ETTask.CompletedTask;
			Log.Info("StartAsync");
		}
	}

}
