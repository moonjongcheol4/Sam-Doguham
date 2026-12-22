using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace SamDoguham
{
    /// <summary>
    /// 나이스 교육정보 개방 포털(open.neis.go.kr)과 주고받는 일 담당.
    /// 인증키가 없어도 되지만 한 번에 5줄까지만 준다. 인증키를 넣으면 한 번에 100줄씩 받는다.
    /// 인증키는 약관(제7조)상 남에게 주거나 같이 쓸 수 없다 → exe나 GitHub에 키를 넣지 말고 각자 받아 넣는다.
    /// 급식(mealServiceDietInfo)과 학사일정(SchoolSchedule)도 여기서 받는다.
    /// </summary>
    public static class Neis
    {
        public const string KeyPage = "https://open.neis.go.kr/portal/guide/actKeyPage.do";
        private const string Hub = "https://open.neis.go.kr/hub/";
        private const int PageSize = 100;

        /// <summary>지역 이름 → 교육청 코드. 교육청 이름은 바뀌어도 코드는 그대로여서 코드로 찾는다.</summary>
        public static readonly (string Name, string Code)[] Regions =
        {
            ("전국", ""), ("서울", "B10"), ("부산", "C10"), ("대구", "D10"), ("인천", "E10"), ("광주", "F10"), ("대전", "G10"),
            ("울산", "H10"), ("세종", "I10"), ("경기", "J10"), ("강원", "K10"), ("충북", "M10"), ("충남", "N10"),
            ("전북", "P10"), ("전남", "Q10"), ("경북", "R10"), ("경남", "S10"), ("제주", "T10")
        };

        public class SchoolPage
        {
            public int Total;                                  // 조건에 맞는 학교 수 (받은 수보다 많을 수 있음)
            public List<School> Schools = new List<School>();
        }

        private static readonly HttpClient Http = MakeClient();

        private static HttpClient MakeClient()
        {
            var http = new HttpClient(new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, UseCookies = false
            }) { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SamDoguham/1.0");
            return http;
        }

        /// <summary>학교 이름(일부만 적어도 됨)으로 찾는다. key가 비어 있으면 인증키 없이 찾는다.</summary>
        public static async Task<SchoolPage> FindSchoolsAsync(string name, string officeCode, string key)
        {
            string url = Hub + "schoolInfo?Type=json&pIndex=1&pSize=" + PageSize + "&SCHUL_NM=" + Uri.EscapeDataString(name);
            if (!string.IsNullOrEmpty(officeCode)) url += "&ATPT_OFCDC_SC_CODE=" + Uri.EscapeDataString(officeCode);
            if (!string.IsNullOrEmpty(key)) url += "&KEY=" + Uri.EscapeDataString(key);

            using (var res = await Http.GetAsync(url))
            {
                if (!res.IsSuccessStatusCode) throw new ToolboxException("나이스 서버에서 응답을 받지 못했어요. 잠시 뒤 다시 해 주세요.");
                return ReadSchools(Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync()));
            }
        }

        /// <summary>인증키가 통하는지 학교 하나를 찾아 확인한다. 안 통하면 예외.</summary>
        public static Task CheckKeyAsync(string key) => FindSchoolsAsync("거원중학교", "B10", key);

        public class Meal
        {
            public DateTime Date;
            public string Kind = "";                           // 조식, 중식, 석식
            public List<string> Dishes = new List<string>();   // 알레르기 번호는 뺀 이름
            public string Calories = "";
        }

        public class SchoolEvent
        {
            public DateTime Date;
            public string Name = "";
            public bool Holiday;                               // 진짜 공휴일 (빨강)
            public bool Rest;                                  // 방학·재량휴업일 같은 쉬는 날 (연한 색)
        }

        public static async Task<List<Meal>> MealsAsync(School school, DateTime from, DateTime to, string key) =>
            ReadMeals(await RowsAsync("mealServiceDietInfo", school, "MLSV_FROM_YMD", "MLSV_TO_YMD", from, to, key));

        public static async Task<List<SchoolEvent>> ScheduleAsync(School school, DateTime from, DateTime to, string key) =>
            ReadSchedule(await RowsAsync("SchoolSchedule", school, "AA_FROM_YMD", "AA_TO_YMD", from, to, key));

        /// <summary>기간의 줄을 끝까지 받는다. 인증키가 없으면 5줄만 와서 쓸모가 없으므로 키가 있어야 한다.</summary>
        private static async Task<List<IDictionary<string, object>>> RowsAsync(string service, School school, string fromName, string toName, DateTime from, DateTime to, string key)
        {
            if (school == null || !school.IsValid()) throw new ToolboxException("[설정]에서 우리 학교를 먼저 골라 주세요.");
            if (string.IsNullOrEmpty(key)) throw new ToolboxException("[설정]에서 나이스 인증키를 먼저 넣어 주세요.");
            var all = new List<IDictionary<string, object>>();
            for (int index = 1; index <= 10; index++)
            {
                string url = Hub + service + "?Type=json&pIndex=" + index + "&pSize=" + PageSize
                    + "&ATPT_OFCDC_SC_CODE=" + Uri.EscapeDataString(school.OfficeCode) + "&SD_SCHUL_CODE=" + Uri.EscapeDataString(school.Code)
                    + "&" + fromName + "=" + from.ToString("yyyyMMdd", Invariant) + "&" + toName + "=" + to.ToString("yyyyMMdd", Invariant)
                    + "&KEY=" + Uri.EscapeDataString(key);
                using (var res = await Http.GetAsync(url).ConfigureAwait(false))
                {
                    if (!res.IsSuccessStatusCode) throw new ToolboxException("나이스 서버에서 응답을 받지 못했어요. 잠시 뒤 다시 해 주세요.");
                    var rows = ReadRows(Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false)), service, out int total);
                    all.AddRange(rows);
                    if (rows.Count == 0 || all.Count >= total) break;
                }
            }
            return all;
        }

        private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;

        /// <summary>답에서 줄만 꺼낸다. "자료 없음"은 빈 목록, 나머지 잘못은 예외.</summary>
        internal static List<IDictionary<string, object>> ReadRows(string text, string service, out int total)
        {
            total = 0;
            var root = Root(text);
            var rows = new List<IDictionary<string, object>>();
            if (IsEmptyResult(root)) return rows;
            foreach (var part in Maps(root, service))
            {
                foreach (var h in Maps(part, "head"))
                    if (h.TryGetValue("list_total_count", out var n)) total = Convert.ToInt32(n);
                rows.AddRange(Maps(part, "row"));
            }
            return rows;
        }

        internal static List<Meal> ReadMeals(IEnumerable<IDictionary<string, object>> rows)
        {
            var list = new List<Meal>();
            foreach (var row in rows)
            {
                if (!Day(Str(row, "MLSV_YMD"), out var date)) continue;
                var meal = new Meal { Date = date, Kind = Str(row, "MMEAL_SC_NM"), Calories = Str(row, "CAL_INFO") };
                foreach (var raw in System.Text.RegularExpressions.Regex.Split(Str(row, "DDISH_NM"), "<br\\s*/?>"))
                {
                    string dish = CleanDish(raw);
                    if (dish.Length > 0) meal.Dishes.Add(dish);
                }
                list.Add(meal);
            }
            return list.OrderBy(m => m.Date).ToList();
        }

        /// <summary>"돼지고기김치찌개 (5.9.10.13.)" → "돼지고기김치찌개"</summary>
        internal static string CleanDish(string raw)
        {
            string s = System.Text.RegularExpressions.Regex.Replace(raw ?? "", @"\(\s*(\d{1,2}\s*\.\s*)*\d{0,2}\s*\)", "");   // 괄호 속 번호
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(\s*\d{1,2}\.)+\s*$", "");                                      // 괄호 없는 번호
            return WebUtility.HtmlDecode(s).Trim().TrimEnd('*', '.', ' ');
        }

        internal static List<SchoolEvent> ReadSchedule(IEnumerable<IDictionary<string, object>> rows)
        {
            var list = new List<SchoolEvent>();
            foreach (var row in rows)
            {
                if (!Day(Str(row, "AA_YMD"), out var date)) continue;
                string name = Str(row, "EVENT_NM"), off = Str(row, "SBTR_DD_SC_NM");
                if (name.Length == 0 || name == "토요휴업일") continue;   // 토요일마다 붙어서 달력만 어지럽다
                if (!list.Any(x => x.Date == date && x.Name == name))
                    list.Add(new SchoolEvent { Date = date, Name = name, Holiday = off == "공휴일" && !name.Contains("방학"), Rest = off == "휴업일" || name.Contains("방학") });
            }
            return list.OrderBy(x => x.Date).ToList();
        }

        private static bool Day(string ymd, out DateTime date) =>
            DateTime.TryParseExact(ymd, "yyyyMMdd", Invariant, System.Globalization.DateTimeStyles.None, out date);

        private static IDictionary<string, object> Root(string text)
        {
            IDictionary<string, object> root;
            try { root = Store.ParseLoose(text) as IDictionary<string, object>; }
            catch (Exception) { root = null; }
            if (root == null) throw new ToolboxException("나이스에서 받은 내용을 읽지 못했어요. 학교 인터넷에서 막혔을 수 있어요.");
            return root;
        }

        /// <summary>RESULT만 온 답: 자료 없음이면 true, 잘못이면 예외.</summary>
        private static bool IsEmptyResult(IDictionary<string, object> root)
        {
            if (!root.TryGetValue("RESULT", out var r) || !(r is IDictionary<string, object> result)) return false;
            string code = Str(result, "CODE");
            if (code == "INFO-200") return true;
            if (code == "ERROR-290" || code == "INFO-300" || code == "INFO-100") throw new ToolboxException("나이스 인증키가 올바르지 않아요. 빠진 글자가 없는지 확인해 주세요.");
            if (code == "ERROR-337") throw new ToolboxException("오늘 나이스에서 찾을 수 있는 횟수를 다 썼어요. 내일 다시 해 주세요.");
            throw new ToolboxException("나이스에서 이렇게 알려 왔어요.\n" + Str(result, "MESSAGE") + " (" + code + ")");
        }

        internal static SchoolPage ReadSchools(string text)
        {
            var root = Root(text);
            if (IsEmptyResult(root)) return new SchoolPage();   // 결과가 없거나 잘못된 요청이면 RESULT만 온다

            var page = new SchoolPage();
            foreach (var part in Maps(root, "schoolInfo"))
            {
                foreach (var h in Maps(part, "head"))
                    if (h.TryGetValue("list_total_count", out var n)) page.Total = Convert.ToInt32(n);
                foreach (var row in Maps(part, "row"))
                {
                    var s = new School
                    {
                        OfficeCode = Str(row, "ATPT_OFCDC_SC_CODE"), Code = Str(row, "SD_SCHUL_CODE"),
                        Name = Str(row, "SCHUL_NM"), Kind = Str(row, "SCHUL_KND_SC_NM"),
                        Region = Str(row, "LCTN_SC_NM"), Address = Str(row, "ORG_RDNMA")
                    };
                    if (s.IsValid()) page.Schools.Add(s);
                }
            }
            page.Total = Math.Max(page.Total, page.Schools.Count);
            return page;
        }

        private static IEnumerable<IDictionary<string, object>> Maps(IDictionary<string, object> d, string key) =>
            (d.TryGetValue(key, out var v) ? v as IEnumerable : null)?.OfType<IDictionary<string, object>>()
            ?? Enumerable.Empty<IDictionary<string, object>>();

        private static string Str(IDictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v != null ? Convert.ToString(v).Trim() : "";
    }
}
