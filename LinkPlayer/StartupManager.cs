using System;
using Microsoft.Win32;
using System.IO;

namespace LinkPlayer
{
    public static class StartupManager
    {
        private static string appName = "LinkPlayer";
        public static bool IsStartupEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
            {
                return key != null && key.GetValue(appName) != null;
            }
        }

        public static void EnableStartup()
        {
            var exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                key.SetValue(appName, $"\"{exe}\"");
            }
        }

        public static void DisableStartup()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key.GetValue(appName) != null) key.DeleteValue(appName);
            }
        }
    }
}
