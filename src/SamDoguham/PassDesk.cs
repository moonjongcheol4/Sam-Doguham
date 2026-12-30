using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace SamDoguham
{
    /// <summary>
    /// 학생 명단(전교생·따로 만든 명단)과 확인증(급식 우선 확인증, 외출증·조퇴증 등). 화면은 tools-html/pass.html이고 PhotoServer가 127.0.0.1에서만 보여 준다.
    /// 전교생 이름과 발급 기록이 있으므로
    ///  - 파일(pass.dat, pass-class.dat)은 윈도우 암호로 잠근다 (ClassBook과 같은 방식).
    ///  - 인터넷으로는 명렬표 시트를 읽어 오기만 하고 아무것도 보내지 않는다. 시트 주소도 이 컴퓨터에만 둔다.
    /// </summary>
    public static class PassDesk
    {
        private class Saved
        {
            public long Rev { get; set; }
            public string Link { get; set; } = "";    // 구글 시트 번호 (주소 전체가 아니다)
            public string Ui { get; set; } = "{}";    // 화면이 쓰는 내용: 양식, 자주 쓰는 명단, 담당 교사, 발급 기록
        }

        private class Roster
        {
            public string At { get; set; } = "";      // 읽은 때
            public string From { get; set; } = "";    // "sheet" 또는 "file"
            public int Gone { get; set; }
            public List<string> Notes { get; set; } = new List<string>();
            public List<object[]> Pupils { get; set; } = new List<object[]>();   // [학년, 반, 번호, 이름]
        }

        private static readonly string StateFile = Path.Combine(Store.Root, "pass.dat"), RosterFile = Path.Combine(Store.Root, "pass-class.dat");
        private static readonly object Gate = new object();
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler { UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 15 * 1024 * 1024 };

        internal static PhotoServer.Reply Handle(string method, string[] parts, byte[] body)
        {
            string what = parts.Length == 1 ? "" : parts.Length == 2 ? parts[1] : "?";
            try
            {
                if (what == "" && method == "GET") return All();
                if (what == "state" && method == "PUT") return SaveState(Body(body));
                if (what == "link" && method == "POST") return SetLink(Body(body));
                if (what == "refresh" && method == "POST") return Refresh();
                if (what == "files" && method == "POST") return AddFiles(Body(body));
                if (what == "cells" && method == "POST") return PhotoServer.Reply.Json(Store.ToJson(OneFile(Body(body))));
                if (what == "class" && method == "POST") return Ours(Body(body));
                if (what == "roster" && method == "DELETE") return Forget();
            }
            catch (ToolboxException e) { return PhotoServer.Reply.Error(400, e.Message); }
            catch (IOException) { return PhotoServer.Reply.Error(500, "저장하지 못했어요. 디스크 공간이나 백신을 확인해 주세요."); }
            return PhotoServer.Reply.Error(404, "not found");
        }

        private static Dictionary<string, object> Body(byte[] body)
        {
            try { if (Store.ParseLoose(Encoding.UTF8.GetString(body)) is Dictionary<string, object> d) return d; }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { }
            throw new ToolboxException("보낸 내용이 올바르지 않아요.");
        }

        private static string Str(Dictionary<string, object> d, string key) => d.TryGetValue(key, out var v) ? v as string ?? "" : "";

        // ── 읽고 쓰기 ─────────────────────────────────────────

        private static T Load<T>(string file) where T : class, new()
        {
            if (!File.Exists(file)) return new T();
            string text = KeyVault.Unlock(File.ReadAllText(file, Encoding.UTF8));
            try { if (text.Length > 0 && Store.Parse<T>(text) is T d) return d; }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { }
            File.Copy(file, file + ".backup", true);   // 다른 컴퓨터에서 온 파일 등. 지우지 않고 남겨 둔다
            return new T();
        }

        private static void Write(string file, object data)
        {
            Directory.CreateDirectory(Store.Root);
            string temp = file + ".tmp";
            File.WriteAllText(temp, KeyVault.Lock(Store.ToJson(data)), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file);
        }

        // ── 한결 본체와 잇기 (명렬은 화면 쪽 스레드에서만 만진다) ──

        /// <summary>우리 반 명렬: 이름("2학년 3반")과 [번호, 이름]. 연락처는 넘기지 않는다.</summary>
        internal static Func<KeyValuePair<string, List<object[]>>> OurClass = () => new KeyValuePair<string, List<object[]>>("", new List<object[]>());
        internal static Action OpenOurClass = () => { };
        /// <summary>전교생 명단에서 고른 반으로 우리 반 명렬을 채운다. 못 하면 까닭을 담은 예외.</summary>
        internal static Action<int, int, List<RosterReader.Pupil>> FillOurClass = (g, c, all) => { };

        private static PhotoServer.Reply Ours(Dictionary<string, object> d)
        {
            if (d.TryGetValue("open", out var open) && open is bool yes && yes) { OpenOurClass(); return All(); }
            if (!(d.TryGetValue("g", out var g) && g is int G && d.TryGetValue("c", out var c) && c is int C)) throw new ToolboxException("보낸 내용이 올바르지 않아요.");
            List<RosterReader.Pupil> room;
            lock (Gate) room = School(Load<Roster>(RosterFile)).Where(p => p.G == G && p.C == C).ToList();
            if (room.Count == 0) throw new ToolboxException("전교생 명단에 그 반이 없어요.");
            FillOurClass(G, C, room);
            return All();
        }

        private static List<RosterReader.Pupil> School(Roster r) => r.Pupils.Where(p => p != null && p.Length >= 4)
            .Select(p => new RosterReader.Pupil { G = Convert.ToInt32(p[0]), C = Convert.ToInt32(p[1]), N = Convert.ToInt32(p[2]), Name = p[3] as string ?? "" }).ToList();

        private static readonly Regex Loose = new Regex(@"^x(\d)\.(\d{1,2})-(.+)$", RegexOptions.Singleline), Numbered = new Regex(@"^(\d)-(\d{1,2})-(\d{1,3})$");

        /// <summary>
        /// 빠른 학생 검색이 쓰는 학생 모두: 전교생 + 우리 반 + 따로 만든 명단에만 있는 학생. 무엇 하나만 넣어도 된다.
        /// 학년·반·번호를 모르는 학생은 그 자리가 0이다. (pass.html의 pool과 같은 규칙)
        /// </summary>
        public static List<RosterReader.Pupil> Pupils()
        {
            Roster roster; Saved saved;
            lock (Gate) { roster = Load<Roster>(RosterFile); saved = Load<Saved>(StateFile); }
            return Together(School(roster), OurClass(), Members(saved.Ui));
        }

        private static List<KeyValuePair<string, string>> Members(string ui)
        {
            var all = new List<KeyValuePair<string, string>>();
            if (Store.ParseLoose(ui) is Dictionary<string, object> d && d.TryGetValue("lists", out var lists) && lists is object[] ls)
                foreach (var l in ls.OfType<Dictionary<string, object>>())
                    if (l.TryGetValue("m", out var m) && m is object[] ms)
                        foreach (var x in ms.OfType<Dictionary<string, object>>()) all.Add(new KeyValuePair<string, string>(Str(x, "k"), Str(x, "n")));
            return all;
        }

        internal static List<RosterReader.Pupil> Together(List<RosterReader.Pupil> school, KeyValuePair<string, List<object[]>> ours, List<KeyValuePair<string, string>> members)
        {
            var all = new List<RosterReader.Pupil>(school);
            var rooms = new HashSet<string>(school.Select(p => p.G + "-" + p.C));
            var keys = new HashSet<string>(school.Select(p => p.Key));
            void Add(int g, int c, int n, string name)
            {
                if (name.Length > 0 && keys.Add(n > 0 ? g + "-" + c + "-" + n : "x" + g + "." + c + "-" + name)) all.Add(new RosterReader.Pupil { G = g, C = c, N = n, Name = name });
            }

            var room = Regex.Match(ours.Key ?? "", @"([1-6])\s*학년\s*(\d{1,2})\s*반|^\s*([1-6])\s*-\s*(\d{1,2})\s*반?\s*$");
            int G = room.Success ? int.Parse(room.Groups[1].Success ? room.Groups[1].Value : room.Groups[3].Value) : 0, C = room.Success ? int.Parse(room.Groups[2].Success ? room.Groups[2].Value : room.Groups[4].Value) : 0;
            if (!rooms.Contains(G + "-" + C))
                foreach (var s in ours.Value) Add(G, C, G > 0 ? Convert.ToInt32(s[0]) : 0, s[1] as string ?? "");

            foreach (var m in members)
            {
                Match loose = Loose.Match(m.Key), num = Numbered.Match(m.Key);
                if (loose.Success)
                {
                    int g = int.Parse(loose.Groups[1].Value), c = int.Parse(loose.Groups[2].Value);
                    if (all.Count(p => p.N > 0 && p.Name.Replace(" ", "") == m.Value.Replace(" ", "") && (g == 0 || p.G == g) && (c == 0 || p.C == c)) != 1) Add(g, c, 0, m.Value);
                }
                else if (num.Success)
                {
                    int g = int.Parse(num.Groups[1].Value), c = int.Parse(num.Groups[2].Value), n = int.Parse(num.Groups[3].Value);
                    if (all.Count(p => p.Name == m.Value && p.G == g) == 1) continue;       // 반이 바뀐 학생
                    if (!rooms.Contains(g + "-" + c)) Add(g, c, n, m.Value);                // 전교생에 그 반이 있는데 없으면 전학 간 학생
                }
            }
            return all.OrderBy(p => p.N == 0).ThenBy(p => p.G).ThenBy(p => p.C).ThenBy(p => p.N).ToList();
        }

        /// <summary>오늘 아직 시트를 안 읽었으면 조용히 새로 읽는다. 못 읽으면 앞에 읽은 명렬을 쓴다.</summary>
        public static void Freshen()
        {
            try
            {
                lock (Gate) if (Load<Saved>(StateFile).Link.Length == 0 || Load<Roster>(RosterFile).At.StartsWith(DateTime.Now.ToString("yyyy-MM-dd"))) return;
                Refresh();
            }
            catch (Exception) { }
        }

        private static PhotoServer.Reply All()
        {
            var ours = OurClass();
            lock (Gate)
            {
                var s = Load<Saved>(StateFile); var r = Load<Roster>(RosterFile); var font = AppFont.Chosen();
                return PhotoServer.Reply.Json("{\"rev\":" + s.Rev + ",\"link\":" + Store.ToJson(s.Link.Length > 0) + ",\"ui\":" + s.Ui
                    + ",\"roster\":" + Store.ToJson(r) + ",\"our\":" + Store.ToJson(new { name = ours.Key, stu = ours.Value }) + ",\"font\":" + Store.ToJson(new[] { font.Regular, font.Bold }) + "}");
            }
        }

        /// <summary>화면 내용을 저장한다. 다른 창이 먼저 저장했으면 409를 돌려주고, 화면이 새로 읽어 다시 고친다.</summary>
        private static PhotoServer.Reply SaveState(Dictionary<string, object> d)
        {
            if (!d.TryGetValue("rev", out var rev) || !d.TryGetValue("ui", out var ui) || !(ui is Dictionary<string, object>)) throw new ToolboxException("보낸 내용이 올바르지 않아요.");
            lock (Gate)
            {
                var s = Load<Saved>(StateFile);
                if (Convert.ToInt64(rev) != s.Rev) return PhotoServer.Reply.Error(409, "다른 창에서 먼저 바꿨어요.");
                s.Rev++;
                s.Ui = Store.ToJson(ui);
                Write(StateFile, s);
                return PhotoServer.Reply.Json(Store.ToJson(new { rev = s.Rev }));
            }
        }

        // ── 명렬 ──────────────────────────────────────────────

        private static PhotoServer.Reply SetLink(Dictionary<string, object> d)
        {
            string id = SheetId(Str(d, "url"));
            var r = Download(id);
            lock (Gate)
            {
                Write(RosterFile, r);
                var s = Load<Saved>(StateFile);
                s.Link = id; s.Rev++;
                Write(StateFile, s);
            }
            return All();
        }

        /// <summary>붙여넣은 주소에서 시트 번호만 꺼낸다. 구글 시트가 아니면 까닭을 담은 예외.</summary>
        private static string SheetId(string url)
        {
            url = url.Trim();
            if (Regex.IsMatch(url, @"docs\.google\.com/spreadsheets/d/e/")) throw new ToolboxException("'웹에 게시'한 주소예요. 시트 화면에서 [공유] → [링크 복사]로 받은 주소를 넣어 주세요.");
            var m = Regex.Match(url, @"^https://docs\.google\.com/spreadsheets/(?:u/\d+/)?d/([A-Za-z0-9_-]{20,100})(?:[/?#]|$)");
            if (!m.Success) throw new ToolboxException("구글 시트 주소가 아니에요. https://docs.google.com/spreadsheets/ 로 시작하는 주소를 넣어 주세요.");
            return m.Groups[1].Value;
        }

        private static PhotoServer.Reply Refresh()
        {
            string link;
            lock (Gate) link = Load<Saved>(StateFile).Link;
            if (link.Length == 0) return All();
            var r = Download(link);
            lock (Gate) if (Load<Saved>(StateFile).Link == link) Write(RosterFile, r);
            return All();
        }

        /// <summary>시트를 엑셀 파일로 받아 읽는다. 받을 곳은 언제나 docs.google.com이다.</summary>
        private static Roster Download(string id) => Pack(RosterReader.Read(new[] { new KeyValuePair<string, byte[]>("구글 시트", Fetch(id)) }), "sheet");

        private static byte[] Fetch(string id)
        {
            byte[] data;
            try
            {
                using (var res = Http.GetAsync("https://docs.google.com/spreadsheets/d/" + id + "/export?format=xlsx").GetAwaiter().GetResult())
                {
                    int code = (int)res.StatusCode;
                    if (code == 404 || code == 410) throw new ToolboxException("시트를 찾지 못했어요. 주소가 맞는지, 시트가 지워지지 않았는지 확인해 주세요.");
                    if (code == 401 || code == 403) throw new ToolboxException(Closed);
                    if (!res.IsSuccessStatusCode) throw new ToolboxException("구글이 시트를 보내 주지 않았어요. 잠시 뒤에 다시 해 주세요.");
                    data = res.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException) { throw new ToolboxException("인터넷에 연결하지 못해서 시트를 읽지 못했어요."); }
            if (data.Length < 4 || data[0] != 'P' || data[1] != 'K') throw new ToolboxException(Closed);   // 로그인 화면이 왔다
            return data;
        }

        private const string Closed = "이 시트는 로그인한 사람만 볼 수 있어요. 시트에서 [파일 → 다운로드 → Excel]로 받은 다음, 그 엑셀 파일을 넣어 주세요.";

        private static Roster Pack(RosterReader.Result r, string from) => new Roster
        {
            At = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), From = from, Gone = r.Gone, Notes = r.Notes.Take(20).ToList(),
            Pupils = r.Pupils.Select(p => new object[] { p.G, p.C, p.N, p.Name }).ToList()
        };

        /// <summary>엑셀 파일을 넣는다. keep이면 파일에 든 반만 바꾸고 나머지 반은 그대로 둔다.</summary>
        private static PhotoServer.Reply AddFiles(Dictionary<string, object> d)
        {
            var files = new List<KeyValuePair<string, byte[]>>();
            foreach (var f in (d.TryGetValue("files", out var list) ? list as object[] : null) ?? new object[0])
                if (f is Dictionary<string, object> one)
                    try { files.Add(new KeyValuePair<string, byte[]>(FileName(one), Convert.FromBase64String(Str(one, "data")))); }
                    catch (FormatException) { throw new ToolboxException("보낸 파일이 올바르지 않아요."); }
            if (files.Count == 0) throw new ToolboxException("파일을 골라 주세요.");
            var r = Pack(RosterReader.Read(files), "file");
            lock (Gate)
            {
                if (d.TryGetValue("keep", out var keep) && keep is bool yes && yes)
                {
                    string Room(object[] p) => p[0] + "-" + p[1];
                    var fresh = new HashSet<string>(r.Pupils.Select(Room));
                    r.Pupils = Load<Roster>(RosterFile).Pupils.Where(p => !fresh.Contains(Room(p))).Concat(r.Pupils)
                        .OrderBy(p => Convert.ToInt32(p[0])).ThenBy(p => Convert.ToInt32(p[1])).ThenBy(p => Convert.ToInt32(p[2])).ToList();
                }
                Write(RosterFile, r);
                var s = Load<Saved>(StateFile);
                s.Link = ""; s.Rev++;         // 파일을 넣으면 시트는 더 읽지 않는다
                Write(StateFile, s);
            }
            return All();
        }

        /// <summary>자주 쓰는 명단을 만들 엑셀 하나. 읽어서 돌려주기만 하고 저장하지 않는다.</summary>
        private static object OneFile(Dictionary<string, object> d)
        {
            byte[] data;
            string name = FileName(d);
            if (Str(d, "url").Length > 0) { data = Fetch(SheetId(Str(d, "url"))); name = "구글 시트"; }
            else
                try { data = Convert.FromBase64String(Str(d, "data")); }
                catch (FormatException) { throw new ToolboxException("보낸 파일이 올바르지 않아요."); }
            var cells = RosterReader.Cells(name, data);
            var pupils = new List<object[]>();   // 학년·반·번호까지 다 있는 명렬표면 그대로 쓴다
            try { pupils = RosterReader.Read(new[] { new KeyValuePair<string, byte[]>(name, data) }).Pupils.Select(p => new object[] { p.G, p.C, p.N, p.Name }).ToList(); }
            catch (ToolboxException) { }
            return new { cells, pupils };
        }

        private static string FileName(Dictionary<string, object> d) => Path.GetFileName(Regex.Replace(Str(d, "name"), "[\"<>|:*?\\\\/\\x00-\\x1f]", " "));

        private static PhotoServer.Reply Forget()
        {
            lock (Gate)
            {
                foreach (var f in new[] { RosterFile, RosterFile + ".backup" }) if (File.Exists(f)) File.Delete(f);
                var s = Load<Saved>(StateFile);
                s.Link = ""; s.Rev++;
                Write(StateFile, s);
            }
            return All();
        }
    }
}
