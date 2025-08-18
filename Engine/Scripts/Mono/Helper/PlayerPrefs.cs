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
            Error err = _config.Load(_path);
            if (err != Error.Ok)
            {
                GD.Print("未找到配置文件，将创建新文件");
            }
        }

        public static void Save()
        {
            _config.Save(_path);
        }

        public static void SetInt(string key, int value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static int GetInt(string key, int defaultValue = 0)
        {
            if (_config.HasSectionKey("Settings", key))
            {
                return (int) _config.GetValue("Settings", key);
            }

            return defaultValue;
        }

        public static void SetFloat(string key, float value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static float GetFloat(string key, float defaultValue = 0f)
        {
            if (_config.HasSectionKey("Settings", key))
            {
                return (float) _config.GetValue("Settings", key);
            }

            return defaultValue;
        }

        public static void SetString(string key, string value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static string GetString(string key, string defaultValue = "")
        {
            if (_config.HasSectionKey("Settings", key))
            {
                return (string) _config.GetValue("Settings", key);
            }

            return defaultValue;
        }

        public static void SetBool(string key, bool value)
        {
            _config.SetValue("Settings", key, value);
            Save();
        }

        public static bool GetBool(string key, bool defaultValue = false)
        {
            if (_config.HasSectionKey("Settings", key))
            {
                return (bool) _config.GetValue("Settings", key);
            }

            return defaultValue;
        }

        public static bool HasKey(string key)
        {
            return _config.HasSectionKey("Settings", key);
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