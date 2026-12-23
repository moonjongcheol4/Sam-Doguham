using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 수업 타이머. 누르면 떠서 시간을 재고, 다 되면 알려 준 다음 스스로 닫힌다.
    /// 교실 뒤에서도 보이도록 숫자를 창 크기에 맞춰 크게 그리고, 바탕색이 왼쪽부터 사라진다.
    /// 분이나 초를 눌러 고른 뒤 숫자를 바로 쳐서 시간을 정할 수 있다.
    /// </summary>
    public class TimerForm : Form
    {
        private enum Step { Ready, Running, Paused, Done }

        private const int Most = 99 * 60 + 59;
        private const double CloseAfter = 6;   // 다 된 뒤 창이 닫힐 때까지(초)
        private static readonly int[] Quick = { 30, 60, 180, 300, 600, 900, 1200 };
        private static int _total = 300;       // 지난번에 고른 시간(초). 한결을 끄기 전까지 기억
        private bool _onSeconds;               // 지금 고치는 쪽: 분이면 false, 초면 true
        private int _typed;                    // 고른 뒤에 친 숫자 개수 (처음 치면 있던 숫자를 지운다)

        private static readonly Color Ink = Theme.Hex("#1A1B24"), Plain = Theme.Hex("#EEF0F6");
        private static readonly Color Calm = Theme.Hex("#8FCBFF"), Soon = Theme.Hex("#FFC400"), Last = Theme.Hex("#F0421F");

        private readonly Stopwatch _watch = new Stopwatch();
        private readonly Stopwatch _done = new Stopwatch();
        private readonly Timer _tick = new Timer { Interval = 50 };
        private readonly List<Spot> _spots = new List<Spot>();   // 지금 화면에 그려진 단추들
        private Step _step = Step.Ready;
        private SoundPlayer _sound;
        private int _beeped;
        private Spot _hover;

        private class Spot { public RectangleF Box; public string Text; public bool Main, On; public Action Click; }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            Awake.Keep(this, ref m);   // 설정·안내 창이 떠 있어도 누르고 옮길 수 있게
        }

        public TimerForm()
        {
            Text = "타이머";
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            DoubleBuffered = true;
            ResizeRedraw = true;
            KeyPreview = true;
            MinimizeBox = false;
            BackColor = Color.White;
            ClientSize = new Size(LogicalToDeviceUnits(620), LogicalToDeviceUnits(400));
            MinimumSize = new Size(LogicalToDeviceUnits(400), LogicalToDeviceUnits(300));
            _tick.Tick += (s, e) => OnTick();
        }

        private double Total => _total;
        private double Remain => Math.Max(0, Total - _watch.Elapsed.TotalSeconds);

        // ── 움직임 ─────────────────────────────────────────────

        private void SetTotal(int seconds) { _total = Math.Max(0, Math.Min(Most, seconds)); Invalidate(); }

        private void Pick(bool seconds) { _onSeconds = seconds; _typed = 0; Invalidate(); }

        /// <summary>고른 쪽(분·초)을 늘리거나 줄인다. 단추는 초를 10초씩, 화살표 키는 1초씩.</summary>
        private void Nudge(int way, int step) { _typed = 0; SetTotal(_total + way * (_onSeconds ? step : 60)); }

        /// <summary>숫자 키: 고른 쪽에 바로 쓴다. 분을 두 자리 다 쓰면 초로 넘어간다.</summary>
        private void TypeDigit(int d)
        {
            int min = _total / 60, sec = _total % 60, now = _typed == 0 ? 0 : _onSeconds ? sec : min, v = now * 10 + d;
            if (v > (_onSeconds ? 59 : 99)) v = d;
            SetTotal(_onSeconds ? min * 60 + v : v * 60 + sec);
            if (++_typed < 2) return;
            if (_onSeconds) _typed = 0; else Pick(true);
        }

        private void Go()
        {
            if (_total == 0) { System.Media.SystemSounds.Beep.Play(); return; }
            _typed = 0;
            _step = Step.Running;
            _watch.Start();
            _tick.Start();
            KeepScreenOn(true);
            Invalidate();
        }

        private void Pause()
        {
            _step = Step.Paused;
            _watch.Stop();
            _tick.Stop();
            KeepScreenOn(false);
            Invalidate();
        }

        private void Reset()
        {
            Pause();
            _watch.Reset();
            _beeped = 0;
            _step = Step.Ready;
        }

        private void OnTick()
        {
            if (_step == Step.Running)
            {
                int left = (int)Math.Ceiling(Remain);
                if (left > 0 && left <= 5 && left != _beeped) { _beeped = left; Play(new[] { 660 }, 90); }
                if (left == 0)
                {
                    _step = Step.Done;
                    _watch.Stop();
                    _done.Restart();
                    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                    Play(new[] { 880, 0, 880, 0, 880, 1175, 1175, 0, 0, 880, 0, 880, 0, 880, 1175, 1175 }, 170);
                }
            }
            else if (_done.Elapsed.TotalSeconds >= CloseAfter) { Close(); return; }
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            switch (key)
            {
                case Keys.Escape: Close(); return true;
                case Keys.Space:
                case Keys.Enter:
                    if (_step == Step.Done) Close(); else if (_step == Step.Running) Pause(); else Go();
                    return true;
            }
            if (_step == Step.Ready)
            {
                if (key >= Keys.D0 && key <= Keys.D9) { TypeDigit(key - Keys.D0); return true; }
                if (key >= Keys.NumPad0 && key <= Keys.NumPad9) { TypeDigit(key - Keys.NumPad0); return true; }
                switch (key)
                {
                    case Keys.Up: Nudge(1, 1); return true;
                    case Keys.Down: Nudge(-1, 1); return true;
                    case Keys.Left: Pick(false); return true;
                    case Keys.Right: Pick(true); return true;
                    case Keys.Tab: case Keys.Tab | Keys.Shift: Pick(!_onSeconds); return true;
                    case Keys.Back: case Keys.Delete: SetTotal(_onSeconds ? _total / 60 * 60 : _total % 60); _typed = 0; return true;
                }
            }
            return base.ProcessCmdKey(ref msg, key);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var now = _spots.Find(x => x.Box.Contains(e.Location));
            Cursor = now == null ? Cursors.Default : Cursors.Hand;
            if (now?.Text != _hover?.Text) { _hover = now; Invalidate(); }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_step == Step.Ready && e.Delta != 0) Nudge(Math.Sign(e.Delta), 1);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (_step == Step.Done) { Close(); return; }
            _spots.Find(x => x.Box.Contains(e.Location))?.Click();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { _tick.Dispose(); _sound?.Dispose(); KeepScreenOn(false); }
            base.Dispose(disposing);
        }

        // ── 그리기 ─────────────────────────────────────────────

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _spots.Clear();
            float w = ClientSize.Width, h = ClientSize.Height;

            if (_step == Step.Done)
            {
                bool flash = _done.ElapsedMilliseconds / 350 % 2 == 1 && _done.Elapsed.TotalSeconds < 3;
                g.Clear(flash ? Color.White : Last);
                var all = new RectangleF(0, 0, w, h);
                all.Inflate(-w * .12f, -h * .14f);
                BigDigits.Draw(g, "끝!", all, flash ? Last : Color.White);
                return;
            }

            bool ready = _step == Step.Ready;
            double left = ready ? Total : Remain;
            bool last = !ready && left <= 10, soon = last || !ready && left <= Math.Min(60, Total / 4);
            Color fill = last ? Last : soon ? Soon : Calm;
            if (soon) g.Clear(last ? Theme.Hex("#FFB9A8") : Theme.Hex("#FFECA6"));   // 얼마 안 남으면 창 전체 색이 바뀐다
            if (!ready)
                using (var b = new SolidBrush(fill)) g.FillRectangle(b, (float)(w * (1 - left / Total)), 0, w, h);   // 왼쪽부터 사라진다

            float row = Math.Max(LogicalToDeviceUnits(42), h * .13f), gap = row * .25f, edge = row * .5f, y = h - edge - row;
            if (ready)
            {
                float one = (w - edge * 2 - gap * (Quick.Length - 1)) / Quick.Length;
                for (int i = 0; i < Quick.Length; i++)
                {
                    int q = Quick[i];
                    Press(g, new RectangleF(edge + i * (one + gap), edge, one, row), q < 60 ? q + "초" : q / 60 + "분", false, () => { _typed = 0; SetTotal(q); }, q == _total);
                }
                float side = row * 1.25f, mid = edge + row + (y - edge - row) / 2;
                Press(g, new RectangleF(edge, mid - side / 2, side, side), "−", false, () => Nudge(-1, 10));
                Press(g, new RectangleF(w - edge - side, mid - side / 2, side, side), "+", false, () => Nudge(1, 10));
                float note = row * .55f;
                var room = new RectangleF(edge + side + gap, edge + row * 1.3f, w - 2 * (edge + side + gap), y - edge - row * 1.45f - note);
                string clock = $"{_total / 60}:{_total % 60:00}";
                var parts = BigDigits.Measure(clock, room, .16f);
                RectangleF minutes = parts[0], seconds = RectangleF.Union(parts[parts.Length - 2], parts[parts.Length - 1]);
                for (int i = 1; i < parts.Length - 3; i++) minutes = RectangleF.Union(minutes, parts[i]);
                foreach (var (part, isSec) in new[] { (minutes, false), (seconds, true) })
                {
                    var area = part;
                    area.Inflate(row * .12f, row * .16f);
                    bool mine = isSec == _onSeconds, over = _hover?.Text == (isSec ? "초 고르기" : "분 고르기");
                    if (mine || over)
                        using (var path = Theme.Rounded(area, row * .25f))
                        using (var b = new SolidBrush(mine ? Theme.Hex("#CFE7FF") : Plain)) g.FillPath(b, path);
                    _spots.Add(new Spot { Box = area, Text = isSec ? "초 고르기" : "분 고르기", Click = () => Pick(isSec) });
                }
                BigDigits.Draw(g, clock, room, Ink, .16f);
                Theme.DrawText(g, _onSeconds ? "초를 고르는 중 · 숫자를 바로 쳐도 돼요" : "분을 고르는 중 · 숫자를 바로 쳐도 돼요", Theme.Current, note * .62f * 72f / g.DpiY, false, new RectangleF(edge, y - note - gap * .4f, w - edge * 2, note), Theme.Hex("#5C6072"), StringAlignment.Center);
                Press(g, new RectangleF(edge, y, w - edge * 2, row), "시작", true, Go);
                return;
            }

            var digits = new RectangleF(edge, edge / 2, w - edge * 2, y - edge);
            BigDigits.Draw(g, Clock(left), digits, Ink);
            float half = Math.Min(row * 4, (w - edge * 2 - gap) / 2), x = w / 2 - half - gap / 2;
            bool on = _step == Step.Running;
            Press(g, new RectangleF(x, y, half, row), on ? "잠깐 멈춤" : "이어서", !on, on ? (Action)Pause : Go);
            Press(g, new RectangleF(x + half + gap, y, half, row), "처음으로", false, Reset);
        }

        private static string Clock(double seconds)
        {
            int s = (int)Math.Ceiling(seconds);
            return $"{s / 60}:{s % 60:00}";
        }

        private void Press(Graphics g, RectangleF r, string text, bool main, Action click, bool on = false)
        {
            _spots.Add(new Spot { Box = r, Text = text, Main = main, On = on, Click = click });
            bool hot = _hover?.Text == text;
            Color back = main || on ? Ink : hot ? Theme.Hex("#DDE1EC") : Plain;
            if (main && hot) back = Theme.Hex("#3A3C4C");
            using (var path = Theme.Rounded(r, Math.Min(r.Height * .24f, LogicalToDeviceUnits(14))))
            using (var b = new SolidBrush(back)) g.FillPath(b, path);
            float size = r.Height * .40f * 72f / g.DpiY;
            Theme.DrawText(g, text, Theme.Current, size, true, r, main || on ? Color.White : Ink, StringAlignment.Center);
        }

        // ── 소리·화면 ──────────────────────────────────────────

        /// <summary>음(Hz)을 차례로 낸다. 0은 쉼. 소리 장치가 없으면 조용히 넘어간다.</summary>
        private void Play(int[] notes, int each)
        {
            try
            {
                _sound?.Stop();
                _sound?.Dispose();
                _sound = new SoundPlayer(Wave(notes, each));
                _sound.Play();
            }
            catch (Exception) { }
        }

        private static MemoryStream Wave(int[] notes, int each)
        {
            const int rate = 22050;
            int one = rate * each / 1000, bytes = one * notes.Length * 2;
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(0x46464952); w.Write(36 + bytes); w.Write(0x45564157);                         // RIFF … WAVE
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1);                // fmt : 16비트 한 채널
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(bytes);                                                   // data
            foreach (int hz in notes)
                for (int i = 0; i < one; i++)
                {
                    double t = (double)i / rate, fade = Math.Min(1, Math.Min(i, one - i) / (rate * .008));   // 앞뒤를 줄여 '틱' 소리를 없앤다
                    double v = hz == 0 ? 0 : Math.Sin(2 * Math.PI * hz * t) + .35 * Math.Sin(4 * Math.PI * hz * t);
                    w.Write((short)(v * fade * 17000));
                }
            w.Flush();
            ms.Position = 0;
            return ms;
        }

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);

        /// <summary>시간을 재는 동안 화면이 꺼지지 않게 한다</summary>
        private static void KeepScreenOn(bool on)
        {
            try { SetThreadExecutionState(on ? 0x80000003 : 0x80000000); }
            catch (Exception) { }
        }
    }
}
