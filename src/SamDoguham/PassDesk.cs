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
    /// 확인증(급식 우선 확인증, 외출증·조퇴증 등). 화면은 tools-html/pass.html이고 PhotoServer가 127.0.0.1에서만 보여 준다.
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

        /// <summary>빠른 학생 검색이 쓰는 전교생 (번호 순). 아직 명렬을 안 넣었으면 빈 목록.</summary>
        public static List<RosterReader.Pupil> Pupils()
        {
            lock (Gate)
                return Load<Roster>(RosterFile).Pupils.Where(p => p != null && p.Length >= 4)
                    .Select(p => new RosterReader.Pupil { G = Convert.ToInt32(p[0]), C = Convert.ToInt32(p[1]), N = Convert.ToInt32(p[2]), Name = p[3] as string ?? "" }).ToList();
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
            lock (Gate)
            {
                var s = Load<Saved>(StateFile); var r = Load<Roster>(RosterFile); var font = AppFont.Chosen();
                return PhotoServer.Reply.Json("{\"rev\":" + s.Rev + ",\"link\":" + Store.ToJson(s.Link.Length > 0) + ",\"ui\":" + s.Ui
                    + ",\"roster\":" + Store.ToJson(r) + ",\"font\":" + Store.ToJson(new[] { font.Regular, font.Bold }) + "}");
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
            string url = Str(d, "url").Trim();
            if (Regex.IsMatch(url, @"docs\.google\.com/spreadsheets/d/e/")) throw new ToolboxException("'웹에 게시'한 주소예요. 시트 화면에서 [공유] → [링크 복사]로 받은 주소를 넣어 주세요.");
            var m = Regex.Match(url, @"^https://docs\.google\.com/spreadsheets/(?:u/\d+/)?d/([A-Za-z0-9_-]{20,100})(?:[/?#]|$)");
            if (!m.Success) throw new ToolboxException("구글 시트 주소가 아니에요. https://docs.google.com/spreadsheets/ 로 시작하는 주소를 넣어 주세요.");
            var r = Download(m.Groups[1].Value);
            lock (Gate)
            {
                Write(RosterFile, r);
                var s = Load<Saved>(StateFile);
                s.Link = m.Groups[1].Value; s.Rev++;
                Write(StateFile, s);
            }
            return All();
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
        private static Roster Download(string id)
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
            return Pack(RosterReader.Read(new[] { new KeyValuePair<string, byte[]>("구글 시트", data) }), "sheet");
        }

        private const string Closed = "이 시트는 로그인한 사람만 볼 수 있어요. 시트를 엑셀 파일로 내려받아 [엑셀 넣기]로 넣어 주세요.";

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
        private static List<string[][]> OneFile(Dictionary<string, object> d)
        {
            byte[] data;
            try { data = Convert.FromBase64String(Str(d, "data")); }
            catch (FormatException) { throw new ToolboxException("보낸 파일이 올바르지 않아요."); }
            return RosterReader.Cells(FileName(d), data);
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
