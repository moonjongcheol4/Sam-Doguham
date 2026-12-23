using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 급식 창. [급식] 단추에 마우스를 올리면 잠깐 떠 있다가(peek) 치우면 사라지고,
    /// 단추나 창을 누르면 따로 떠 있는 창(pinned)이 된다. 끌어서 옮기고 ✕로 닫는다.
    /// </summary>
    public class LunchForm : Form
    {
        internal delegate Task<List<Neis.Meal>> Loader(DateTime from, DateTime to);

        private readonly Loader _load;
        private readonly Dictionary<DateTime, List<Neis.Meal>> _days = new Dictionary<DateTime, List<Neis.Meal>>();
        private readonly HashSet<DateTime> _asking = new HashSet<DateTime>();
        private readonly Dictionary<DateTime, string> _failed = new Dictionary<DateTime, string>();
        private Rectangle _prev, _next, _close;
        private Point _down;
        private bool _dragged;

        public DateTime Day { get; private set; } = DateTime.Today;
        public bool Pinned { get; private set; }

        internal LunchForm(Loader load)
        {
            _load = load;
            Text = "급식";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = Theme.Surface;
            Size = new Size(Px(270), Px(240));
        }

        private static int Px(int n) => Theme.Px(n);

        // 마우스만 올렸을 때는 적던 곳의 커서를 뺏지 않는다
        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ClassStyle |= 0x20000; p.ExStyle |= 0x80; return p; }   // 그림자, Alt+Tab에서 빼기
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            Awake.Keep(this, ref m);   // 설정·안내 창이 떠 있어도 누르고 옮길 수 있게
        }

        /// <summary>단추 바로 아래에 잠깐 띄운다. 이미 따로 떠 있으면 그대로 둔다.</summary>
        public void Peek(Rectangle button)
        {
            if (Pinned && Visible) return;
            if (!Visible) { Day = DateTime.Today; _failed.Clear(); }
            var room = Screen.FromRectangle(button).WorkingArea;
            Location = new Point(Math.Max(room.Left, Math.Min(button.Right - Width, room.Right - Width)), button.Bottom + Px(4));
            if (!Visible) Show();
            Fit();
            Fetch(Day);
        }

        public void Pin()
        {
            if (Pinned) return;
            Pinned = true;
            Fit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // ✕·Alt+F4는 감추기만 한다 (받아 둔 급식을 다시 쓰려고)
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Dismiss(); }
            base.OnFormClosing(e);
        }

        public void Dismiss() { Pinned = false; Hide(); }

        /// <summary>학교나 인증키를 바꾼 뒤</summary>
        public void Forget() { _days.Clear(); _failed.Clear(); if (Visible) { Fetch(Day); Fit(); } }

        public void Move_(int delta)
        {
            Day = Day.AddDays(delta);
            // 주말은 건너뛴다
            while (Day.DayOfWeek == DayOfWeek.Saturday || Day.DayOfWeek == DayOfWeek.Sunday) Day = Day.AddDays(delta < 0 ? -1 : 1);
            _failed.Remove(Month(Day));
            Fetch(Day);
            Fit();
        }

        private static DateTime Month(DateTime d) => new DateTime(d.Year, d.Month, 1);

        /// <summary>한 달치를 한 번에 받아 둔다.</summary>
        private async void Fetch(DateTime day)
        {
            var month = Month(day);
            if (_days.ContainsKey(day) || _failed.ContainsKey(month) || !_asking.Add(month)) return;
            try
            {
                var last = month.AddMonths(1).AddDays(-1);
                var meals = await _load(month, last);
                for (var d = month; d <= last; d = d.AddDays(1)) _days[d] = meals.Where(m => m.Date == d).ToList();
            }
            catch (Exception ex) { _failed[month] = MainForm.Friendly(ex, "급식을 가져오지 못했어요.").Replace("\n", " "); }
            finally { _asking.Remove(month); }
            if (!IsDisposed) Fit();
        }

        internal string Shown_()
        {
            if (_days.TryGetValue(Day, out var meals))
                return meals.Count == 0 ? "급식이 없는 날이에요." : string.Join("\n", meals.SelectMany(m => m.Dishes));
            return _failed.TryGetValue(Month(Day), out var why) ? why : "급식을 가져오는 중…";
        }

        private void Fit()
        {
            int h;
            using (var g = CreateGraphics()) h = Draw(g, false);
            Height = h;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Draw(e.Graphics, true);
        }

        private int Draw(Graphics g, bool paint)
        {
            g.TextRenderingHint = Theme.TextHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = ClientSize.Width, pad = Px(16), top = Pinned ? Px(30) : Px(10);

            using (var small = Theme.Body(9))
            using (var head = Theme.Title(12))
            using (var body = Theme.Body(11.5f))
            {
                if (Pinned)
                {
                    _close = new Rectangle(w - Px(30), Px(4), Px(26), Px(26));
                    if (paint)
                    {
                        using (var b = new SolidBrush(Theme.AccentSoft)) g.FillRectangle(b, 0, 0, w, Px(34));
                        WordWrap.Draw(g, "급식", small, Theme.Accent, new RectangleF(pad, Px(9), Px(120), Px(20)), StringAlignment.Near);
                        Cross(g, _close);
                    }
                    top = Px(42);
                }
                else _close = Rectangle.Empty;

                _prev = new Rectangle(Px(8), top, Px(30), Px(30));
                _next = new Rectangle(w - Px(38), top, Px(30), Px(30));
                if (paint)
                {
                    Arrow(g, _prev, -1);
                    Arrow(g, _next, 1);
                    Theme.DrawTitleText(g, Day.ToString("M월 d일 (ddd)", new CultureInfo("ko-KR")) + (Day == DateTime.Today ? " · 오늘" : ""), 11,
                        new RectangleF(Px(40), top, w - Px(80), Px(30)), Theme.Text);
                }
                float y = top + Px(40);

                if (_days.TryGetValue(Day, out var meals) && meals.Count > 0)
                {
                    foreach (var meal in meals)
                    {
                        if (meals.Count > 1) y = WordWrap.Draw(g, meal.Kind, small, Theme.Accent, new RectangleF(pad, y, w - pad * 2, 0), StringAlignment.Center, paint);
                        foreach (var dish in meal.Dishes)
                            y = WordWrap.Draw(g, dish, body, Theme.Text, new RectangleF(pad, y, w - pad * 2, 0), StringAlignment.Center, paint);
                        if (meal.Calories.Length > 0)
                            y = WordWrap.Draw(g, meal.Calories, small, Theme.SubText, new RectangleF(pad, y + Px(2), w - pad * 2, 0), StringAlignment.Center, paint);
                        y += Px(8);
                    }
                }
                else y = WordWrap.Draw(g, Shown_(), body, Theme.SubText, new RectangleF(pad, y + Px(8), w - pad * 2, 0), StringAlignment.Center, paint) + Px(16);

                if (!Pinned) y = WordWrap.Draw(g, "누르면 따로 띄워 둘 수 있어요", small, Theme.SubText, new RectangleF(pad, y, w - pad * 2, 0), StringAlignment.Center, paint);
                if (paint)
                    using (var p = new Pen(Theme.Border)) g.DrawRectangle(p, 0, 0, w - 1, ClientSize.Height - 1);
                return (int)Math.Ceiling(y) + Px(12);
            }
        }

        private void Arrow(Graphics g, Rectangle r, int way)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, a = Px(5);
            using (var p = new Pen(Theme.SubText, Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLines(p, new[] { new PointF(cx - way * a / 2, cy - a), new PointF(cx + way * a / 2, cy), new PointF(cx - way * a / 2, cy + a) });
        }

        private void Cross(Graphics g, Rectangle r)
        {
            r.Inflate(-Px(9), -Px(9));
            using (var p = new Pen(Theme.SubText, Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(p, r.Left, r.Top, r.Right, r.Bottom);
                g.DrawLine(p, r.Right, r.Top, r.Left, r.Bottom);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _down = e.Location;
            _dragged = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = _prev.Contains(e.Location) || _next.Contains(e.Location) || _close.Contains(e.Location) || !Pinned ? Cursors.Hand : Cursors.SizeAll;
            if (e.Button != MouseButtons.Left || !Pinned) return;
            int dx = e.X - _down.X, dy = e.Y - _down.Y;
            if (!_dragged && Math.Abs(dx) + Math.Abs(dy) < Px(4)) return;
            _dragged = true;
            Location = new Point(Left + dx, Top + dy);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && !_dragged) Press(e.Location);
        }

        internal void Press(Point at)
        {
            if (_close.Contains(at)) Dismiss();
            else if (_prev.Contains(at)) Move_(-1);
            else if (_next.Contains(at)) Move_(1);
            else Pin();
        }

        protected override bool ProcessDialogKey(Keys key)
        {
            if (key == Keys.Escape) { Dismiss(); return true; }
            if (key == Keys.Left) { Move_(-1); return true; }
            if (key == Keys.Right) { Move_(1); return true; }
            return base.ProcessDialogKey(key);
        }
    }
}
