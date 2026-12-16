using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SamDoguham
{
    /// <summary>폰에서 온 출결 하나. 학생 이름과 사유는 폰에만 있고 여기에는 번호만 온다.</summary>
    public class Attend
    {
        public string Id { get; set; }
        public string Day { get; set; }      // "2026-12-16"
        public int No { get; set; }
        public string Kind { get; set; }     // late, early, skip, abs
        public string At { get; set; } = "";
        public string Periods { get; set; } = "";
        public string Class { get; set; } = "";
        public bool Done { get; set; }       // 나이스에 넣었는지
        public long Stamp { get; set; }      // 마지막으로 바뀐 때 (폰과 컴퓨터 중 나중 것이 이긴다)

        public string KindName() => Kind == "late" ? "지각" : Kind == "early" ? "조퇴" : Kind == "skip" ? "결과" : "결석";

        public string Words()
        {
            string s = (Class.Length > 0 ? Class + " " : "") + No + "번 " + KindName();
            return Periods.Length > 0 ? s + " " + Periods + "교시" : s;
        }

        /// <summary>"오전 8:52", 지난 날이면 "12월 15일 오전 8:52"</summary>
        public string When(string today)
        {
            string clock = "", day = "";
            if (DateTime.TryParseExact(At, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t))
                clock = (t.Hour < 12 ? "오전 " : "오후 ") + ((t.Hour + 11) % 12 + 1) + ":" + t.Minute.ToString("00");
            if (Day != today && DateTime.TryParseExact(Day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                day = d.Month + "월 " + d.Day + "일";
            return (day + " " + clock).Trim();
        }
    }

    /// <summary>폰 출결 모음과 우체통 심부름. attendance.json에 저장하고, 열쇠는 keys.json에 윈도우 암호로 잠가 둔다.</summary>
    public class AttendBook
    {
        /// <summary>attendance.json의 모양</summary>
        public class Saved
        {
            public List<Attend> Items { get; set; } = new List<Attend>();
            public Dictionary<string, long> Waiting { get; set; } = new Dictionary<string, long>();   // 폰에 알려 줄 것 (기록 id → 바뀐 때)
            public long PhoneRev { get; set; }   // 폰에 들어 있는 명렬이 어느 때 것인지 (ClassBook.Rev, 모르면 0)
            public bool Met { get; set; }   // 폰이 QR을 찍어 한 번이라도 인사했는지
        }

        /// <summary>우체통 글의 모양 (link.js·daily.js와 같다)</summary>
        private class Note
        {
            public int v { get; set; }
            public int h { get; set; }
            public long r { get; set; }
            public string i { get; set; }
            public long u { get; set; }
            public int x { get; set; }
            public string d { get; set; }
            public int n { get; set; }
            public string t { get; set; }
            public string at { get; set; }
            public List<int> p { get; set; }
            public string c { get; set; }
            public int k { get; set; }
        }

        private const string KeyName = "attend";
        public static readonly string FilePath = Path.Combine(Store.Root, "attendance.json");

        private Saved _data;
        private Mailbox _box;
        private string _secret;
        private bool _busy, _again;

        /// <summary>출결이나 이어진 상태가 바뀌면 알려 준다.</summary>
        public event Action Changed;

        public static bool Ready => Mailbox.Host.Length > 0;
        public bool On => _box != null;
        public bool Met => On && _data.Met;
        public string Secret => _secret;
        public long PhoneRev => _data.PhoneRev;

        public static AttendBook Load()
        {
            var b = new AttendBook { _data = Read() };
            string key = Ready ? KeyVault.Get(KeyName) : "";
            if (key.Length > 0) try { b._box = new Mailbox(key); b._secret = key; } catch (Exception) { }
            return b;
        }

        private static Saved Read()
        {
            try
            {
                var s = File.Exists(FilePath) ? Store.Parse<Saved>(File.ReadAllText(FilePath, Encoding.UTF8)) : null;
                if (s == null) return new Saved();
                s.Items = (s.Items ?? new List<Attend>()).Where(x => !string.IsNullOrEmpty(x?.Id) && !string.IsNullOrEmpty(x.Day)).ToList();
                foreach (var x in s.Items) { x.At = x.At ?? ""; x.Periods = x.Periods ?? ""; x.Class = x.Class ?? ""; }
                s.Waiting = s.Waiting ?? new Dictionary<string, long>();
                return s;
            }
            catch (Exception) { return new Saved(); }
        }

        private bool Save() { try { Store.WriteJson(FilePath, _data); return true; } catch (Exception) { return false; } }

        private static string Today => DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        // ── 보여 줄 것 ─────────────────────────────────────────

        /// <summary>오늘 것 전부와, 지난 날 것 중 아직 나이스에 안 넣은 것. 안 넣은 것이 위, 오래된 것부터.</summary>
        public List<Attend> Shown()
        {
            string today = Today;
            return _data.Items.Where(x => x.Day == today || (!x.Done && string.CompareOrdinal(x.Day, today) < 0))
                .OrderBy(x => x.Done).ThenBy(x => x.Day, StringComparer.Ordinal).ThenBy(x => x.Class, StringComparer.Ordinal).ThenBy(x => x.No).ThenBy(x => x.At, StringComparer.Ordinal).ToList();
        }

        public string Title()
        {
            string today = Today;
            int now = _data.Items.Count(x => x.Day == today && !x.Done), late = _data.Items.Count(x => !x.Done && string.CompareOrdinal(x.Day, today) < 0);
            string s = now > 0 ? $"오늘 출결 {now}건" : _data.Items.Any(x => x.Day == today) ? "오늘 출결 다 넣음" : "오늘 출결 없음";
            return late > 0 ? s + $" · 밀린 것 {late}건" : s;
        }

        public void Toggle(Attend a)
        {
            a.Done = !a.Done;
            a.Stamp = Math.Max(Now, a.Stamp + 1);
            _data.Waiting[a.Id] = a.Stamp;
            Save();
            Changed?.Invoke();
            _ = SyncAsync();
        }

        // ── 잇기·끊기 ──────────────────────────────────────────

        /// <summary>새 열쇠를 만든다. 전에 잇던 폰은 더 이상 이어지지 않는다.</summary>
        public void StartLink()
        {
            string key = Mailbox.NewSecret();
            KeyVault.Set(KeyName, key);
            if (_box != null) _ = GoodbyeAsync(_box);
            _secret = key;
            _box = new Mailbox(key);
            _data.Met = false;
            _data.PhoneRev = 0;
            _data.Waiting.Clear();
            Save();
            Changed?.Invoke();
        }

        public async Task UnlinkAsync()
        {
            var old = _box;
            _box = null;
            _secret = null;
            KeyVault.Remove(KeyName);
            _data = new Saved();
            Save();
            Changed?.Invoke();
            if (old != null) await GoodbyeAsync(old);
        }

        /// <summary>예전 통을 비우고, 그 폰이 끊긴 것을 알도록 쪽지를 하나 남긴다.</summary>
        private static async Task GoodbyeAsync(Mailbox old)
        {
            try
            {
                await old.DeleteAsync(old.ToPc, null);
                await old.DeleteAsync(old.ToPhone, null);
                await old.PutAsync(old.ToPhone, "goodbye", new { v = 1, b = 1 });
            }
            catch (Exception) { /* 못 비워도 잠긴 글이라 읽을 수 없다 */ }
        }

        // ── 우체통 다녀오기 ────────────────────────────────────

        /// <summary>폰에 알릴 것을 넣고, 폰이 넣어 둔 것을 꺼낸다. 인터넷이 안 되면 조용히 다음에 다시 한다.</summary>
        public async Task<bool> SyncAsync()
        {
            var box = _box;
            if (box == null) return false;
            if (_busy) { _again = true; return false; }
            _busy = true;
            _again = false;
            try
            {
                while (_data.Waiting.Count > 0 && box == _box)
                {
                    var w = _data.Waiting.First();
                    var a = _data.Items.Find(x => x.Id == w.Key);
                    if (a != null) await box.PutAsync(box.ToPhone, a.Id + "_" + w.Value, new { v = 1, i = a.Id, u = w.Value, k = a.Done ? 1 : 0 });
                    if (box != _box) return false;
                    if (_data.Waiting.TryGetValue(w.Key, out long u) && u == w.Value) { _data.Waiting.Remove(w.Key); Save(); }
                }
                var all = await box.ReadAsync(box.ToPc);
                if (box != _box) return false;
                if (all.Count == 0) return true;
                bool hit = false;
                foreach (var n in all.Values.Select(ParseNote).Where(n => n != null).OrderBy(n => n.u)) hit |= Take(n);
                string old = DateTime.Now.AddDays(-14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                _data.Items.RemoveAll(x => x.Done && string.CompareOrdinal(x.Day, old) < 0);
                // 저장한 다음에 지운다. 저장을 못 했으면 우체통에 남겨 두고 다음에 다시 꺼낸다
                if (!Save()) return false;
                if (hit) Changed?.Invoke();
                foreach (var id in all.Keys) { if (box != _box) return false; await box.DeleteAsync(box.ToPc, id); }
                return true;
            }
            catch (Exception) { return false; }
            finally
            {
                _busy = false;
                if (_again) { _again = false; _ = SyncAsync(); }   // 다녀오는 사이에 누른 것
            }
        }

        private static Note ParseNote(string text)
        {
            try { return text == null ? null : Store.Parse<Note>(text); } catch (Exception) { return null; }
        }

        private bool Take(Note n)
        {
            if (n.v != 1) return false;
            if (n.h == 1) { bool news = !_data.Met || _data.PhoneRev != n.r; _data.Met = true; _data.PhoneRev = n.r; return news; }
            if (string.IsNullOrEmpty(n.i)) return false;
            var a = _data.Items.Find(x => x.Id == n.i);
            if (a != null && n.u <= a.Stamp) return false;
            if (n.x == 1) { if (a != null) _data.Items.Remove(a); return a != null; }
            if (!DateTime.TryParseExact(n.d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) return false;
            if (a == null) _data.Items.Add(a = new Attend { Id = n.i });
            a.Day = n.d; a.No = n.n; a.Kind = n.t; a.At = n.at ?? "";
            a.Periods = string.Join("·", n.p ?? new List<int>());
            a.Class = (n.c ?? "").Length > 20 ? n.c.Substring(0, 20) : n.c ?? "";
            a.Done = n.k == 1; a.Stamp = n.u;
            return true;
        }
    }
}
