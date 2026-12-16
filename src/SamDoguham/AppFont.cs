using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace SamDoguham
{
    /// <summary>
    /// 고를 수 있는 글꼴 하나. 글꼴 파일은 exe 안에 들어 있다.
    /// 고른 글꼴은 %LOCALAPPDATA%\SamDoguham\theme.json에 적고 글꼴 파일도 Fonts 폴더에 꺼내 둔다.
    /// 다른 도구들은 theme.json만 읽으면 같은 글꼴을 쓸 수 있다.
    /// </summary>
    public class AppFont
    {
        public string Id, Name, Regular, Bold;   // Regular·Bold: 글꼴 파일 이름 (Bold가 없는 글꼴은 null)

        public static readonly AppFont[] All =
        {
            new AppFont { Id = "pretendard", Name = "프리텐다드", Regular = "Pretendard-Regular.ttf", Bold = "Pretendard-Bold.ttf" },
            new AppFont { Id = "nanumgothic", Name = "나눔고딕", Regular = "NanumGothic-Regular.ttf", Bold = "NanumGothic-Bold.ttf" },
            new AppFont { Id = "gowundodum", Name = "고운돋움", Regular = "GowunDodum-Regular.ttf" },
            new AppFont { Id = "jua", Name = "주아체", Regular = "Jua-Regular.ttf" }
        };
        public static AppFont Default => All[0];

        // ── 글꼴 올리기 ────────────────────────────────────────

        [DllImport("gdi32.dll")]
        private static extern IntPtr AddFontMemResourceEx(IntPtr pbFont, uint cbFont, IntPtr pdv, ref uint pcFonts);

        /// <summary>글꼴 파일 하나를 올린 결과</summary>
        private class Face
        {
            public PrivateFontCollection Holder;   // 놓아 버리면 글꼴도 사라지므로 계속 들고 있는다
            public FontFamily Family;
            public FontStyle Style;
        }

        private readonly Dictionary<string, Face> _faces = new Dictionary<string, Face>(); // 파일 이름 → 결과 (실패하면 null)

        /// <summary>이 컴퓨터에서 쓸 수 있는 글꼴인지</summary>
        public bool Usable => GetFace(Regular, FontStyle.Regular) != null;

        /// <summary>이 글꼴로 Font를 만든다. 굵은 글꼴이 없으면 보통으로, 아예 못 쓰면 null.</summary>
        public Font Make(float size, bool bold)
        {
            var face = (bold && Bold != null ? GetFace(Bold, FontStyle.Bold) : null) ?? GetFace(Regular, FontStyle.Regular);
            if (face == null) return null;
            try { return new Font(face.Family, size, face.Style, GraphicsUnit.Point); }
            catch (ArgumentException) { return null; }
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceEx(string file, uint flags, IntPtr reserved);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr thing);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr thing);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetTextFace(IntPtr dc, int count, StringBuilder name);
        private bool? _typable;

        /// <summary>
        /// 글 적는 칸(TextBox)에 쓸 글꼴. 이 칸은 윈도우가 옛 방식(GDI)으로 그려서 글꼴을 한 번 더 올려야 한다.
        /// 윈도우가 정말 이 글꼴을 집는지 물어보고, 아니면 null (부른 쪽에서 맑은 고딕을 쓴다).
        /// </summary>
        public Font MakeForTyping(float size)
        {
            var font = Make(size, false);
            if (font == null) return null;
            if (_typable == null)
            {
                _typable = false;
                try
                {
                    AddFontResourceEx(Extract(Regular), 0x10, IntPtr.Zero);   // 0x10: 이 프로그램에서만 쓰기
                    IntPtr dc = CreateCompatibleDC(IntPtr.Zero), h = font.ToHfont(), old = SelectObject(dc, h);
                    var got = new StringBuilder(64);
                    GetTextFace(dc, got.Capacity, got);
                    SelectObject(dc, old); DeleteObject(h); DeleteDC(dc);
                    _typable = new[] { 0, 1033, 1042 }.Select(x => font.FontFamily.GetName(x)).Append(font.FontFamily.Name)
                        .Any(x => string.Equals(x, got.ToString(), StringComparison.OrdinalIgnoreCase));
                }
                catch (Exception) { }
            }
            if (_typable == true) return font;
            font.Dispose();
            return null;
        }

        /// <summary>
        /// 글꼴 파일을 올린다 (한 번만). 보통·굵게를 한 묶음에 넣으면 윈도우가 하나만 알아보는 글꼴이 있어서
        /// (나눔고딕) 파일마다 따로 올린다. 메모리로 안 되면 파일로 꺼내서 한 번 더 해 본다.
        /// </summary>
        private Face GetFace(string file, FontStyle want)
        {
            if (_faces.TryGetValue(file, out var done)) return done;
            Face face = null;
            try { face = Check(FromMemory(Read(file)), want); } catch (Exception) { }
            if (face == null)
            {
                try
                {
                    var fonts = new PrivateFontCollection();
                    fonts.AddFontFile(Extract(file));
                    face = Check(fonts, want);
                }
                catch (Exception) { }
            }
            _faces[file] = face;
            return face;
        }

        private static PrivateFontCollection FromMemory(byte[] data)
        {
            // 메모리에 올린 글꼴은 프로그램이 끝날 때까지 놓아 주지 않는다 (일부러)
            IntPtr ptr = Marshal.AllocCoTaskMem(data.Length);
            Marshal.Copy(data, 0, ptr, data.Length);
            uint count = 0;
            try { AddFontMemResourceEx(ptr, (uint)data.Length, IntPtr.Zero, ref count); } // 일반 글자 그리기용
            catch (EntryPointNotFoundException) { }
            catch (DllNotFoundException) { }
            var fonts = new PrivateFontCollection();
            fonts.AddMemoryFont(ptr, data.Length);                                        // 그림 그리기용
            return fonts;
        }

        /// <summary>정말 Font가 만들어지는지 해 보고, 되는 모양(보통·굵게)을 고른다. 안 되면 null.</summary>
        private static Face Check(PrivateFontCollection fonts, FontStyle want)
        {
            foreach (var family in fonts.Families)
                foreach (var style in new[] { want, FontStyle.Regular, FontStyle.Bold })
                {
                    if (!family.IsStyleAvailable(style)) continue;
                    try
                    {
                        using (new Font(family, 10, style, GraphicsUnit.Point)) { }
                        return new Face { Holder = fonts, Family = family, Style = style };
                    }
                    catch (ArgumentException) { }
                }
            return null;
        }

        private IEnumerable<string> Files() => new[] { Regular, Bold }.Where(x => x != null);

        /// <summary>exe 안의 글꼴 파일을 꺼낸다 (크기를 줄이려고 압축해 둔 것은 푼다).</summary>
        internal static byte[] Read(string file)
        {
            using (var raw = typeof(AppFont).Assembly.GetManifestResourceStream("SamDoguham.Fonts." + file))
            using (var gz = new GZipStream(raw, CompressionMode.Decompress))
            using (var ms = new MemoryStream())
            {
                gz.CopyTo(ms);
                return ms.ToArray();
            }
        }

        // ── 고른 글꼴 기억하기 ──────────────────────────────────

        /// <summary>theme.json의 모양 (이름을 바꾸면 다른 도구가 못 읽는다)</summary>
        public class ThemeFile
        {
            public int schemaVersion { get; set; } = 1;
            public string font { get; set; }
            public string fontFile { get; set; }
            public string fontFileBold { get; set; }
            public string icons { get; set; }        // 아이콘 세트 이름 (1.0.7부터)
            public string iconFolder { get; set; }   // 그 세트의 ico 파일이 있는 폴더
        }

        public static readonly string ThemePath = Path.Combine(Store.Root, "theme.json");
        public static readonly string FontFolder = Path.Combine(Store.Root, "Fonts");

        /// <summary>theme.json을 읽는다. 없거나 못 읽으면 빈 값.</summary>
        public static ThemeFile ReadTheme()
        {
            try
            {
                if (File.Exists(ThemePath))
                    return Store.Parse<ThemeFile>(File.ReadAllText(ThemePath, Encoding.UTF8)) ?? new ThemeFile();
            }
            catch (Exception) { }
            return new ThemeFile();
        }

        /// <summary>지난번에 고른 글꼴. 없거나 못 읽으면 기본 글꼴.</summary>
        public static AppFont Chosen()
        {
            string id = ReadTheme().font;
            return All.FirstOrDefault(x => x.Id == id) ?? Default;
        }

        /// <summary>exe 안의 글꼴 파일을 Fonts 폴더에 꺼내고 그 위치를 돌려준다. 이미 있으면 그대로 둔다.</summary>
        private static string Extract(string file)
        {
            Directory.CreateDirectory(FontFolder);
            string path = Path.Combine(FontFolder, file);
            byte[] data = Read(file);
            if (File.Exists(path) && new FileInfo(path).Length == data.Length) return path;
            File.WriteAllBytes(path + ".tmp", data);   // 쓰다가 꺼져도 반쪽짜리 글꼴이 남지 않게
            Store.TryDelete(path);
            File.Move(path + ".tmp", path);
            return path;
        }

        /// <summary>글꼴·아이콘 파일을 꺼내 두고 theme.json에 적는다. 다른 도구는 다음에 켤 때 따라 바뀐다.</summary>
        public void Choose()
        {
            foreach (string file in Files()) Extract(file);
            var icons = IconSet.Current;
            icons.Extract();
            Store.WriteJson(ThemePath, new ThemeFile
            {
                font = Id,
                fontFile = Path.Combine(FontFolder, Regular),
                fontFileBold = Bold == null ? "" : Path.Combine(FontFolder, Bold),
                icons = icons.Id,
                iconFolder = icons.Folder
            });
        }

        /// <summary>처음 켰거나, 글꼴·아이콘 파일이 지워졌거나 바뀌었으면 다시 만들어 둔다.</summary>
        public static void EnsureShared(AppFont now)
        {
            try
            {
                IconSet.Current.Extract();   // 새 버전에서 그림이 바뀌었으면 여기서 새 그림으로 바뀐다
                if (ReadTheme().iconFolder != IconSet.Current.Folder || now.Files().Any(f => !File.Exists(Path.Combine(FontFolder, f)))) now.Choose();
            }
            catch (Exception) { /* 다른 도구가 글꼴·아이콘을 못 따라올 뿐, 한결은 그대로 쓸 수 있다 */ }
        }
    }
}
