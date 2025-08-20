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
			// ManagerProvider.RegisterManager<UIMsgBoxManager>();
			ManagerProvider.RegisterManager<UIToastManager>();
			//
			// ManagerProvider.RegisterManager<CameraManager>();
			// await CameraManager.Instance.LoadAsync();
			ManagerProvider.RegisterManager<SceneManager>();
   //              
			// ManagerProvider.RegisterManager<ServerConfigManager>();

			
			SceneManager.Instance.SwitchScene<LoginScene>().Coroutine();
			await ETTask.CompletedTask;
			Log.Info("StartAsync");
		}
	}

}
