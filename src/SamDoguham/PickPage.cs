using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SamDoguham
{
    /// <summary>
    /// 한결 안에 든 화면: 뽑기(tools-html/pick.html)와 자리 바꾸기(seat.html).
    /// exe 안에 넣어 둔 화면을 꺼내 엣지의 앱 창으로 띄운다.
    /// 인터넷이 없어도 되고, 학생 이름은 이 컴퓨터 밖으로 나가지 않는다.
    /// </summary>
    public static class PickPage
    {
        public const string Pick = "pick.html", Seat = "seat.html";

        /// <summary>화면을 띄운다. 자리 바꾸기는 옆에 있는 class.js(우리 반 명렬의 번호와 이름)를 읽는다.</summary>
        public static void Open(string name)
        {
            string FilePath = Path.Combine(Store.Root, name), page = Build(name);
            if (!File.Exists(FilePath) || File.ReadAllText(FilePath, Encoding.UTF8) != page)
            {
                Directory.CreateDirectory(Store.Root);
                File.WriteAllText(FilePath, page, new UTF8Encoding(false));
            }
            OpenApp(new Uri(FilePath).AbsoluteUri);
        }

        /// <summary>
        /// 알깨기: 화면 파일(tools-html/egg) 여러 개를 한 폴더에 풀어 띄운다.
        /// 학급 기록은 엣지가 이 컴퓨터에 보관하므로 여기서 파일을 새로 풀어도 그대로 남는다.
        /// </summary>
        public static void OpenEgg()
        {
            const string head = "SamDoguham.egg.";
            string folder = Path.Combine(Store.Root, "egg");
            Directory.CreateDirectory(folder);
            var exe = typeof(PickPage).Assembly;
            foreach (string name in exe.GetManifestResourceNames())
            {
                if (!name.StartsWith(head, StringComparison.Ordinal)) continue;
                string file = Path.Combine(folder, name.Substring(head.Length));
                using (var s = exe.GetManifestResourceStream(name))
                using (var m = new MemoryStream())
                {
                    s.CopyTo(m);
                    byte[] now = m.ToArray();
                    if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(now)) File.WriteAllBytes(file, now);
                }
            }
            OpenApp(new Uri(Path.Combine(folder, "index.html")).AbsoluteUri);
        }

        /// <summary>주소를 엣지의 앱 창(주소창 없는 창)으로 띄운다. 엣지가 없거나 막혀 있으면 기본 브라우저로.</summary>
        public static void OpenApp(string url)
        {
            string edge = FindEdge();
            if (edge != null)
            {
                var room = Screen.FromPoint(Cursor.Position).WorkingArea;
                int w = room.Width * 9 / 10, h = room.Height * 9 / 10;
                try
                {
                    Process.Start(new ProcessStartInfo(edge, $"--app=\"{url}\" --window-size={w},{h} --window-position={room.X + (room.Width - w) / 2},{room.Y + (room.Height - h) / 2}") { UseShellExecute = false })?.Dispose();
                    return;
                }
                catch (Exception) { /* 엣지가 막혀 있으면 아래처럼 기본 브라우저로 */ }
            }
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        }

        /// <summary>귀여운 글꼴(주아체)을 화면 파일 안에 끼워 넣는다.</summary>
        internal static string Build(string name)
        {
            using (var s = typeof(PickPage).Assembly.GetManifestResourceStream("SamDoguham." + name))
            using (var r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd().Replace("@@JUA@@", "data:font/ttf;base64," + Convert.ToBase64String(AppFont.Read("Jua-Regular.ttf")));
        }

        private static string FindEdge()
        {
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
                try
                {
                    using (var key = root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe"))
                        if (key?.GetValue(null) is string path && File.Exists(path.Trim('"'))) return path.Trim('"');
                }
                catch (Exception) { }
            string usual = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe");
            return File.Exists(usual) ? usual : null;
        }
    }
}
