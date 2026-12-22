using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SamDoguham
{
    /// <summary>달력에 보이는 일정 하나</summary>
    public class CalEvent
    {
        public DateTime Start;
        public DateTime End;          // 끝 (하루 종일이면 마지막 날의 다음 날 0시)
        public bool AllDay;
        public string Title = "";
        public bool School;           // true: 나이스 학사일정, false: 구글 캘린더
        public bool Holiday;          // 진짜 공휴일
        public bool Rest;             // 방학·재량휴업일
        public string Id;             // 바로 연동으로 읽은 것만 (고치고 지울 때 쓴다)
        public string Memo = "";
        public bool Repeats;

        public bool On(DateTime day) => Start.Date <= day && (End > day || Start.Date == day);
    }

    /// <summary>구글 캘린더 '비공개 주소'(iCal)를 읽고, 일정 추가 주소와 내보내기 파일을 만든다. 화면과 상관없는 계산만.</summary>
    public static class CalendarData
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static bool IsSecretAddress(string url) =>
            Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps
            && u.Host == "calendar.google.com" && u.AbsolutePath.StartsWith("/calendar/ical/") && u.AbsolutePath.EndsWith(".ics");

        private class Raw
        {
            public string Uid = "", Title = "", Rule = "", Status = "";
            public DateTime Start, End;
            public bool AllDay, HasStart, HasEnd;
            public DateTime? Instance;                      // 반복 일정 중 하나만 고친 것
            public List<DateTime> Skip = new List<DateTime>();
        }

        /// <summary>from 이상 to 미만에 걸치는 일정. 반복 일정은 날짜마다 펼친다.</summary>
        public static List<CalEvent> Read(string ics, DateTime from, DateTime to)
        {
            if (ics == null || ics.IndexOf("BEGIN:VCALENDAR", StringComparison.Ordinal) < 0)
                throw new ToolboxException("구글 캘린더에서 받은 내용을 읽지 못했어요. 비공개 주소를 다시 확인해 주세요.");

            var lines = new List<string>();
            foreach (var l in ics.Replace("\r\n", "\n").Split('\n'))
                if (l.Length > 0 && (l[0] == ' ' || l[0] == '\t') && lines.Count > 0) lines[lines.Count - 1] += l.Substring(1);
                else lines.Add(l);

            var all = new List<Raw>();
            Raw now = null;
            int inner = 0;   // 일정 안의 알림(VALARM) 칸은 건너뛴다
            foreach (var line in lines)
            {
                if (line == "BEGIN:VEVENT") { now = new Raw(); inner = 0; continue; }
                if (now == null) continue;
                if (line == "END:VEVENT") { if (now.HasStart) all.Add(now); now = null; continue; }
                if (line.StartsWith("BEGIN:")) { inner++; continue; }
                if (line.StartsWith("END:")) { inner--; continue; }
                if (inner > 0) continue;
                int colon = ValueAt(line);
                if (colon < 0) continue;
                string head = line.Substring(0, colon), value = line.Substring(colon + 1);
                int semi = head.IndexOf(';');
                string name = semi < 0 ? head : head.Substring(0, semi), par = semi < 0 ? "" : head.Substring(semi + 1);
                switch (name)
                {
                    case "UID": now.Uid = value; break;
                    case "SUMMARY": now.Title = Unescape(value); break;
                    case "STATUS": now.Status = value; break;
                    case "RRULE": now.Rule = value; break;
                    case "DTSTART": now.HasStart = Time(value, par, out now.Start, out now.AllDay); break;
                    case "DTEND": now.HasEnd = Time(value, par, out now.End, out _); break;
                    case "RECURRENCE-ID": if (Time(value, par, out var at, out _)) now.Instance = at; break;
                    case "EXDATE":
                        foreach (var v in value.Split(','))
                            if (Time(v, par, out var x, out _)) now.Skip.Add(x);
                        break;
                }
            }

            var changed = new HashSet<string>(all.Where(r => r.Instance != null).Select(r => r.Uid + "|" + r.Instance.Value.Ticks));
            var list = new List<CalEvent>();
            foreach (var r in all)
            {
                if (r.Status == "CANCELLED") continue;
                TimeSpan length = r.HasEnd && r.End > r.Start ? r.End - r.Start : r.AllDay ? TimeSpan.FromDays(1) : TimeSpan.Zero;
                IEnumerable<DateTime> starts = r.Rule.Length > 0 && r.Instance == null ? Repeat(r.Start, r.Rule, to) : new[] { r.Start };
                foreach (var s in starts)
                {
                    if (r.Instance == null && (r.Skip.Contains(s) || changed.Contains(r.Uid + "|" + s.Ticks))) continue;
                    var e = new CalEvent { Start = s, End = s + length, AllDay = r.AllDay, Title = r.Title.Length > 0 ? r.Title : "(제목 없음)" };
                    if (e.Start < to && (e.End > from || e.Start >= from)) list.Add(e);
                }
            }
            return list.OrderBy(e => e.Start).ToList();
        }

        private static int ValueAt(string line)
        {
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
                if (line[i] == '"') quoted = !quoted;
                else if (line[i] == ':' && !quoted) return i;
            return -1;
        }

        private static string Unescape(string s)
        {
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
                if (s[i] == '\\' && i + 1 < s.Length) { char c = s[++i]; b.Append(c == 'n' || c == 'N' ? ' ' : c); }
                else b.Append(s[i]);
            return b.ToString().Trim();
        }

        private static bool Time(string v, string par, out DateTime t, out bool allDay)
        {
            allDay = v.Length == 8;
            if (allDay) return DateTime.TryParseExact(v, "yyyyMMdd", Inv, DateTimeStyles.None, out t);
            bool utc = v.EndsWith("Z");
            if (!DateTime.TryParseExact(v.TrimEnd('Z'), "yyyyMMdd'T'HHmmss", Inv, DateTimeStyles.None, out t)) return false;
            if (utc) t = DateTime.SpecifyKind(t, DateTimeKind.Utc).ToLocalTime();
            t = DateTime.SpecifyKind(t, DateTimeKind.Unspecified);
            return true;
        }

        /// <summary>RRULE 펼치기: 매일·매주·매월·매년, 간격·횟수·마지막 날·요일.</summary>
        private static IEnumerable<DateTime> Repeat(DateTime start, string rule, DateTime to)
        {
            var p = rule.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
            p.TryGetValue("FREQ", out var freq);
            int every = p.TryGetValue("INTERVAL", out var iv) && int.TryParse(iv, out var n) && n > 0 ? n : 1;
            int count = p.TryGetValue("COUNT", out var c) && int.TryParse(c, out var m) ? m : int.MaxValue;
            DateTime until = DateTime.MaxValue;
            if (p.TryGetValue("UNTIL", out var u) && Time(u, "", out var ut, out var dayOnly)) until = dayOnly ? ut.AddDays(1).AddTicks(-1) : ut;
            var by = p.TryGetValue("BYDAY", out var bd) ? bd.Split(',') : new string[0];
            var monthDays = p.TryGetValue("BYMONTHDAY", out var md) ? md.Split(',').Select(x => int.TryParse(x, out var d) ? d : 0).Where(d => d != 0).ToArray() : new int[0];
            string[] names = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };

            int made = 0;
            for (int step = 0; step < 20000; step++)
            {
                var found = new List<DateTime>();
                DateTime head;   // 이번 차례의 첫날
                if (freq == "DAILY")
                {
                    head = start.AddDays(step * every);
                    if (by.Length == 0 || by.Contains(names[(int)head.DayOfWeek])) found.Add(head);
                }
                else if (freq == "WEEKLY")
                {
                    int first = p.TryGetValue("WKST", out var w) ? Math.Max(0, Array.IndexOf(names, w)) : 1;
                    head = start.AddDays(-(((int)start.DayOfWeek - first + 7) % 7) + step * every * 7);
                    for (int d = 0; d < 7; d++)
                    {
                        var day = head.AddDays(d);
                        if (by.Length == 0 ? day.DayOfWeek == start.DayOfWeek : by.Contains(names[(int)day.DayOfWeek])) found.Add(day);
                    }
                }
                else if (freq == "MONTHLY" || freq == "YEARLY")
                {
                    var month = new DateTime(start.Year, start.Month, 1).AddMonths(step * every * (freq == "YEARLY" ? 12 : 1));
                    head = month;
                    int days = DateTime.DaysInMonth(month.Year, month.Month);
                    if (by.Length > 0)
                        foreach (var item in by)
                        {
                            if (item.Length < 2) continue;
                            int day = Array.IndexOf(names, item.Substring(item.Length - 2));
                            var same = Enumerable.Range(1, days).Where(d => (int)new DateTime(month.Year, month.Month, d).DayOfWeek == day).ToList();
                            int.TryParse(item.Substring(0, item.Length - 2), out int nth);   // 2MO = 둘째 월요일, -1FR = 마지막 금요일
                            foreach (var d in nth == 0 ? same : same.Skip(nth > 0 ? nth - 1 : same.Count + nth).Take(1))
                                found.Add(month.AddDays(d - 1) + start.TimeOfDay);
                        }
                    else
                        foreach (var want in monthDays.Length > 0 ? monthDays : new[] { start.Day })
                        {
                            int d = want > 0 ? want : days + want + 1;
                            if (d >= 1 && d <= days) found.Add(month.AddDays(d - 1) + start.TimeOfDay);
                        }
                    found.Sort();
                }
                else { yield return start; yield break; }

                if (head >= to) yield break;
                foreach (var day in found)
                {
                    if (day < start) continue;
                    if (day > until || made >= count || day >= to) yield break;
                    made++;
                    yield return day;
                }
            }
        }

        /// <summary>내용이 채워진 구글 캘린더 '일정 만들기' 화면 주소. [저장]은 사용자가 누른다.</summary>
        public static string AddUrl(string title, DateTime start, DateTime end, bool allDay, string memo)
        {
            string dates = allDay
                ? start.ToString("yyyyMMdd", Inv) + "/" + end.Date.AddDays(1).ToString("yyyyMMdd", Inv)
                : start.ToString("yyyyMMdd'T'HHmm'00'", Inv) + "/" + end.ToString("yyyyMMdd'T'HHmm'00'", Inv);
            string url = "https://calendar.google.com/calendar/render?action=TEMPLATE&text=" + Uri.EscapeDataString(title) + "&dates=" + dates;
            if (!allDay) url += "&ctz=Asia/Seoul";
            if (!string.IsNullOrWhiteSpace(memo)) url += "&details=" + Uri.EscapeDataString(memo.Trim());
            return url;
        }

        /// <summary>학사일정을 캘린더 파일(.ics)로. 같은 일정은 같은 번호(UID)를 갖는다.</summary>
        public static string Export(IEnumerable<Neis.SchoolEvent> events, string schoolCode)
        {
            var b = new StringBuilder("BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Hangyeol//School Schedule//KO\r\n");
            foreach (var e in events)
            {
                uint h = 2166136261;
                foreach (char c in e.Name) h = unchecked((h ^ c) * 16777619);
                b.Append("BEGIN:VEVENT\r\nUID:").Append(schoolCode).Append('-').Append(e.Date.ToString("yyyyMMdd", Inv)).Append('-').Append(h.ToString("x8")).Append("@hangyeol\r\n")
                 .Append("DTSTAMP:").Append(e.Date.ToString("yyyyMMdd", Inv)).Append("T000000Z\r\n")
                 .Append("DTSTART;VALUE=DATE:").Append(e.Date.ToString("yyyyMMdd", Inv)).Append("\r\n")
                 .Append("DTEND;VALUE=DATE:").Append(e.Date.AddDays(1).ToString("yyyyMMdd", Inv)).Append("\r\n");
                Fold(b, "SUMMARY:" + e.Name.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n"));
                b.Append("END:VEVENT\r\n");
            }
            return b.Append("END:VCALENDAR\r\n").ToString();
        }

        /// <summary>한 줄은 75바이트까지 (넘으면 다음 줄에 빈칸을 두고 잇는다).</summary>
        private static void Fold(StringBuilder b, string line)
        {
            int bytes = 0;
            foreach (char c in line)
            {
                int size = Encoding.UTF8.GetByteCount(new[] { c });
                if (bytes + size > 72 && !char.IsLowSurrogate(c)) { b.Append("\r\n "); bytes = 1; }
                b.Append(c);
                bytes += size;
            }
            b.Append("\r\n");
        }
    }
}
