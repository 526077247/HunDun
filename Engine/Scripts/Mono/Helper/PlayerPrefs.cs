using Godot;

namespace HunDun
{
    public static class PlayerPrefs
    {
        private static ConfigFile _config;
        private static string _path = "user://player_prefs.cfg";

        static PlayerPrefs()
        {
            _config = new ConfigFile();
            try
            {
                Error err = _config.Load(_path);
                if (err != Error.Ok)
                {
                    Log.Info("未找到配置文件，将创建新文件");
                }
            }
            catch (System.Exception e)
            {
                Log.Info("[PlayerPrefs] Load 失败，使用空配置: " + e.GetType().Name);
            }
        }

        public static void Save()
        {
            try { _config.Save(_path); }
            catch (System.Exception e) { Log.Info("[PlayerPrefs] Save 失败: " + e.GetType().Name); }
        }

        private static Variant Get(string key, Variant fallback)
        {
            try
            {
                if (_config != null && _config.HasSectionKey("Settings", key))
                {
                    return _config.GetValue("Settings", key);
                }
            }
            catch (System.Exception)
            {
            }
            return fallback;
        }

        public static void SetInt(string key, int value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static int GetInt(string key, int defaultValue = 0)
        {
            return Get(key, defaultValue).AsInt32();
        }

        public static void SetFloat(string key, float value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static float GetFloat(string key, float defaultValue = 0f)
        {
            return Get(key, defaultValue).AsSingle();
        }

        public static void SetString(string key, string value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static string GetString(string key, string defaultValue = "")
        {
            return Get(key, defaultValue).AsString();
        }

        public static void SetBool(string key, bool value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static bool GetBool(string key, bool defaultValue = false)
        {
            return Get(key, defaultValue).AsBool();
        }

        public static bool HasKey(string key)
        {
            try { return _config != null && _config.HasSectionKey("Settings", key); }
            catch (System.Exception) { return false; }
        }

        public static void DeleteKey(string key)
        {
            _config.EraseSectionKey("Settings", key);
            Save();
        }

        public static void DeleteAll()
        {
            _config.EraseSection("Settings");
            Save();
        }
    }
}