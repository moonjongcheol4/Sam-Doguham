using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 일정 알림. 학사일정 탭을 보지 않아도 뒤에서 오늘 일정을 읽어 두고
    ///  - 그날 한결을 처음 켜면 오늘 일정을 한 번에 모아서
    ///  - 시각이 있는 일정은 시작하기 몇 분 전에 한 번 알려 준다.
    /// 제목이 !로 시작하면 가운데에 크게 띄운다. 교실 화면에 비추는 중이면 모아 뒀다가 끝나면 보여 준다.
    /// </summary>
    public class AlarmWatch : IDisposable
    {
        public class Item
        {
            public string Title, Key;
            public DateTime Start, End;
            public bool AllDay, School, Big;
            public DateTime At;      // 띄울 때
        }

        private class Done
        {
            public string Day { get; set; } = "";
            public bool Morning { get; set; }
            public List<string> Keys { get; set; } = new List<string>();   // 이미 알린 일정 (제목은 남기지 않고 지문만)
        }

        private static readonly TimeSpan ReadEvery = TimeSpan.FromMinutes(5), SchoolRetry = TimeSpan.FromMinutes(30);
        private readonly UserSettings _settings;
        private readonly Timer _timer = new Timer { Interval = 10000 };
        private readonly List<Item> _wait = new List<Item>();    // 때가 됐는데 아직 못 보여 준 것
        private readonly string _file;
        private Done _done;
        private List<CalEvent> _mine = new List<CalEvent>(), _school = new List<CalEvent>();
        private DateTime _day = DateTime.MinValue, _readAt = DateTime.MinValue, _schoolTry = DateTime.MinValue, _lastTick = DateTime.MinValue;
        private bool _reading, _schoolRead, _mineRead, _gone;

        /// <summary>모아 보기(아침)와 알림을 화면에 띄운다.</summary>
        internal Action<List<Item>> ShowMorning, ShowItems;

        // 시험에서는 시계와 일정을 가짜로 넣는다
        internal Func<DateTime> Now = () => DateTime.Now;
        internal Func<bool> Watched = Presenting.Now, Here = Presenting.SomeoneHere;
        internal Func<DateTime, Task<List<CalEvent>>> LoadMine, LoadSchool;

        public AlarmWatch(UserSettings settings, string file = null)
        {
            _settings = settings;
            _file = file ?? Path.Combine(Store.Root, "alarm.json");
            _done = Load();
            LoadMine = async day =>
            {
                if (GoogleLink.Linked) return await GoogleLink.ListAsync(day, day.AddDays(1));
                string ics = await CalendarPage.FetchGoogleAsync();
                return ics == null ? new List<CalEvent>() : CalendarData.Read(ics, day, day.AddDays(1));
            };
            LoadSchool = async day =>
            {
                if (_settings.School == null || KeyVault.Get(KeyVault.Neis).Length == 0) return new List<CalEvent>();
                return (await Neis.ScheduleAsync(_settings.School, day, day, KeyVault.Get(KeyVault.Neis)))
                    .Select(e => new CalEvent { Start = e.Date, End = e.Date.AddDays(1), AllDay = true, Title = e.Name, School = true, Holiday = e.Holiday }).ToList();
            };
            _timer.Tick += async (s, e) => await TickAsync();
        }

        public void Start() { _timer.Start(); _ = TickAsync(); }

        /// <summary>학교·구글 연결·알림 설정을 바꾼 뒤: 바로 다시 읽는다.</summary>
        public void Reread() { _readAt = _schoolTry = DateTime.MinValue; _schoolRead = false; if (_timer.Enabled) _ = TickAsync(); }

        internal async Task TickAsync()
        {
            if (_gone) return;
            var now = Now();
            if (!_settings.AlarmOn) { _wait.Clear(); return; }
            if (now.Date != _day)
            {
                _day = now.Date; _mine.Clear(); _school.Clear(); _mineRead = _schoolRead = false; _readAt = _schoolTry = DateTime.MinValue;
                if (_done.Day != Text(_day)) _done = new Done { Day = Text(_day) };
            }
            // 덮어 뒀던 노트북을 열었으면 그사이 바뀐 일정을 먼저 읽는다
            if (now - _lastTick > TimeSpan.FromMinutes(2)) _readAt = DateTime.MinValue;
            _lastTick = now;
            if (!_reading && now - _readAt >= ReadEvery) await ReadAsync(now);
            if (!_gone) Check(Now());
        }

        private async Task ReadAsync(DateTime now)
        {
            _reading = true;
            _readAt = now;
            var day = now.Date;
            try
            {
                try { var mine = await LoadMine(day); if (day == _day) { _mine = mine; _mineRead = true; } }
                catch (Exception) { }   // 인터넷이 끊겼으면 앞에 읽은 일정을 그대로 쓰고 5분 뒤에 다시 읽는다
                if (!_schoolRead && now - _schoolTry >= SchoolRetry)
                {
                    _schoolTry = now;
                    try { var school = await LoadSchool(day); if (day == _day) { _school = school; _schoolRead = true; } }
                    catch (Exception) { }
                }
            }
            finally { _reading = false; }
        }

        internal void Check(DateTime now)
        {
            if (now.Date != _day) return;
            int before = Math.Max(1, _settings.AlarmBefore);
            bool changed = false;
            foreach (var e in _mine.Where(x => !x.AllDay && x.Start.Date == _day))
            {
                string key = Mark(e.Start.ToString("yyyyMMddHHmm") + e.Title);
                if (_done.Keys.Contains(key) || now < e.Start.AddMinutes(-before)) continue;
                _done.Keys.Add(key);
                changed = true;
                if (now < e.Start.AddMinutes(1)) _wait.Add(Make(e, key, now));   // 이미 시작한 뒤에 켰으면 아침 모아 보기에만 나온다
            }
            if (changed) Save();
            _wait.RemoveAll(i => now > i.Start.AddHours(2));

            // 밤새 켜 둔 컴퓨터는 아침에 누가 만질 때 보여 준다
            bool morning = _settings.AlarmMorning && !_done.Morning && (_mineRead || _schoolRead) && now.Hour >= 6 && Here();
            if (!morning && !_wait.Any(i => i.At <= now)) return;
            if (_settings.AlarmQuiet && Watched()) return;

            if (morning)
            {
                _done.Morning = true;
                Save();
                var today = _school.Where(x => !x.Title.Replace(" ", "").Contains("토요휴업")).Concat(_mine.Where(x => x.On(_day) && (x.AllDay || x.End > now)))
                    .Select(x => Make(x, "", now)).OrderByDescending(i => i.School).ThenByDescending(i => i.AllDay).ThenBy(i => i.Start)
                    .GroupBy(i => i.Title + i.AllDay + (i.AllDay ? "" : i.Start.ToString("HHmm"))).Select(g => g.First()).ToList();   // 구글에도 넣어 둔 학사일정은 한 번만
                if (now.Hour < 17 && today.Count > 0) ShowMorning?.Invoke(today);
            }
            var due = _wait.Where(i => i.At <= now).OrderBy(i => i.Start).ToList();
            _wait.RemoveAll(due.Contains);
            if (due.Count > 0) ShowItems?.Invoke(due);
        }

        /// <summary>[10분 뒤 다시]</summary>
        public void Later(Item i, int minutes = 10) { i.At = Now().AddMinutes(minutes); if (!_wait.Contains(i)) _wait.Add(i); }

        private static Item Make(CalEvent e, string key, DateTime at)
        {
            string t = (e.Title ?? "").Trim();
            bool big = !e.School && (t.StartsWith("!") || t.StartsWith("！"));
            if (big) t = t.TrimStart('!', '！', ' ');
            return new Item { Title = t.Length == 0 ? "(제목 없음)" : t, Key = key, Start = e.Start, End = e.End, AllDay = e.AllDay, School = e.School, Big = big, At = at };
        }

        private static string Text(DateTime d) => d.ToString("yyyy-MM-dd");

        private static string Mark(string text)
        {
            using (var h = SHA256.Create()) return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(text)), 0, 9);
        }

        private Done Load()
        {
            try { if (File.Exists(_file) && Store.Parse<Done>(File.ReadAllText(_file, Encoding.UTF8)) is Done d && d.Keys != null) return d; }
            catch (Exception) { }
            return new Done();
        }

        private void Save()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(_file)); File.WriteAllText(_file, Store.ToJson(_done), new UTF8Encoding(false)); }
            catch (Exception) { }   // 못 적어도 알림은 뜬다. 한결을 다시 켜면 한 번 더 뜰 뿐이다
        }

        public void Dispose() { _gone = true; _timer.Dispose(); }
    }

    /// <summary>지금 화면을 다른 사람과 같이 보고 있는지: 같은 화면을 TV에 복제했거나, 발표·영상을 전체 화면으로 보는 중</summary>
    internal static class Presenting
    {
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] byte[] path, ref uint modes, [Out] byte[] mode, IntPtr topology);

        [StructLayout(LayoutKind.Sequential)] private struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput info);

        /// <summary>1분 안에 마우스나 키보드를 만졌는지</summary>
        public static bool SomeoneHere()
        {
            try
            {
                var i = new LastInput { Size = 8 };
                return !GetLastInputInfo(ref i) || unchecked((uint)Environment.TickCount - i.Time) < 60000;
            }
            catch (Exception) { return true; }
        }

        private const uint OnlyActive = 2;
        private const int PathSize = 72, ModeSize = 64;   // DISPLAYCONFIG_PATH_INFO, DISPLAYCONFIG_MODE_INFO

        public static bool Now()
        {
            try { if (SHQueryUserNotificationState(out int s) == 0 && s >= 2 && s <= 4) return true; }   // 전체 화면 앱, 전체 화면 3D, 발표 모드
            catch (Exception) { }
            try { return Mirrored(); }
            catch (Exception) { return false; }
        }

        /// <summary>화면 두 개가 같은 그림을 보여 주면(복제) 앞 12바이트(그래픽 카드 + 화면 번호)가 같다. 확장이면 다르다.</summary>
        private static bool Mirrored()
        {
            if (GetDisplayConfigBufferSizes(OnlyActive, out uint paths, out uint modes) != 0 || paths < 2) return false;
            byte[] p = new byte[paths * PathSize], m = new byte[modes * ModeSize];
            if (QueryDisplayConfig(OnlyActive, ref paths, p, ref modes, m, IntPtr.Zero) != 0) return false;
            var seen = new HashSet<string>();
            for (int i = 0; i < paths; i++) if (!seen.Add(Convert.ToBase64String(p, i * PathSize, 12))) return true;
            return false;
        }
    }
}
