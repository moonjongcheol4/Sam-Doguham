using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SamDoguham
{
    /// <summary>윈도우를 켤 때 한결도 같이 켜기. 지금 로그인한 사용자에게만 적용되고, 사용자가 설정에서 켰을 때만 등록한다.</summary>
    public static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Name = "SamDoguham";
        private static string Command => "\"" + Application.ExecutablePath + "\"";

        public static bool IsOn
        {
            get
            {
                try { using (var key = Registry.CurrentUser.OpenSubKey(RunKey)) return key?.GetValue(Name) is string; }
                catch (Exception) { return false; }
            }
        }

        /// <summary>켜거나 끈다. 학교 PC 정책으로 막혀 있으면 예외.</summary>
        public static void Set(bool on)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                if (on) key.SetValue(Name, Command);
                else key.DeleteValue(Name, false);
        }

        /// <summary>exe를 다른 폴더로 옮겼으면 등록해 둔 위치도 고친다. 등록된 exe가 그대로 있으면 건드리지 않는다.</summary>
        public static void FixPath()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                    if (key?.GetValue(Name) is string old && !File.Exists(old.Trim('"')))
                        key.SetValue(Name, Command);
            }
            catch (Exception) { }
        }
    }
}
