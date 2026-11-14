using Godot;

namespace HunDun
{ 
    public static class Define
    { 
        public const string DefaultName = "DefaultPackage";
        public static bool IsSH;
        
        public const string HotfixLoadDir = "Code/Hotfix/";
        public const string HotfixDir = "res://AssetsPackage/" + HotfixLoadDir;


        public static readonly bool Debug = true;

        private const int dWidth = 1920;
        private const int dHeight = 1080;

        public static readonly float DesignScreenWidth =
                DisplayServer.WindowGetSize().X > DisplayServer.WindowGetSize().Y ? Mathf.Max(dWidth, dHeight) : Mathf.Min(dWidth, dHeight);
        public static readonly float DesignScreenHeight =
                DisplayServer.WindowGetSize().X > DisplayServer.WindowGetSize().Y ? Mathf.Min(dWidth, dHeight) : Mathf.Max(dWidth, dHeight);
        public static int LogLevel = Debug ? 1 : 5;
        
        public static int Process = 1;
        

        public const int MinRepeatedTimerInterval = 100;
    }
}