using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 일정 알림 창. 보통은 오른쪽 아래에 작게, 중요한 일정(!)은 가운데에 크게 뜬다.
    /// 적던 곳의 커서를 뺏지 않는다. 작은 창은 때가 지나면 저절로 닫히고, 큰 창은 [확인]을 눌러야 닫힌다.
    /// </summary>
    public class AlarmForm : Form
    {
        private static readonly CultureInfo Ko = new CultureInfo("ko-KR");
        private readonly bool _big;
        private readonly Panel _text;
        private readonly FlowLayoutPanel _foot;
        private readonly Timer _clock = new Timer { Interval = 15000 };
        private readonly List<AlarmWatch.Item> _items = new List<AlarmWatch.Item>();
        private bool _morning;
        private DateTime _until;
        internal Action<AlarmWatch.Item> Later;
        internal Action OpenCalendar;
        internal Func<DateTime> Now = () => DateTime.Now;

        public AlarmForm(bool big)
        {
            _big = big;
            Text = "일정 알림";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            BackColor = Theme.Surface;
            Font = Theme.Body(big ? 12 : 10);
            Width = Px(big ? 520 : 340);
            Padding = new Padding(1);

            _text = new Canvas { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            _text.Paint += (s, e) => Draw(e.Graphics, true);
            _foot = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Px(big ? 60 : 50), FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Theme.Surface, Padding = new Padding(0, Px(4), Px(12), 0) };
            var ok = Theme.FlatButton("확인", primary: true);
            ok.Click += (s, e) => Close();
            var later = Theme.FlatButton("10분 뒤 다시");
            later.Name = "later";
            later.Click += (s, e) => { foreach (var i in _items) Later?.Invoke(i); Close(); };
            var look = Theme.FlatButton("일정 보기");
            look.Name = "look";
            look.Click += (s, e) => { Close(); OpenCalendar?.Invoke(); };
            _foot.Controls.AddRange(new Control[] { ok, later, look });
            Controls.Add(_text);
            Controls.Add(_foot);
            Paint += (s, e) => { using (var p = new Pen(_big ? Theme.Notice : Theme.Accent)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            _clock.Tick += (s, e) => { if (!_big && Now() > _until) Close(); else _text.Invalidate(); };
            Disposed += (s, e) => _clock.Dispose();
        }

        private class Canvas : Panel { public Canvas() { DoubleBuffered = true; ResizeRedraw = true; } }

        private static int Px(int n) => Theme.Px(n);
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ClassStyle |= 0x20000; p.ExStyle |= 0x80 | 0x8; return p; }   // 그림자, Alt+Tab에서 빼기, 맨 앞
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            Awake.Keep(this, ref m);
        }

        /// <summary>일정을 더한다. 이미 떠 있으면 같은 창에 이어서 보여 준다.</summary>
        public void Add(IEnumerable<AlarmWatch.Item> items, bool morning)
        {
            if (_items.Count > 0 && _morning && !morning) _items.Clear();   // 아침 모아 보기가 떠 있는데 곧 시작할 일정이 생기면 그것이 먼저다
            _morning = morning;
            _items.AddRange(items);
            _until = morning ? Now().AddMinutes(30) : _items.Max(i => i.Start > Now() ? i.Start : Now()).AddMinutes(5);
            _foot.Controls["later"].Visible = !morning;
            _foot.Controls["look"].Visible = morning;

            int height;
            using (var g = CreateGraphics()) height = Draw(g, false);
            var room = Screen.PrimaryScreen.WorkingArea;
            Height = Math.Min(height + _foot.Height + 2, room.Height - Px(40));
            Location = _big
                ? new Point(room.Left + (room.Width - Width) / 2, room.Top + (room.Height - Height) / 2)
                : new Point(room.Right - Width - Px(16), room.Bottom - Height - Px(16));
            _text.Invalidate();
            if (!Visible) { Show(); _clock.Start(); }
        }

        internal string Head()
        {
            var now = Now();
            if (_morning) return now.ToString("M월 d일 dddd", Ko) + " 일정";
            var first = _items.OrderBy(i => i.Start).First();
            int left = (int)Math.Ceiling((first.Start - now).TotalMinutes);
            return left > 0 ? $"{left}분 뒤에 시작해요" : left > -2 ? "지금 시작해요" : "이미 시작한 일정이에요";
        }

        internal static string When(AlarmWatch.Item i) => i.School ? "학사일정" : i.AllDay ? "하루 종일" : i.Start.Date < DateTime.Today && i.End.Date > i.Start.Date && i.Start.TimeOfDay == TimeSpan.Zero ? "하루 종일" : i.Start.ToString("tt h:mm", Ko);

        private int Draw(Graphics g, bool paint)
        {
            g.TextRenderingHint = Theme.TextHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = Px(_big ? 28 : 18), w = Width - 2 - pad * 2, y = Px(_big ? 24 : 14);
            using (var head = Theme.Title(_big ? 13 : 11))
            using (var when = Theme.Body(_big ? 12 : 9.5f, true))
            using (var title = Theme.Title(_big ? 20 : 12))
            using (var accent = new SolidBrush(_big ? Theme.Notice : Theme.Accent))
            using (var sub = new SolidBrush(Theme.SubText))
            using (var ink = new SolidBrush(Theme.Text))
            {
                if (paint) g.DrawString(Head(), head, accent, pad, y);
                y += head.Height + Px(_big ? 14 : 8);
                int most = _morning ? 8 : 6;
                foreach (var i in _items.Take(most))
                {
                    if (paint) g.DrawString(When(i), when, i.School ? accent : sub, pad, y);
                    y += when.Height;
                    var lines = WordWrap.Lines(g, i.Title, title, w);
                    foreach (var line in lines.Take(3)) { if (paint) g.DrawString(line, title, ink, pad, y); y += title.Height; }
                    y += Px(_big ? 14 : 8);
                }
                if (_items.Count > most) { if (paint) g.DrawString($"그 밖에 {_items.Count - most}개가 더 있어요", when, sub, pad, y); y += when.Height + Px(8); }
            }
            return y;
        }
    }
}
