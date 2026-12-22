using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SamDoguham
{
    /// <summary>
    /// 폰 리모컨: 폰에서 누르면 이 컴퓨터가 바로 받는다. 우체통(Mailbox)과 잠그는 방식은 출결과 같고, 열쇠는 따로 쓴다.
    /// 출결은 60초마다 우체통을 열어 보지만, 리모컨은 우체통과 연결을 열어 두어(스트리밍) 글이 들어오는 순간 받는다.
    /// 학교 인터넷이 열어 둔 연결을 막으면 2초마다 열어 보는 방식으로 저절로 바꾼다.
    /// 무료 우체통은 동시에 100대까지만 이어지므로, 리모컨을 켠 동안에만 연결한다.
    /// 폰에서 오는 것은 "시작" 같은 신호뿐이다. 학생 번호나 이름은 오가지 않는다.
    /// </summary>
    public class Remote
    {
        /// <summary>폰이 보낸 신호. v: 모양 번호, c: 할 일(hello·pick), i: 신호 번호</summary>
        public class Signal
        {
            public int v { get; set; }
            public string c { get; set; }
            public string i { get; set; }
        }

        private const string KeyName = "remote";
        private const string MetFlag = "remote_met";
        public const string AppUrl = "https://moonjongcheol4.github.io/hangyeol/";

        // 시험할 때만 바꾼다
        internal static string Scheme = "https://";
        internal static int FirstWait = 6000, AgainWait = 2500, QuietWait = 45000, PollEvery = 2000, RetryStream = 5 * 60 * 1000, RetrySoon = 15000;

        private Mailbox _box;
        private CancellationTokenSource _stop;
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly object _gate = new object();

        /// <summary>신호를 받으면 부른다 (화면 스레드가 아니다). 해냈으면 true를 돌려준다.</summary>
        public Func<string, Task<bool>> Run;
        /// <summary>상태가 바뀌면 알려 준다 (화면 스레드가 아니다).</summary>
        public event Action Changed;

        public bool On => _stop != null;
        public string Secret { get; private set; }
        /// <summary>폰이 한 번이라도 이어졌는지. 다음부터는 QR을 다시 찍지 않아도 된다.</summary>
        public bool Met { get; private set; }
        /// <summary>지금 우체통과 이어져 있는지</summary>
        public bool Live { get; private set; }
        /// <summary>true: 들어오는 순간 받기, false: 2초마다 확인</summary>
        public bool Instant { get; private set; }
        public DateTime? LastAt { get; private set; }

        public static string QrText(string secret) => AppUrl + "#HGR1." + secret + "." + Mailbox.Host;

        // ── 켜기·끄기 ──────────────────────────────────────────

        public void TurnOn()
        {
            if (On) return;
            string key = KeyVault.Get(KeyName);
            try { if (key.Length > 0) _box = new Mailbox(key); } catch (Exception) { key = ""; }
            if (key.Length == 0) { key = NewKey(); _box = new Mailbox(key); }
            Secret = key;
            Met = KeyVault.Get(MetFlag) == "1";
            _stop = new CancellationTokenSource();
            var box = _box;
            var token = _stop.Token;
            _ = Task.Run(() => LoopAsync(box, token));
            Tell();
        }

        public void TurnOff()
        {
            var s = _stop;
            _stop = null;
            Live = false;
            s?.Cancel();
            Tell();
        }

        /// <summary>새 열쇠를 만든다. 전에 이은 폰은 모두 끊긴다.</summary>
        public void NewPhone()
        {
            TurnOff();
            NewKey();
            TurnOn();
        }

        private static string NewKey()
        {
            string key = Mailbox.NewSecret();
            KeyVault.Set(KeyName, key);
            KeyVault.Remove(MetFlag);
            return key;
        }

        private void Tell() { try { Changed?.Invoke(); } catch (Exception) { } }

        private void State(CancellationToken stop, bool live, bool instant)
        {
            if (stop.IsCancellationRequested || (Live == live && Instant == instant)) return;
            Live = live;
            Instant = instant;
            Tell();
        }

        // ── 받기 ───────────────────────────────────────────────

        private async Task LoopAsync(Mailbox box, CancellationToken stop)
        {
            // 꺼져 있던 동안 쌓인 신호는 버린다. 켜자마자 옛 신호로 뽑기가 시작되면 안 된다
            int wait = 1000;
            while (!stop.IsCancellationRequested)
                try
                {
                    await box.DeleteAsync(box.ToPc, null).ConfigureAwait(false);
                    await box.DeleteAsync(box.ToPhone, null).ConfigureAwait(false);
                    break;
                }
                catch (Exception)
                {
                    State(stop, false, Instant);
                    if (!await Rest(wait, stop).ConfigureAwait(false)) return;
                    wait = Math.Min(wait * 2, 15000);
                }

            wait = 1000;
            bool could = false;    // 이 인터넷에서 바로 받기가 된 적이 있으면, 끊겼다가도 금방 다시 시도한다
            bool polled = false;   // 2초마다 확인하던 중이면 다시 시도하는 동안 오래 비우지 않는다
            while (!stop.IsCancellationRequested)
            {
                bool opened = false;
                try { opened = await StreamAsync(box, polled ? AgainWait : FirstWait, stop).ConfigureAwait(false); }
                catch (Exception) { /* 끊기면 아래에서 다시 */ }
                if (stop.IsCancellationRequested) return;
                if (opened) { wait = 1000; polled = false; could = true; }
                else
                {
                    // 연결을 열어 둘 수 없는 인터넷이다. 한동안 2초마다 열어 보다가 다시 시도한다
                    bool worked = await PollAsync(box, could ? RetrySoon : RetryStream, stop).ConfigureAwait(false);
                    if (worked) { wait = 1000; polled = true; continue; }
                }
                if (stop.IsCancellationRequested) return;
                if (!opened) State(stop, false, Instant);
                if (!await Rest(wait, stop).ConfigureAwait(false)) return;
                wait = Math.Min(wait * 2, 15000);
            }
        }

        private static async Task<bool> Rest(int ms, CancellationToken stop)
        {
            try { await Task.Delay(ms, stop).ConfigureAwait(false); return true; }
            catch (OperationCanceledException) { return false; }
        }

        private static string Url(string box) => Scheme + Mailbox.Host + "/box/" + box + ".json";

        /// <summary>연결을 열어 두고 듣는다. 처음 소식이 제때 오면 true (그 뒤에 끊겨도).</summary>
        private async Task<bool> StreamAsync(Mailbox box, int patience, CancellationToken stop)
        {
            var uri = new Uri(Url(box.ToPc));
            // 윈도우는 한 서버에 연결을 두 개까지만 연다. 듣는 연결이 하나를 차지하므로 늘려 둔다
            ServicePointManager.FindServicePoint(uri).ConnectionLimit = 8;
            var ask = WebRequest.CreateHttp(uri);
            ask.Accept = "text/event-stream";
            ask.UserAgent = "SamDoguham/1.0";
            ask.AllowAutoRedirect = false;
            ask.ConnectionGroupName = "remote";   // 듣는 연결이 막혀도 보내고 확인하는 연결은 막히지 않게 따로 둔다
            ask.KeepAlive = false;
            void Hang() { try { ask.Abort(); } catch (Exception) { } }   // 끊으면 기다리던 읽기도 바로 끝난다
            bool opened = false;
            using (var watch = new Timer(_ => Hang(), null, patience, Timeout.Infinite))
            using (stop.Register(Hang))
                try
                {
                    using (var res = (HttpWebResponse)await ask.GetResponseAsync().ConfigureAwait(false))
                    {
                        if (res.StatusCode != HttpStatusCode.OK || !(res.ContentType ?? "").StartsWith("text/event-stream")) return false;
                        using (var reader = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                        {
                            string kind = "", line;
                            while (!stop.IsCancellationRequested && (line = await reader.ReadLineAsync().ConfigureAwait(false)) != null)
                            {
                                if (line.StartsWith("event:")) kind = line.Substring(6).Trim();
                                else if (line.StartsWith("data:"))
                                {
                                    watch.Change(QuietWait, Timeout.Infinite);   // 우체통은 30초마다 살아 있다고 알려 준다
                                    if (kind == "cancel" || kind == "auth_revoked") break;
                                    if (!opened) { opened = true; State(stop, true, true); }
                                    if (kind == "put" || kind == "patch") Took(box, line.Substring(5), stop);
                                }
                            }
                            Hang();   // 덜 읽은 채로 닫으면 나머지를 기다리느라 멈출 수 있다
                        }
                    }
                }
                catch (Exception) { /* 끊긴 것. 부른 쪽에서 다시 잇는다 */ }
            return opened;
        }

        /// <summary>{"path":"/","data":{이름:글,…}} 또는 {"path":"/이름","data":글}</summary>
        private void Took(Mailbox box, string json, CancellationToken stop)
        {
            Dictionary<string, object> note;
            try { note = Store.ParseLoose(json) as Dictionary<string, object>; } catch (Exception) { return; }
            if (note == null || !note.TryGetValue("data", out var data) || data == null) return;   // 지운 소식
            string path = note.TryGetValue("path", out var p) ? (p as string ?? "").Trim('/') : "";
            if (data is string one) { if (path.Length > 0) Handle(box, path, box.Unseal(box.ToPc, one), stop); }
            else if (path.Length == 0 && data is Dictionary<string, object> all)
                foreach (var x in all) Handle(box, x.Key, box.Unseal(box.ToPc, x.Value as string), stop);
        }

        /// <summary>2초마다 열어 본다. 한 번이라도 열렸으면 true.</summary>
        private async Task<bool> PollAsync(Mailbox box, int retry, CancellationToken stop)
        {
            bool worked = false;
            int misses = 0;
            var until = DateTime.UtcNow.AddMilliseconds(retry);
            while (!stop.IsCancellationRequested && DateTime.UtcNow < until)
            {
                try
                {
                    var all = await box.ReadAsync(box.ToPc).ConfigureAwait(false);
                    worked = true;
                    misses = 0;
                    State(stop, true, false);
                    foreach (var x in all) Handle(box, x.Key, x.Value, stop);
                }
                catch (Exception)
                {
                    if (!worked || ++misses >= 3) { State(stop, false, false); return false; }
                }
                if (!await Rest(PollEvery, stop).ConfigureAwait(false)) break;
            }
            return worked;
        }

        private void Handle(Mailbox box, string id, string text, CancellationToken stop)
        {
            if (stop.IsCancellationRequested) return;
            lock (_gate)
            {
                if (_seen.Count > 500) _seen.Clear();
                if (!_seen.Add(id)) return;
            }
            _ = HandleAsync(box, id, text, stop);
        }

        private async Task HandleAsync(Mailbox box, string id, string text, CancellationToken stop)
        {
            Signal s = null;
            try { s = text == null ? null : Store.Parse<Signal>(text); } catch (Exception) { }
            // 이름표와 안에 든 번호가 같아야 한다 (남이 옛 글을 다른 이름으로 다시 넣는 것 막기)
            if (s != null && s.v == 1 && s.i == id)
            {
                bool done = false;
                try { done = s.c == "hello" || (Run != null && await Run(s.c).ConfigureAwait(false)); } catch (Exception) { }
                if (stop.IsCancellationRequested) return;
                LastAt = DateTime.Now;
                if (!Met) { Met = true; try { KeyVault.Set(MetFlag, "1"); } catch (Exception) { } }
                Tell();
                try { await box.PutAsync(box.ToPhone, id, new { v = 1, i = id, k = done ? 1 : 0, w = Instant ? 1 : 0 }).ConfigureAwait(false); } catch (Exception) { }
            }
            try { await box.DeleteAsync(box.ToPc, id).ConfigureAwait(false); } catch (Exception) { }
        }
    }

    /// <summary>
    /// 뽑기 창에 신호를 건넨다. 뽑기 창은 파일로 연 화면이라 옆에 있는 remote.js를 자주 읽는다 (자리 바꾸기가 class.js를 읽는 것과 같다).
    /// </summary>
    public static class PickRemote
    {
        public static readonly string FilePath = Path.Combine(Store.Root, "remote.js");
        private const string Title = "뽑기 · 한결";
        private static readonly object Gate = new object();
        private static long _turn;
        private static DateTime _opened;

        /// <summary>on: 리모컨이 켜져 있는지, start: 지금 시작할지</summary>
        public static void Write(bool on, bool start)
        {
            lock (Gate)   // 신호와 상태 바뀜이 겹쳐도 하나씩 쓴다
            {
                long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                if (start) _turn = Math.Max(now, _turn + 1);
                Directory.CreateDirectory(Store.Root);
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, "HGREMOTE(" + Store.ToJson(new { on, turn = _turn }) + ")", new UTF8Encoding(false));
                for (int i = 0; ; i++)
                    try
                    {
                        if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
                        return;
                    }
                    catch (IOException) when (i < 5) { Thread.Sleep(30); }   // 뽑기 창이 마침 읽는 중
            }
        }

        /// <summary>뽑기 창이 떠 있으면 앞으로 가져온다. 없으면 false.</summary>
        private static bool Show()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((w, x) =>
            {
                if (!IsWindowVisible(w)) return true;
                var text = new StringBuilder(200);
                GetWindowText(w, text, text.Capacity);
                if (!text.ToString().StartsWith(Title, StringComparison.Ordinal)) return true;
                found = w;
                return false;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            if (IsIconic(found)) ShowWindow(found, 9);
            SetForegroundWindow(found);
            return true;
        }

        /// <summary>뽑기 창을 앞으로 가져오거나 새로 연다. 창이 뜨는 동안 또 눌러도 두 개를 열지 않는다.</summary>
        public static void ShowOrOpen()
        {
            if (Show() || DateTime.UtcNow - _opened < TimeSpan.FromSeconds(8)) return;
            _opened = DateTime.UtcNow;
            PickPage.Open(PickPage.Pick);
        }

        private delegate bool Each(IntPtr window, IntPtr x);
        [DllImport("user32.dll")] private static extern bool EnumWindows(Each each, IntPtr x);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr w, StringBuilder text, int max);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr w, int how);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr w);
    }
}
