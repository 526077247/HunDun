using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Godot;

namespace HunDun
{
    public class InterceptorLogger : ILog
    {
        private const int TraceLevel = 1;
        private const int DebugLevel = 2;
        private const int InfoLevel = 3;
        private const int WarningLevel = 4;
        
        public int CheckLv;
        public static string dir = OS.GetUserDataDir() + "/log/";
        public InterceptorLogger()
        {
            CheckLv = Define.LogLevel;
            CleanDirectory(dir,
                new List<string>()
                    {DateTime.Now.ToString("yyyy-MM-dd"), DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd")});
            WriteText("-------------------------华丽的分割线--------------------------------");
        }

        private static void CleanDirectory(string dir, List<string> ignoreList = null)
        {
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                return;
            }
            List<string> ignorePaths = new List<string>();
            if (ignoreList != null)
            {
                ignorePaths = ignoreList.Select(fileName => Path.Combine(dir, fileName)).ToList();
            }

            foreach (string subFile in Directory.GetFiles(dir))
            {
                if (!ignorePaths.Contains(subFile))
                {
                    File.Delete(subFile);
                }
            }
        }
        
        private void WriteText(string log)
        {
            log += "\r\n";
            try
            {
                var logPath = dir + DateTime.Now.ToString("yyyy-MM-dd");
                File.AppendAllText(logPath,log);
            }
            catch (Exception ex)
            {
                GD.PushError(ex);
            }
        }
        
        private bool CheckLogLevel(int level)
        {
            return CheckLv <= level;
        }

        public void Log(string msg)
        {
            Info(msg);
        }
        public void Exception(Exception ex)
        {
            Error(ex);
        }
        
        public void Trace(string msg)
        {
            if (CheckLogLevel(TraceLevel)) GD.Print(msg);
            WriteText($"[Trace] {DateTime.Now} {msg}");
        }

        public void Debug(string msg)
        {
            if (CheckLogLevel(DebugLevel))GD.Print(msg);
            WriteText($"[Debug] {DateTime.Now} {msg}");
        }

        public void Info(string msg)
        {
            if (CheckLogLevel(InfoLevel))GD.Print(msg);
            WriteText($"[Info] {DateTime.Now} {msg}");
        }

        public void Warning(string msg)
        {
            if (CheckLogLevel(WarningLevel))GD.PushWarning(msg);
            WriteText($"[Warning] {DateTime.Now} {msg}");
        }

        public void Error(string msg)
        {
            GD.PushError(msg);
            WriteText($"[Error] {DateTime.Now} {msg}");
        }

        public void Error(Exception e)
        {
            GD.PushError(e);
            WriteText($"[Error] {DateTime.Now} {e}");
        }

        public void Trace(string message, params object[] args)
        {
            if (CheckLogLevel(TraceLevel))GD.Print(string.Format(message, args));
            try
            {
                WriteText($"[Trace] {DateTime.Now} {string.Format(message, args)}");
            }
            catch
            {
            }
        }

        public void Warning(string message, params object[] args)
        {
            if (CheckLogLevel(WarningLevel)) GD.PushWarning(string.Format(message, args));
            try
            {
                WriteText($"[Warning] {DateTime.Now} {string.Format(message, args)}");
            }
            catch
            {
            }
        }

        public void Info(string message, params object[] args)
        {
            if (CheckLogLevel(InfoLevel)) GD.Print(string.Format(message, args));
            try
            {
                WriteText($"[Info] {DateTime.Now} {string.Format(message, args)}");
            }
            catch
            {
            }
        }

        public void Debug(string message, params object[] args)
        {
            if (CheckLogLevel(DebugLevel)) GD.Print(string.Format(message, args));
            try
            {
                WriteText($"[Debug] {DateTime.Now} {string.Format(message, args)}");
            }
            catch
            {
            }
        }

        public void Error(string message, params object[] args)
        {
            GD.PushError(string.Format(message, args));
            try
            {
                WriteText($"[Error] {DateTime.Now} {string.Format(message, args)}");
            }
            catch
            {
            }
        }
    }
}