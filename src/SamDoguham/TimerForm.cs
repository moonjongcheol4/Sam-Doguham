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
    /// 교실 뒤에서도 보이도록 숫자를 창 크기에 맞춰 크게 그리고, 남은 만큼 바탕색이 줄어든다.
    /// </summary>
    public class TimerForm : Form
    {
        private enum Step { Ready, Running, Paused, Done }

        private const int MaxMinutes = 99;
        private const double CloseAfter = 6;   // 다 된 뒤 창이 닫힐 때까지(초)
        private static readonly int[] Quick = { 1, 3, 5, 10, 15, 20 };
        private static int _minutes = 5;       // 지난번에 고른 시간 (한결을 끄기 전까지 기억)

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

        private double Total => _minutes * 60;
        private double Remain => Math.Max(0, Total - _watch.Elapsed.TotalSeconds);

        // ── 움직임 ─────────────────────────────────────────────

        private void SetMinutes(int m) { _minutes = Math.Max(1, Math.Min(MaxMinutes, m)); Invalidate(); }

        private void Go()
        {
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
                case Keys.Up: if (_step == Step.Ready) SetMinutes(_minutes + 1); return true;
                case Keys.Down: if (_step == Step.Ready) SetMinutes(_minutes - 1); return true;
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
                Big(g, "끝!", new RectangleF(0, 0, w, h * .92f), flash ? Last : Color.White);
                return;
            }

            bool ready = _step == Step.Ready;
            double left = ready ? Total : Remain;
            bool last = !ready && left <= 10, soon = last || !ready && left <= Math.Min(60, Total / 4);
            Color fill = last ? Last : soon ? Soon : Calm;
            if (soon) g.Clear(last ? Theme.Hex("#FFB9A8") : Theme.Hex("#FFECA6"));   // 얼마 안 남으면 창 전체 색이 바뀐다
            if (!ready)
                using (var b = new SolidBrush(fill)) g.FillRectangle(b, 0, 0, (float)(w * left / Total), h);   // 남은 만큼만 색칠

            float row = Math.Max(LogicalToDeviceUnits(42), h * .13f), gap = row * .25f, edge = row * .5f, y = h - edge - row;
            if (ready)
            {
                float one = (w - edge * 2 - gap * (Quick.Length - 1)) / Quick.Length;
                for (int i = 0; i < Quick.Length; i++)
                {
                    int m = Quick[i];
                    Press(g, new RectangleF(edge + i * (one + gap), edge, one, row), m + "분", false, () => SetMinutes(m), m == _minutes);
                }
                float side = row * 1.25f, mid = edge + row + (y - edge - row) / 2;
                Press(g, new RectangleF(edge, mid - side / 2, side, side), "−", false, () => SetMinutes(_minutes - 1));
                Press(g, new RectangleF(w - edge - side, mid - side / 2, side, side), "+", false, () => SetMinutes(_minutes + 1));
                Big(g, Clock(left), new RectangleF(edge + side + gap, edge + row, w - 2 * (edge + side + gap), y - edge - row), Ink);
                Press(g, new RectangleF(edge, y, w - edge * 2, row), "시작", true, Go);
                return;
            }

            var digits = new RectangleF(edge, edge / 2, w - edge * 2, y - edge);
            Big(g, Clock(left), digits, Ink);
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

        /// <summary>칸에 꽉 차게 글자를 그린다</summary>
        private static void Big(Graphics g, string text, RectangleF r, Color color)
        {
            using (var probe = Theme.Title(100))
            using (var flat = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
            {
                // 숫자가 바뀔 때마다 크기가 흔들리지 않게 숫자는 모두 0으로 놓고 잰다
                string model = System.Text.RegularExpressions.Regex.Replace(text, "[0-9]", "0");
                var size = g.MeasureString(model, probe, PointF.Empty, flat);
                float scale = Math.Min(r.Width * .94f / size.Width, r.Height / (size.Height * .82f));
                using (var f = Theme.Title(Math.Max(8, 100 * scale)))
                using (var b = new SolidBrush(color))
                {
                    g.TextRenderingHint = Theme.TextHint;
                    g.DrawString(text, f, b, r, flat);
                }
            }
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
