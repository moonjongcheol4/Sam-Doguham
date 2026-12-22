using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace SamDoguham
{
    /// <summary>
    /// 바로 연동: 선생님 구글 계정에 올린 앱스 스크립트(웹 앱)에 부탁해서 일정을 읽고 쓴다.
    /// 주소와 비밀 번호는 인증키처럼 이 컴퓨터에만 암호화해서 둔다.
    /// </summary>
    public static class GoogleLink
    {
        private const string UrlId = "gcal_script", TokenId = "gcal_token";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Url => KeyVault.Get(UrlId);
        public static bool Linked => Url.Length > 0;

        public static bool IsAddress(string url) =>
            Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
            && u.Host == "script.google.com" && u.AbsolutePath.Contains("/macros/") && u.AbsolutePath.EndsWith("/exec");

        /// <summary>비밀 번호를 넣은 스크립트 코드. 비밀 번호는 처음 한 번 만들어 계속 쓴다.</summary>
        public static string Script()
        {
            string token = KeyVault.Get(TokenId);
            if (token.Length == 0)
            {
                var bytes = new byte[24];
                using (var r = RandomNumberGenerator.Create()) r.GetBytes(bytes);
                token = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
                KeyVault.Set(TokenId, token);
            }
            using (var s = typeof(GoogleLink).Assembly.GetManifestResourceStream("SamDoguham.google-link.gs"))
            using (var r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd().Replace("__TOKEN__", token);
        }

        /// <summary>다른 컴퓨터(데스크탑 등)에 붙여 넣는 한 줄: 웹 앱 주소#비밀 번호</summary>
        public static string PairCode() => Url + "#" + KeyVault.Get(TokenId);

        internal const string NeedCode = "다른 컴퓨터에서 만든 주소 같아요. 주소 말고 연결 코드를 넣어 주세요.\n먼저 연결한 컴퓨터의 학사일정에서 [연결 바꾸기] → [다른 컴퓨터 연결]을 누르면 복사할 수 있어요.";

        private class WrongTokenException : ToolboxException { public WrongTokenException(string m) : base(m) { } }

        /// <summary>웹 앱 주소 또는 연결 코드. 통하는지 확인한 뒤에만 저장한다.</summary>
        public static async Task ConnectAsync(string code)
        {
            Split(code, out var url, out var token);
            // 주소만 넣었는데 이 컴퓨터에서 코드를 복사한 적이 없으면, 다른 컴퓨터에서 만든 주소다
            if (token == null && KeyVault.Get(TokenId).Length == 0) throw new ToolboxException(NeedCode);
            try { await CallAsync(url, new Dictionary<string, object> { { "action", "ping" } }, token); }
            catch (WrongTokenException) when (token == null) { throw new ToolboxException("주소만으로는 이어지지 않았어요. 다른 컴퓨터에서 만들었다면 연결 코드를 넣어 주세요.\n이 컴퓨터에서 만들었다면 [코드 복사]로 다시 붙여 넣고 '새 버전'으로 배포해 주세요."); }
            if (token != null) KeyVault.Set(TokenId, token);
            KeyVault.Set(UrlId, url);
        }

        public static void Split(string code, out string url, out string token)
        {
            code = (code ?? "").Trim();
            int at = code.IndexOf('#');
            url = at < 0 ? code : code.Substring(0, at);
            token = at < 0 || at == code.Length - 1 ? null : code.Substring(at + 1);
        }

        public static void Disconnect() => KeyVault.Remove(UrlId);

        public static async Task<List<CalEvent>> ListAsync(DateTime from, DateTime to)
        {
            var answer = await CallAsync(Url, new Dictionary<string, object> { { "action", "list" }, { "from", Date(from) }, { "to", Date(to) } });
            var list = new List<CalEvent>();
            foreach (Dictionary<string, object> x in (System.Collections.IEnumerable)answer["events"])
            {
                bool all = (bool)x["allDay"];
                string title = x["title"] as string;
                list.Add(new CalEvent
                {
                    Id = x["id"] as string,
                    Title = string.IsNullOrWhiteSpace(title) ? "(제목 없음)" : title,
                    Memo = x["memo"] as string ?? "",
                    Repeats = (bool)x["repeat"],
                    AllDay = all,
                    Start = Moment((string)x["start"], all),
                    End = Moment((string)x["end"], all),
                });
            }
            return list;
        }

        public static Task AddAsync(EventData d) => CallAsync(Url, Fill("add", d));

        public static Task ChangeAsync(string id, EventData d)
        {
            var q = Fill("change", d);
            q["id"] = id;
            return CallAsync(Url, q);
        }

        public static Task RemoveAsync(string id) => CallAsync(Url, new Dictionary<string, object> { { "action", "remove" }, { "id", id } });

        /// <summary>학사일정을 '학사일정 (한결)' 캘린더에 넣는다. 돌려주는 값: (새로 넣은 수, 이미 있던 수)</summary>
        public static async Task<Tuple<int, int>> SchoolAsync(IEnumerable<Neis.SchoolEvent> events)
        {
            var list = events.Select(e => new Dictionary<string, object> { { "date", Date(e.Date) }, { "title", e.Name } }).ToList();
            var a = await CallAsync(Url, new Dictionary<string, object> { { "action", "school" }, { "events", list } });
            return Tuple.Create(Convert.ToInt32(a["added"]), Convert.ToInt32(a["skipped"]));
        }

        private static Dictionary<string, object> Fill(string action, EventData d)
        {
            var q = new Dictionary<string, object> { { "action", action }, { "title", d.Title }, { "memo", d.Memo }, { "allDay", d.AllDay } };
            if (d.AllDay) q["date"] = Date(d.Start);
            else
            {
                q["start"] = new DateTimeOffset(DateTime.SpecifyKind(d.Start, DateTimeKind.Local)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", Inv);
                q["end"] = new DateTimeOffset(DateTime.SpecifyKind(d.End, DateTimeKind.Local)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", Inv);
            }
            return q;
        }

        private static string Date(DateTime d) => d.ToString("yyyy-MM-dd", Inv);

        private static DateTime Moment(string s, bool allDay) =>
            allDay ? DateTime.ParseExact(s, "yyyy-MM-dd", Inv)
                   : DateTime.SpecifyKind(DateTimeOffset.Parse(s, Inv).LocalDateTime, DateTimeKind.Unspecified);

        // ── 주고받기 ───────────────────────────────────────────

        // 앱스 스크립트는 다른 주소로 넘겨서(302) 답을 주므로, 저절로 따라가게 둔다
        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, UseCookies = false
        }) { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 20 * 1024 * 1024 };

        // 화면 시험에서는 가짜 구글로 보낸다
        internal static Func<string, string, Task<string>> Post = async (url, json) =>
        {
            using (var body = new StringContent(json, Encoding.UTF8, "application/json"))
            using (var res = await Http.PostAsync(url, body))
                return Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync());
        };

        private static async Task<Dictionary<string, object>> CallAsync(string url, Dictionary<string, object> q, string token = null)
        {
            if (!IsAddress(url)) throw new ToolboxException("앱스 스크립트 웹 앱 주소가 아니에요.");
            q["token"] = token ?? KeyVault.Get(TokenId);
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string text = await Post(url, json.Serialize(q));
            Dictionary<string, object> a = null;
            try { a = json.DeserializeObject(text) as Dictionary<string, object>; }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            if (a == null || !a.ContainsKey("ok"))
                throw new ToolboxException("구글에서 답을 받지 못했어요. 배포할 때 '액세스 권한이 있는 사용자'를 '모든 사용자'로 했는지 확인해 주세요.");
            if (a["ok"] is bool ok && ok) return a;
            string why = a.ContainsKey("error") ? a["error"] as string : "";
            if (why == "token") throw new WrongTokenException("비밀 번호가 달라요. [코드 복사]로 다시 붙여 넣고 '새 버전'으로 배포해 주세요.");
            throw new ToolboxException(
                why == "gone" ? "구글 캘린더에서 이미 지워진 일정이에요."
                : why == "repeat" ? "반복 일정은 구글 캘린더에서 고쳐 주세요."
                : "구글에서 문제가 생겼어요: " + why);
        }
    }

    /// <summary>일정 창에서 적은 내용</summary>
    public class EventData
    {
        public string Title = "", Memo = "";
        public bool AllDay = true;
        public DateTime Start, End;   // 하루 종일이면 둘 다 그 날
    }
}
