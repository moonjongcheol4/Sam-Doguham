using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SamDoguham
{
    /// <summary>
    /// 파일 저장·읽기 담당.
    /// 모든 개인 자료는 %LOCALAPPDATA%\SamDoguham 폴더에 저장된다.
    ///   settings.json        내 설정 (내 목록, 숨긴 도구, 순서, 연결한 수업 자료, 우리 학교)
    ///   keys.json            API 키 (암호화, KeyVault.cs)
    ///   theme.json            고른 글꼴·아이콘 (다른 도구도 읽음)
    ///   Fonts\, Icons\        고른 글꼴 파일(AppFont.cs), 아이콘 파일(IconSet.cs)
    ///   catalog-cache.json   마지막으로 받은 도구 목록 (인터넷이 끊겨도 켜지게)
    ///   release-cache.json   최신 버전 확인 결과 (6시간 동안 다시 씀)
    ///   Help\                 마지막으로 받은 사용법 (인터넷이 끊겨도 보이게, HelpDialog.cs)
    ///   Apps\도구id\          내려받은 도구들
    /// 런처 exe를 새 버전으로 바꿔도 이 폴더는 그대로 남는다.
    /// </summary>
    public static class Store
    {
        public const string Owner = "moonjongcheol4";
        public const string CatalogUrl = "https://raw.githubusercontent.com/moonjongcheol4/Sam-Doguham/main/tools.json";
        public const string HelpUrl = "https://raw.githubusercontent.com/moonjongcheol4/Sam-Doguham/main/help/";
        public static readonly TimeSpan ReleaseCacheLife = TimeSpan.FromMinutes(10);

        public static readonly string Root = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SamDoguham");
        public static readonly string SettingsFile = Path.Combine(Root, "settings.json");
        public static readonly string CatalogFile = Path.Combine(Root, "catalog-cache.json");
        public static readonly string ReleaseFile = Path.Combine(Root, "release-cache.json");
        public static readonly string AppsRoot = Path.Combine(Root, "Apps");

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };

        // ── JSON 읽기·쓰기 ──────────────────────────────────────

        public static T Parse<T>(string text) => Json.Deserialize<T>(text);
        public static string ToJson(object data) => Json.Serialize(data);
        public static object ParseLoose(string text) => Json.DeserializeObject(text);

        /// <summary>임시 파일에 먼저 쓴 뒤 바꿔치기한다. 쓰다가 꺼져도 원본이 깨지지 않게.</summary>
        public static void WriteJson(string path, object data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, Json.Serialize(data), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        // ── 내 설정 ────────────────────────────────────────────

        /// <summary>설정을 읽는다. 깨져 있으면 백업해 두고 기본값으로 연다.</summary>
        public static UserSettings LoadSettings(out string warning)
        {
            warning = null;
            if (!File.Exists(SettingsFile)) return new UserSettings();
            try
            {
                var s = Parse<UserSettings>(File.ReadAllText(SettingsFile, Encoding.UTF8)) ?? new UserSettings();
                s.Hidden = s.Hidden ?? new List<string>();
                s.Order = s.Order ?? new List<string>();
                s.Shortcuts = (s.Shortcuts ?? new List<Shortcut>()).Where(x => x != null && !string.IsNullOrWhiteSpace(x.Target)).ToList();
                s.LessonItems = (s.LessonItems ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                s.LessonHidden = (s.LessonHidden ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
                if (!string.IsNullOrEmpty(s.LessonFolder)) LessonTree.Add(s.LessonItems, s.LessonFolder);
                s.LessonFolder = "";
                s.TabOf = s.TabOf ?? new Dictionary<string, string>();
                s.NameOf = s.NameOf ?? new Dictionary<string, string>();
                s.Tabs = (s.Tabs ?? new List<TabDef>()).Where(x => x != null && !string.IsNullOrEmpty(x.Id)).ToList();
                if (string.IsNullOrEmpty(s.LessonTab)) s.LessonTab = "lesson";
                if (s.School != null && !s.School.IsValid()) s.School = null;
                if (s.School != null) { s.School.Address = s.School.Address ?? ""; s.School.Region = s.School.Region ?? ""; }
                return s;
            }
            catch (Exception)
            {
                try
                {
                    string backup = SettingsFile + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    File.Move(SettingsFile, backup);
                    warning = "내 설정 파일을 읽지 못해서 기본 설정으로 열었습니다.\n원래 파일은 같은 폴더에 백업해 두었습니다.";
                }
                catch (Exception)
                {
                    warning = "내 설정 파일을 읽지 못했습니다. 기본 설정으로 열었습니다.";
                }
                return new UserSettings();
            }
        }

        public static void SaveSettings(UserSettings s) => WriteJson(SettingsFile, s);

        // ── 도구 목록 ──────────────────────────────────────────

        /// <summary>
        /// 처음 켤 때 보여 줄 목록: 마지막으로 받은 목록 → 없으면 exe 안에 넣어 둔 기본 목록
        /// </summary>
        public static Catalog InitialCatalog()
        {
            try
            {
                if (File.Exists(CatalogFile))
                {
                    var c = ReadCatalog(File.ReadAllText(CatalogFile, Encoding.UTF8), out _);
                    if (c.Tools.Count > 0) return c;
                }
            }
            catch (Exception) { /* 아래 기본 목록으로 */ }

            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("SamDoguham.tools.json"))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return ReadCatalog(reader.ReadToEnd(), out _);
        }

        /// <summary>
        /// tools.json을 읽고 검사한다.
        /// 잘못 적힌 도구가 있으면 그 도구만 빼고 나머지는 보여 준다 (오타 하나로 전체가 안 뜨는 일 방지).
        /// </summary>
        public static Catalog ReadCatalog(string text, out List<string> skipped)
        {
            skipped = new List<string>();
            var raw = Parse<Catalog>(text);
            if (raw == null || raw.Tools == null) throw new ToolboxException("도구 목록 파일의 형식이 올바르지 않습니다.");

            var result = new Catalog { SchemaVersion = raw.SchemaVersion };
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var t in raw.Tools)
            {
                string problem = CheckTool(t);
                if (problem == null && !ids.Add(t.Id)) problem = "id가 겹칩니다";
                if (problem != null)
                {
                    skipped.Add((t?.Name ?? t?.Id ?? "(이름 없음)") + ": " + problem);
                    continue;
                }
                result.Tools.Add(t);
            }
            return result;
        }

        private static string CheckTool(ToolSpec t)
        {
            if (t == null) return "비어 있습니다";
            if (string.IsNullOrEmpty(t.Id) || !Regex.IsMatch(t.Id, @"^[a-z][a-z0-9-]{0,40}$")) return "id는 영어 소문자로 적어 주세요";
            if (string.IsNullOrWhiteSpace(t.Name) || t.Name.Length > 40) return "이름을 확인해 주세요";
            if (t.Title != null && t.Title.Length > 40) return "이름을 확인해 주세요";
            if (string.IsNullOrWhiteSpace(t.Tab)) t.Tab = "work"; // 처음 넣을 탭 (사용자가 옮길 수 있음)
            if (t.Id == "attendance" && t.Desc == "체험학습 출석") t.Desc = "오늘 출결·체험학습";   // 예전 목록의 설명
            if (t.Id == "attendance" && t.Tab == "work") t.Tab = "homeroom"; // 예전 목록에는 업무 도구로 적혀 있다 (1.2.0에서 담임 도구로 옮김)
            if (t.Kind != "app" && t.Kind != "web" && t.Kind != "soon") return "kind는 app, web, soon 중 하나";
            if (!IsColor(t.Color)) t.Color = "#5B6770";
            if (t.Kind == "app" && (string.IsNullOrEmpty(t.Repo) || !Regex.IsMatch(t.Repo, @"^[A-Za-z0-9._-]{1,100}$"))) return "repo(저장소 이름)를 확인해 주세요";
            if (t.Kind == "web" && !string.IsNullOrEmpty(t.Url) && !IsWeb(t.Url)) return "url은 https://로 시작해야 합니다";
            if (!string.IsNullOrEmpty(t.Exe) && (t.Exe.Contains("..") || Path.IsPathRooted(t.Exe))) return "exe 경로를 확인해 주세요";
            return null;
        }

        // ── 설치 기록 ──────────────────────────────────────────

        public static string ToolFolder(ToolSpec t) => Path.Combine(AppsRoot, t.Id);
        private static string ReceiptFile(ToolSpec t) => Path.Combine(ToolFolder(t), "installed.json");

        /// <summary>설치되어 있으면 기록을, 아니면 null을 돌려준다.</summary>
        public static Installed GetInstalled(ToolSpec t)
        {
            try
            {
                if (!File.Exists(ReceiptFile(t))) return null;
                var r = Parse<Installed>(File.ReadAllText(ReceiptFile(t), Encoding.UTF8));
                if (r == null || !string.Equals(r.Repo, t.Repo, StringComparison.OrdinalIgnoreCase)) return null;
                return File.Exists(ExeFullPath(t, r)) ? r : null;
            }
            catch (Exception) { return null; }
        }

        public static string ExeFullPath(ToolSpec t, Installed r) => Path.Combine(ToolFolder(t), r.ExePath ?? "");

        public static void SaveInstalled(ToolSpec t, Installed r) => WriteJson(ReceiptFile(t), r);

        // ── 버전 확인 결과 저장 ─────────────────────────────────

        public static ReleaseCache LoadReleaseCache()
        {
            try
            {
                if (File.Exists(ReleaseFile))
                {
                    var c = Parse<ReleaseCache>(File.ReadAllText(ReleaseFile, Encoding.UTF8));
                    if (c != null)
                    {
                        c.Packages = c.Packages ?? new Dictionary<string, PackageInfo>();
                        c.Errors = c.Errors ?? new Dictionary<string, string>();
                        return c;
                    }
                }
            }
            catch (Exception) { }
            return new ReleaseCache();
        }

        public static bool IsFresh(ReleaseCache c)
        {
            if (c == null || string.IsNullOrEmpty(c.CheckedAt)) return false;
            if (!DateTime.TryParse(c.CheckedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var at)) return false;
            var age = DateTime.UtcNow - at.ToUniversalTime();
            return age >= TimeSpan.Zero && age < ReleaseCacheLife;
        }

        // ── 검사 도우미 ────────────────────────────────────────

        public static bool IsColor(string v) => v != null && Regex.IsMatch(v, "^#[0-9A-Fa-f]{6}$");

        public static bool IsWeb(string v) =>
            Uri.TryCreate(v, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Length > 0;

        /// <summary>내 컴퓨터의 드라이브 경로인지 (C:\... 형태)</summary>
        public static bool IsLocal(string v) =>
            !string.IsNullOrEmpty(v) && v.Length >= 3 && char.IsLetter(v[0]) && v[1] == ':' && (v[2] == '\\' || v[2] == '/');

        /// <summary>"v1.2.0" 같은 태그를 비교 가능한 버전으로 바꾼다. 실패하면 null.</summary>
        public static Version ParseVersion(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            var m = Regex.Match(tag, @"(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?");
            if (!m.Success) return null;
            int Part(int i) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture) : 0;
            return new Version(Part(1), Part(2), Part(3), Part(4));
        }

        /// <summary>폴더 이름으로 쓸 수 없는 글자를 _로 바꾼다.</summary>
        public static string SafeName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Trim().Length == 0 ? "_" : s.Trim();
        }

        public static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch (Exception) { }
        }
    }
}
