using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace SamDoguham
{
    /// <summary>수업 자료 폴더에서 수업에 쓰는 파일(HTML·PPT·PDF·한글 등)을 찾는다. 실행 파일은 일부러 넣지 않는다.</summary>
    public static class LessonFiles
    {
        public const int Limit = 2000;

        /// <summary>자료 종류 (화면의 단추 순서)</summary>
        public static readonly string[] Kinds = { "HTML", "PPT", "PDF", "한글", "기타" };

        private static readonly Dictionary<string, string> KindOfExt = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".html"] = "HTML", [".htm"] = "HTML",
            [".ppt"] = "PPT", [".pptx"] = "PPT", [".pps"] = "PPT", [".ppsx"] = "PPT",
            [".pdf"] = "PDF",
            [".hwp"] = "한글", [".hwpx"] = "한글",
            [".doc"] = "기타", [".docx"] = "기타", [".xls"] = "기타", [".xlsx"] = "기타", [".mp4"] = "기타", [".show"] = "기타"
        };

        /// <summary>파일 고르기 창에 쓰는 "*.html;*.ppt;…"</summary>
        public static string Patterns => string.Join(";", KindOfExt.Keys.Select(x => "*" + x));

        /// <summary>파일의 종류. 수업 자료로 보지 않는 파일이면 null.</summary>
        public static string KindOf(string file) => KindOfExt.TryGetValue(Path.GetExtension(file), out var kind) ? kind : null;

        /// <summary>목록에 보이는 이름. 종류가 바로 보이게 뒤에 붙인다.</summary>
        public static string Title(string file)
        {
            string kind = KindOf(file);
            return Path.GetFileNameWithoutExtension(file) + "   [" + (kind == "기타" ? Path.GetExtension(file).TrimStart('.').ToUpperInvariant() : kind) + "]";
        }

        /// <summary>연결한 폴더와 파일에서 수업 자료를 모두 찾는다. 지금 없는 것은 missing에 담고 나머지는 그대로 보여 준다.</summary>
        public static List<string> FindAll(IEnumerable<string> items, List<string> missing, CancellationToken token)
        {
            var all = new List<string>();
            foreach (var item in items)
            {
                if (Directory.Exists(item)) all.AddRange(Find(item, token));
                else if (File.Exists(item)) all.Add(item);
                else missing.Add(item);
            }
            return all;
        }

        public static List<string> Find(string root, CancellationToken token)
        {
            if (!Directory.Exists(root)) throw new DirectoryNotFoundException();
            var result = new List<string>();
            void Walk(string dir, int depth)
            {
                token.ThrowIfCancellationRequested();
                if (depth > 12 || result.Count > Limit) return;
                try
                {
                    foreach (var f in Directory.GetFiles(dir))
                    {
                        // "~$"로 시작하는 것은 열려 있는 문서의 임시 파일이다
                        if (KindOf(f) == null || Path.GetFileName(f).StartsWith("~$")) continue;
                        if ((File.GetAttributes(f) & FileAttributes.Hidden) == 0) result.Add(f);
                    }
                    foreach (var d in Directory.GetDirectories(dir))
                    {
                        var attr = File.GetAttributes(d);
                        if ((attr & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        if ((attr & FileAttributes.ReparsePoint) != 0 && IsLink(d)) continue;
                        Walk(d, depth + 1);
                    }
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            Walk(root, 0);
            result.Sort(Compare);
            return result;
        }

        /// <summary>폴더별로 차례대로, 숫자는 크기 순서로 (2차시가 10차시보다 앞)</summary>
        internal static int Compare(string a, string b)
        {
            var x = a.Split('\\', '/');
            var y = b.Split('\\', '/');
            for (int i = 0; i < Math.Min(x.Length, y.Length); i++)
            {
                int c = Natural(x[i], y[i]);
                if (c != 0) return c;
            }
            return x.Length - y.Length;
        }

        private static int Natural(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (IsDigit(a[i]) && IsDigit(b[j]))
                {
                    string x = Number(a, ref i), y = Number(b, ref j);
                    int c = x.Length != y.Length ? x.Length - y.Length : string.CompareOrdinal(x, y);
                    if (c != 0) return c;
                }
                else
                {
                    int c = string.Compare(a, i, b, j, 1, StringComparison.CurrentCultureIgnoreCase);
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (a.Length - i) - (b.Length - j);
        }

        private static bool IsDigit(char c) => c >= '0' && c <= '9';

        private static string Number(string s, ref int i)
        {
            int from = i;
            while (i < s.Length && IsDigit(s[i])) i++;
            return s.Substring(from, i - from).TrimStart('0');
        }

        // 원드라이브 폴더도 '연결된 폴더'(ReparsePoint)로 보일 때가 있다. 그건 들어가고,
        // 다른 곳을 가리키는 진짜 바로 연결(정션·심볼릭 링크)만 건너뛴다 (끝없이 도는 것을 막으려고).

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FindData
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            public uint SizeHigh, SizeLow, Tag, Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstFileW(string path, out FindData data);
        [DllImport("kernel32.dll")]
        private static extern bool FindClose(IntPtr handle);

        private static bool IsLink(string dir)
        {
            try
            {
                var h = FindFirstFileW(dir, out var data);
                if (h == new IntPtr(-1)) return true;
                FindClose(h);
                const uint Junction = 0xA0000003, Symlink = 0xA000000C;
                return data.Tag == Junction || data.Tag == Symlink;
            }
            catch (Exception) { return true; }
        }
    }
}
