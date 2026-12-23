using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 매일 떠 있는 메모 창. 위 칸에 적고 엔터만 치면 저장된다 (전화받으면서 급하게 적는 용도).
    /// 한글 서식처럼 제목 줄만 남기고 막대로 접을 수 있다. 막대를 누르면 펴지고, 끌면 움직인다.
    /// 크기·자리·투명도·접힘은 기억해 둔다.
    /// </summary>
    public class MemoForm : Form
    {
        private readonly MemoBook _book;
        private readonly TextBox _input = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, AcceptsReturn = true };
        private readonly SmoothLabel _hint = new SmoothLabel { Dock = DockStyle.Top };
        private readonly MemoList _list;
        private readonly MemoTitle _title;
        private readonly Panel _body = new Panel { Dock = DockStyle.Fill };
        private readonly Timer _later = new Timer { Interval = 700 };
        private readonly Action _showMain, _link;
        private readonly AttendBar _attend;
        private bool _warned;
        private int? _lifted;   // 화면 아래에서 펴느라 위로 올라간 만큼 (다시 접으면 제자리로)

        public const string Hint = "엔터: 저장   ·   Shift+엔터: 줄 바꿈";
        private const int Edge = 5;   // 창 가장자리에서 크기를 바꾸는 두께

        /// <param name="link">'폰 출결과 잇기'를 누르면 할 일</param>
        public MemoForm(MemoBook book, Action showMain, AttendBook attend, Action link)
        {
            _book = book;
            _showMain = showMain;
            _link = link;
            _attend = new AttendBar(attend) { Dock = DockStyle.Top };
            Text = "메모장";
            Font = Theme.Body(10);
            BackColor = MemoList.Paper;
            ForeColor = MemoList.Ink;
            FormBorderStyle = FormBorderStyle.None;
            Padding = new Padding(Px(Edge));
            StartPosition = FormStartPosition.Manual;
            SetStyle(ControlStyles.ResizeRedraw, true);
            var full = Place(book, Areas(), Screen.PrimaryScreen.WorkingArea, new Size(Px(350), Px(460)), Least);
            TopMost = book.OnTop;
            Opacity = book.Clear / 100.0;

            _input.Font = Theme.Typing(12.5f);
            _input.ForeColor = MemoList.Ink;
            _input.BackColor = MemoList.Field;
            _input.Text = book.Draft.Replace("\r", "").Replace("\n", "\r\n");
            _input.AccessibleName = "새 메모";
            _input.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter || e.Shift) return;
                e.SuppressKeyPress = true;
                BeginInvoke(new Action(Add));   // 한글을 조합하던 중이면 마지막 글자가 들어온 다음에 저장한다
            };
            _input.TextChanged += (s, e) => { _later.Stop(); _later.Start(); };
            _later.Tick += (s, e) => { _later.Stop(); Keep(); };

            var paper = new FieldPanel { Dock = DockStyle.Fill, Padding = new Padding(Px(12), Px(9), Px(8), Px(7)) };
            paper.Controls.Add(_input);
            var top = new Panel { Dock = DockStyle.Top, Height = Px(74), Padding = new Padding(Px(8), Px(4), Px(8), 0) };
            top.Controls.Add(paper);
            _hint.Height = Px(24);
            _hint.Padding = new Padding(Px(12), 0, 0, 0);
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _hint.Font = Theme.Body(9);
            _hint.ForeColor = MemoList.Pale;
            _hint.Text = Hint;

            _list = new MemoList(book, Keep) { Dock = DockStyle.Fill };

            _title = new MemoTitle(this, () => Fold(!_book.Folded), Close, at => MoreMenu().Show(_title, at), () => _showMain()) { Dock = DockStyle.Top, Height = Px(32) };
            _body.Controls.Add(_list);
            _body.Controls.Add(_attend);
            _body.Controls.Add(_hint);
            _body.Controls.Add(top);
            Controls.Add(_body);
            Controls.Add(_title);

            Bounds = full;
            if (book.Folded) { book.Folded = false; Fold(true); } else MinimumSize = Least;
            Count();

            Shown += (s, e) => { if (!_book.Folded) _input.Focus(); };
            Activated += (s, e) => { _list.Invalidate(); _attend.Renew(); };   // 날이 바뀌면 "오늘"이 "어제"로
            FormClosing += (s, e) => { _later.Stop(); _list.EndEdit(true); Remember(); Keep(); };
            ResizeEnd += (s, e) => { _lifted = null; Remember(); Keep(); };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);
        private Size Least => new Size(Px(290), Px(290));
        private static Rectangle[] Areas() => Screen.AllScreens.Select(s => s.WorkingArea).ToArray();
        public bool Folded => _book.Folded;

        // ── 접기·펴기 ──────────────────────────────────────────

        public void Fold(bool fold)
        {
            if (fold == _book.Folded) return;
            if (fold) { _list.EndEdit(true); _attend.Open(false); Remember(); }
            _book.Folded = fold;
            _body.Visible = !fold;
            if (fold)
            {
                MinimumSize = Size.Empty;
                int bar = _title.Height + Padding.Vertical, w = Math.Min(Width, Px(285));
                // 접어도 오른쪽 위 단추가 그 자리에 있게 오른쪽을 맞춘다
                Bounds = new Rectangle(Right - w, Top + (_lifted ?? 0), w, bar);
                _lifted = null;
            }
            else
            {
                int w = Math.Max(Least.Width, _book.W), h = Math.Max(Least.Height, _book.H);
                var room = Screen.FromControl(this).WorkingArea;
                int x = Math.Max(room.Left, Math.Min(Right - w, room.Right - w)), y = Math.Max(room.Top, Math.Min(Top, room.Bottom - h));
                _lifted = y < Top ? Top - y : (int?)null;
                Bounds = new Rectangle(x, y, w, h);
                MinimumSize = Least;
                Activate();
                _input.Focus();   // 펴자마자 바로 적을 수 있게
                _input.SelectionStart = _input.TextLength;
            }
            _title.Invalidate();
            Keep();
        }

        /// <summary>끌어서 옮긴 뒤: 제목 줄이 화면 밖이면 안으로 데려온다.</summary>
        public void Moved()
        {
            _lifted = null;
            var room = Screen.FromControl(this).WorkingArea;
            Location = new Point(Math.Max(room.Left - Width + Px(120), Math.Min(Left, room.Right - Px(120))), Math.Max(room.Top, Math.Min(Top, room.Bottom - _title.Height - Padding.Vertical)));
            if (_book.Folded) Location = new Point(Math.Max(room.Left, Math.Min(Left, room.Right - Width)), Top);
            Remember();
            Keep();
        }

        /// <summary>지난번 자리. 모니터를 뺐거나 해상도가 바뀌어 화면 밖이면 주 화면 오른쪽 위로 데려온다.</summary>
        internal static Rectangle Place(MemoBook b, Rectangle[] screens, Rectangle main, Size normal, Size min)
        {
            if (b.W > 0)
            {
                var r = new Rectangle(b.X, b.Y, Math.Max(min.Width, b.W), Math.Max(min.Height, b.H));
                // 제목 줄을 잡아서 끌 수 있을 만큼은 보여야 한다 (접힌 막대는 오른쪽 끝에 있다)
                var grip = new Rectangle(r.X + 20, r.Y, Math.Max(40, r.Width - 40), 24);
                if (b.Folded) grip = new Rectangle(r.Right - 200, r.Y, 200, 24);
                foreach (var s in screens)
                {
                    var seen = Rectangle.Intersect(s, grip);
                    if (seen.Width >= 80 && seen.Height >= 16) return r;
                }
            }
            return new Rectangle(main.Right - normal.Width - 24, main.Top + 24, normal.Width, Math.Min(normal.Height, main.Height - 48));
        }

        private void Remember()
        {
            if (WindowState != FormWindowState.Normal) return;
            if (_book.Folded) { _book.X = Right - _book.W; _book.Y = Top; return; }
            _book.X = Left; _book.Y = Top + (_lifted ?? 0); _book.W = Width; _book.H = Height;
        }

        // ── 테두리 없는 창의 크기 바꾸기 ───────────────────────

        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; }   // 창 그림자
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            Awake.Keep(this, ref m);   // 설정·안내 창이 떠 있어도 누르고 옮길 수 있게
            if (m.Msg != 0x84 || _book == null || _book.Folded) return;   // WM_NCHITTEST
            int at = unchecked((int)(long)m.LParam);
            var p = PointToClient(new Point((short)(at & 0xFFFF), (short)(at >> 16)));
            int e = Px(Edge), corner = Px(14);
            bool l = p.X < e, r = p.X >= Width - e, t = p.Y < e, b = p.Y >= Height - e;
            if (!(l || r || t || b)) return;
            bool nl = p.X < corner, nr = p.X >= Width - corner, nt = p.Y < corner, nb = p.Y >= Height - corner;
            m.Result = (IntPtr)(nt && nl ? 13 : nt && nr ? 14 : nb && nl ? 16 : nb && nr ? 17 : l ? 10 : r ? 11 : t ? 12 : 15);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Theme.Hex("#D9BC5A"))) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
        }

        // ── 적기·저장 ──────────────────────────────────────────

        private void Add()
        {
            string text = _input.Text.Replace("\r", "").Trim();
            if (text.Length == 0) { _input.Clear(); return; }
            _book.Memos.Insert(0, new Memo { Text = text, At = Memo.Stamp(DateTime.Now) });
            _input.Clear();
            _list.Rebuild();
            _list.AutoScrollPosition = Point.Empty;
            Keep();
        }

        private void Keep()
        {
            _book.Draft = _input.Text;
            bool ok = _book.Save();
            _hint.Text = ok ? Hint : "저장하지 못했어요. 디스크가 꽉 찼는지 봐 주세요.";
            _hint.ForeColor = ok ? MemoList.Pale : UpdateBadge.Red;
            if (!ok && !_warned) { _warned = true; System.Media.SystemSounds.Exclamation.Play(); }
            if (ok) _warned = false;
            Count();
        }

        private void Count() => _title.Left_ = _book.Memos.Count(x => !x.Done);

        private ContextMenuStrip MoreMenu()
        {
            var m = Theme.NewMenu();
            m.Items.Add((_book.OnTop ? "✓ " : "") + "항상 맨 위에 두기", null, (s, e) => { _book.OnTop = TopMost = !_book.OnTop; Keep(); });
            m.Items.Add("방금 지운 메모 되살리기", null, (s, e) => _list.Undo()).Enabled = _list.CanUndo;
            if (AttendBook.Ready) m.Items.Add("출석 (폰과 잇기)", null, (s, e) => _link());
            m.Items.Add(new ToolStripSeparator());
            var slide = new ClearBar(_book.Clear) { Size = new Size(Px(230), Px(52)) };
            slide.Slid += v => { _book.Clear = v; Opacity = v / 100.0; _later.Stop(); _later.Start(); };
            m.Items.Add(new ToolStripControlHost(slide) { AutoSize = false, Size = slide.Size, Margin = Padding.Empty, Padding = Padding.Empty });
            return m;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _later.Dispose();
            base.Dispose(disposing);
        }

        /// <summary>글 적는 칸의 둥근 바탕</summary>
        private class FieldPanel : Panel
        {
            public FieldPanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }

            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Theme.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), LogicalToDeviceUnits(10)))
                using (var b = new SolidBrush(MemoList.Field))
                using (var p = new Pen(Theme.Hex("#E3B93C"), LogicalToDeviceUnits(2))) { e.Graphics.FillPath(b, path); e.Graphics.DrawPath(p, path); }
            }
        }
    }

    /// <summary>메모 창의 제목 줄. 접으면 이 줄만 남는다. 끌면 움직이고, 접힌 채로 누르거나 두 번 누르면 펴진다.</summary>
    public class MemoTitle : Control
    {
        private readonly MemoForm _form;
        private readonly Action _fold, _close, _home;
        private readonly Action<Point> _more;
        private Point? _from;
        private Point _start;
        private bool _moved;
        private int _hot, _left, _foldedAt;

        public MemoTitle(MemoForm form, Action fold, Action close, Action<Point> more, Action home)
        {
            _form = form; _fold = fold; _close = close; _more = more; _home = home;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = MemoList.Paper;
        }

        /// <summary>남은 할 일 수</summary>
        public int Left_ { get => _left; set { if (_left == value) return; _left = value; Invalidate(); } }

        private Rectangle CloseBox => new Rectangle(Width - Height, 0, Height, Height);
        private Rectangle FoldBox => new Rectangle(Width - Height * 2, 0, Height, Height);
        private Rectangle MoreBox => new Rectangle(Width - Height * 3, 0, Height, Height);
        private Rectangle HomeBox => new Rectangle(MoreBox.X - Height * 52 / 32, Height * 5 / 32, Height * 50 / 32, Height - Height * 10 / 32);   // [한결]: 접어 두어도 보인다
        private int Over(Point p) => HomeBox.Contains(p) ? 4 : MoreBox.Contains(p) ? 3 : CloseBox.Contains(p) ? 2 : FoldBox.Contains(p) ? 1 : 0;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || Over(e.Location) > 0) return;
            _from = MousePosition; _start = _form.Location; _moved = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hot = Over(e.Location);
            if (hot != _hot) { _hot = hot; Invalidate(); }
            Cursor = hot > 0 || _form.Folded ? Cursors.Hand : Cursors.Default;
            if (_from == null) return;
            var now = MousePosition;
            int dx = now.X - _from.Value.X, dy = now.Y - _from.Value.Y;
            if (!_moved && Math.Abs(dx) < 5 && Math.Abs(dy) < 5) return;   // 손이 살짝 떨린 것은 누른 것으로 친다
            _moved = true;
            _form.Location = new Point(_start.X + dx, _start.Y + dy);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            bool held = _from != null;
            _from = null;
            if (held && _moved) { _form.Moved(); return; }
            int over = Over(e.Location);
            if (over == 4) _home();
            else if (over == 3) _more(new Point(MoreBox.Left, Height));
            else if (over == 2) _close();
            else if (over == 1) { _foldedAt = Environment.TickCount; _fold(); }
            else if (held && _form.Folded) { _foldedAt = Environment.TickCount; _fold(); }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            // 접힌 막대를 두 번 누르면 첫 번째에 이미 펴졌으므로 바로 다시 접지 않는다
            if (e.Button == MouseButtons.Left && Over(e.Location) == 0 && Environment.TickCount - _foldedAt > 700) { _from = null; _fold(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_hot != 0) { _hot = 0; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float h = Height, u = h / 32f;
            float name = Theme.DrawLabel(null, "메모장", 12, true, RectangleF.Empty, MemoList.Ink, DeviceDpi);
            Theme.DrawLabel(g, "메모장", 12, true, new RectangleF(10 * u, 0, name, h), MemoList.Ink, DeviceDpi);
            if (_left > 0)
            {
                string n = $"할 일 {_left}";
                float w = Theme.DrawLabel(null, n, 9.5f, true, RectangleF.Empty, Color.White, DeviceDpi) + 18 * u;
                var chip = new RectangleF(10 * u + name + 9 * u, 5 * u, w, h - 10 * u);
                using (var path = Theme.Rounded(chip, chip.Height / 2 - .5f))
                using (var b = new SolidBrush(MemoList.Check)) g.FillPath(b, path);
                Theme.DrawLabel(g, n, 9.5f, true, chip, Color.White, DeviceDpi);
            }
            using (var path = Theme.Rounded(HomeBox, 7 * u))
            using (var b = new SolidBrush(_hot == 4 ? Theme.Hex("#FFDF80") : MemoList.Field))
            using (var p = new Pen(MemoList.Line, 1.2f * u)) { g.FillPath(b, path); g.DrawPath(p, path); }
            Theme.DrawLabel(g, "한결", 10, true, HomeBox, MemoList.Ink, DeviceDpi);
            foreach (var (box, id) in new[] { (MoreBox, 3), (FoldBox, 1), (CloseBox, 2) })
                if (_hot == id)
                {
                    var r = new RectangleF(box.X + 3 * u, 3 * u, h - 6 * u, h - 6 * u);
                    using (var path = Theme.Rounded(r, 6 * u))
                    using (var b = new SolidBrush(Theme.Hex("#FFDF80"))) g.FillPath(b, path);
                }
            using (var p = new Pen(MemoList.Ink, 2 * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float cx = FoldBox.X + h / 2, cy = h / 2, d = _form.Folded ? 1 : -1;
                g.DrawLines(p, new[] { new PointF(cx - 5 * u, cy - 2.5f * u * d), new PointF(cx, cy + 2.5f * u * d), new PointF(cx + 5 * u, cy - 2.5f * u * d) });
                cx = CloseBox.X + h / 2;
                g.DrawLine(p, cx - 4.5f * u, cy - 4.5f * u, cx + 4.5f * u, cy + 4.5f * u);
                g.DrawLine(p, cx + 4.5f * u, cy - 4.5f * u, cx - 4.5f * u, cy + 4.5f * u);
                using (var b = new SolidBrush(MemoList.Ink))   // 더보기: 점 세 개
                    for (int i = -1; i <= 1; i++) g.FillEllipse(b, MoreBox.X + h / 2 + i * 6 * u - 1.8f * u, h / 2 - 1.8f * u, 3.6f * u, 3.6f * u);
            }
        }
    }

    /// <summary>끌어서 바꾸는 투명도 막대 (한글 서식과 같은 방식, 30~100%)</summary>
    public class ClearBar : Control
    {
        private int _value;
        public event Action<int> Slid;

        public ClearBar(int value)
        {
            _value = value;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            AccessibleName = "투명도";
        }

        private float X0 => LogicalToDeviceUnits(22);
        private float X1 => Width - LogicalToDeviceUnits(22);

        internal void Set(int x)
        {
            int v = (int)Math.Round(MemoBook.MinClear + (100 - MemoBook.MinClear) * Math.Max(0, Math.Min(1, (x - X0) / (X1 - X0))));
            if (v == _value) return;
            _value = v;
            Invalidate();
            Slid?.Invoke(v);
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Set(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button == MouseButtons.Left) Set(e.X); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface);
            float half = Height * .46f, y = Height * .70f, x = X0 + (X1 - X0) * (_value - MemoBook.MinClear) / (100f - MemoBook.MinClear), r = LogicalToDeviceUnits(8);
            Theme.DrawText(g, "투명도", Theme.Current, 10.5f, false, new RectangleF(LogicalToDeviceUnits(16), 0, Width / 2, half), Theme.Text, StringAlignment.Near);
            Theme.DrawText(g, _value + "%", Theme.Current, 10.5f, true, new RectangleF(Width / 2, 0, Width / 2 - LogicalToDeviceUnits(16), half), Theme.Text, StringAlignment.Far);
            using (var p = new Pen(Theme.Border, LogicalToDeviceUnits(6)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, X0, y, X1, y);
            using (var p = new Pen(MemoList.Check, LogicalToDeviceUnits(6)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, X0, y, x, y);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
            using (var p = new Pen(MemoList.Check, LogicalToDeviceUnits(2))) g.DrawEllipse(p, x - r, y - r, r * 2, r * 2);
        }
    }

    /// <summary>메모 목록. 글 길이에 맞춰 줄을 나눠 직접 그린다.</summary>
    public class MemoList : ScrollableControl
    {
        public static readonly Color Paper = Theme.Hex("#FFF3BF"), Ink = Theme.Hex("#33301F"), Pale = Theme.Hex("#7A6F45"), Line = Theme.Hex("#E6D28A"), Check = Theme.Hex("#C77E00"), Field = Theme.Hex("#FFFAE4"), Card = Theme.Hex("#FFFDF6");

        private class Row { public Memo Memo; public Rectangle Box, Dot, Words, Cross; }

        private readonly MemoBook _book;
        private readonly Action _save;
        private readonly List<Row> _rows = new List<Row>();
        private List<Memo> _before;   // 지우기 전 목록 (한 번 되살리기)
        private Row _hover;
        private TextBox _edit;
        private bool _building;

        public MemoList(MemoBook book, Action save)
        {
            _book = book;
            _save = save;
            AutoScroll = true;
            BackColor = Paper;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        private int Px(int n) => LogicalToDeviceUnits(n);
        private static StringFormat Wrap() => new StringFormat(StringFormat.GenericDefault) { Trimming = StringTrimming.None };

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Rebuild(); }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (IsHandleCreated) Rebuild(); }

        // ── 바꾸기 ─────────────────────────────────────────────

        public bool CanUndo => _before != null;

        public void Remove(Func<Memo, bool> which)
        {
            _before = _book.Memos.ToList();
            _book.Memos.RemoveAll(m => which(m));
            Rebuild();
            _save();
        }

        public void Undo()
        {
            if (_before == null) return;
            // 지운 뒤에 새로 적은 메모는 남기고, 지운 것만 제자리에 돌려놓는다
            _book.Memos = _book.Memos.Where(m => !_before.Contains(m)).Concat(_before).ToList();
            _before = null;
            Rebuild();
            _save();
        }

        private void Toggle(Memo m) { m.Done = !m.Done; Rebuild(); _save(); }

        // ── 자리 잡기 ──────────────────────────────────────────

        public void Rebuild()
        {
            if (_building) return;
            _building = true;
            try
            {
                // 세로 막대가 생기면 너비가 줄어서 줄 수가 달라지므로 한 번 더 잰다
                for (int i = 0; i < 2; i++)
                {
                    int w = ClientSize.Width, high = Arrange();
                    AutoScrollMinSize = new Size(0, high);
                    if (w == ClientSize.Width) break;
                }
            }
            finally { _building = false; }
            _hover = null;
            Invalidate();
        }

        private int Arrange()
        {
            _rows.Clear();
            int y = Px(2), side = Px(8), w = Math.Max(Px(120), ClientSize.Width - side * 2), dot = Px(22);
            var now = DateTime.Now;
            using (var g = CreateGraphics())
            using (var f = Theme.Body(12))
            using (var sf = Wrap())
                foreach (var m in _book.InOrder())
                {
                    g.TextRenderingHint = Theme.TextHint;
                    int left = side + Px(10) + dot + Px(8), tw = side + w - Px(30) - left;
                    int th = (int)Math.Ceiling(g.MeasureString(m.Text, f, tw, sf).Height);
                    // 짧은 한 줄이면 적은 시각을 같은 줄 오른쪽에, 아니면 아랫줄에
                    var one = g.MeasureString(m.Text, f);
                    bool same = th < f.GetHeight(g) * 1.6f && one.Width + Theme.DrawLabel(null, m.When(now), 9.5f, false, RectangleF.Empty, Pale, DeviceDpi) + Px(45) < tw + Px(24);
                    var box = new Rectangle(side, y, w, Math.Max(th + Px(same ? 18 : 44), Px(40)));
                    _rows.Add(new Row
                    {
                        Memo = m, Box = box,
                        Dot = new Rectangle(side + Px(10), y + Px(9), dot, dot),
                        Words = new Rectangle(left, y + Px(9), tw, th + Px(2)),
                        Cross = new Rectangle(box.Right - Px(28), y + Px(6), Px(24), Px(24))
                    });
                    y = box.Bottom + Px(8);
                }
            return y;
        }

        private Row At(Point p) { p.Offset(-AutoScrollPosition.X, -AutoScrollPosition.Y); return _rows.Find(r => r.Box.Contains(p)); }
        private bool On(Rectangle r, Point p) { p.Offset(-AutoScrollPosition.X, -AutoScrollPosition.Y); r.Inflate(Px(4), Px(4)); return r.Contains(p); }

        // ── 마우스 ─────────────────────────────────────────────

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var r = At(e.Location);
            Cursor = r == null ? Cursors.Default : On(r.Dot, e.Location) || On(r.Cross, e.Location) ? Cursors.Hand : Cursors.IBeam;
            if (r != _hover) { _hover = r; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_hover != null) { _hover = null; Invalidate(); } }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var r = At(e.Location);
            if (r == null) return;
            if (e.Button == MouseButtons.Right)
            {
                var m = Theme.NewMenu();
                m.Items.Add(r.Memo.Done ? "다시 할 일로" : "다 했어요", null, (s, x) => Toggle(r.Memo));
                m.Items.Add("고치기", null, (s, x) => Edit(r));
                m.Items.Add("복사하기", null, (s, x) => { try { Clipboard.SetText(r.Memo.Text.Replace("\n", "\r\n")); } catch (Exception) { } });
                m.Items.Add("지우기", null, (s, x) => Remove(q => q == r.Memo));
                m.Show(this, e.Location);
            }
            else if (e.Button == MouseButtons.Left)
            {
                if (On(r.Dot, e.Location)) Toggle(r.Memo);
                else if (On(r.Cross, e.Location)) Remove(q => q == r.Memo);
                else Edit(r);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); EndEdit(true); }
        protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); EndEdit(true); Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e) { EndEdit(true); base.OnMouseWheel(e); Invalidate(); }

        // ── 그 자리에서 고치기 ─────────────────────────────────

        private Memo _editing;

        private void Edit(Row row)
        {
            EndEdit(true);
            var r = _rows.Find(x => x.Memo == row.Memo);
            if (r == null) return;
            _editing = r.Memo;
            _edit = new TextBox
            {
                Multiline = true, Text = r.Memo.Text.Replace("\n", "\r\n"), Font = Theme.Typing(12), ForeColor = Ink, BackColor = Field, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "메모 고치기",
                Bounds = new Rectangle(r.Words.X - Px(3) + AutoScrollPosition.X, r.Words.Y - Px(4) + AutoScrollPosition.Y, r.Words.Width + Px(26), Math.Max(r.Box.Height - Px(8), Px(54)))
            };
            _edit.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndEdit(false); }
                else if (e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; BeginInvoke(new Action(() => EndEdit(true))); }
            };
            _edit.Leave += (s, e) => BeginInvoke(new Action(() => EndEdit(true)));
            Controls.Add(_edit);
            _edit.Focus();
            _edit.SelectionStart = _edit.TextLength;
        }

        public void EndEdit(bool keep)
        {
            if (_edit == null) return;
            var box = _edit;
            var memo = _editing;
            _edit = null;
            _editing = null;
            string text = box.Text.Replace("\r", "").Trim();
            Controls.Remove(box);
            box.Dispose();
            if (!keep || text == memo.Text) { Invalidate(); return; }
            if (text.Length == 0) { Remove(q => q == memo); return; }   // 다 지우고 나가면 메모도 지운다 (되살릴 수 있음)
            memo.Text = text;
            Rebuild();
            _save();
        }

        // ── 그리기 ─────────────────────────────────────────────

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = Theme.TextHint;
            if (_rows.Count == 0)
            {
                Theme.DrawText(g, "위에 적고 엔터를 눌러 보세요", Theme.Current, 11, false, new RectangleF(0, Px(24), ClientSize.Width, Px(40)), Pale, StringAlignment.Center);
                return;
            }
            g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
            var now = DateTime.Now;
            using (var f = Theme.Body(12))
            using (var ink = new SolidBrush(Ink))
            using (var pale = new SolidBrush(Pale))
            using (var sf = Wrap())
                foreach (var r in _rows)
                {
                    bool done = r.Memo.Done;
                    using (var path = Theme.Rounded(r.Box, Px(10)))
                    using (var b = new SolidBrush(done ? Theme.Hex("#FBEAA6") : Card)) g.FillPath(b, path);
                    if (done)
                    {
                        using (var b = new SolidBrush(Check)) g.FillEllipse(b, r.Dot);
                        using (var p = new Pen(Color.White, Px(2) + .6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(p, new[] { P(r.Dot, .27f, .52f), P(r.Dot, .44f, .68f), P(r.Dot, .74f, .34f) });
                    }
                    else using (var p = new Pen(Check, Px(2))) g.DrawEllipse(p, r.Dot);
                    g.DrawString(r.Memo.Text, f, done ? pale : ink, r.Words, sf);
                    if (done) Strike(g, r.Memo.Text, f, r.Words, sf);
                    // 적은 시각: 작은 시계와 함께 오른쪽 아래에 이름표처럼
                    string when = r.Memo.When(now);
                    if (when.Length > 0)
                    {
                        float tw = Theme.DrawLabel(null, when, 9.5f, false, RectangleF.Empty, Pale, DeviceDpi), ch = Px(22), cw = tw + Px(33);
                        var chip = new RectangleF(r.Box.Right - Px(8) - cw, r.Box.Bottom - ch - Px(7), cw, ch);
                        using (var path = Theme.Rounded(chip, ch / 2 - .5f))
                        using (var b = new SolidBrush(Theme.Hex(done ? "#F5DE8C" : "#FFEFB5"))) g.FillPath(b, path);
                        var face = new RectangleF(chip.X + Px(7), chip.Y + (ch - Px(12)) / 2, Px(12), Px(12));
                        using (var p = new Pen(Pale, Px(1) + .5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawEllipse(p, face);
                            g.DrawLines(p, new[] { new PointF(face.X + face.Width / 2, face.Y + face.Height * .22f), new PointF(face.X + face.Width / 2, face.Y + face.Height / 2), new PointF(face.X + face.Width * .74f, face.Y + face.Height * .62f) });
                        }
                        Theme.DrawLabel(g, when, 9.5f, false, new RectangleF(face.Right + Px(5), chip.Y, tw, ch), Pale, DeviceDpi);
                    }
                    if (r == _hover && r.Box.Height < Px(54))   // 한 줄짜리는 X 자리와 시각이 겹쳐서 바탕을 깔아 준다
                        using (var path = Theme.Rounded(new RectangleF(r.Cross.X - Px(1), r.Cross.Y, r.Cross.Width, r.Cross.Height), Px(6)))
                        using (var b = new SolidBrush(Theme.Hex("#FFDF80"))) g.FillPath(b, path);
                    if (r == _hover)
                        using (var p = new Pen(Pale, Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawLine(p, P(r.Cross, .32f, .32f), P(r.Cross, .68f, .68f));
                            g.DrawLine(p, P(r.Cross, .68f, .32f), P(r.Cross, .32f, .68f));
                        }
                }
        }

        /// <summary>다 한 메모에 줄 긋기. 글꼴이 정한 줄은 글꼴마다 높이가 달라서(주아체는 밑줄처럼 보임) 글자 한가운데에 직접 긋는다.</summary>
        private void Strike(Graphics g, string text, Font f, Rectangle words, StringFormat sf)
        {
            float high = f.GetHeight(g), y = words.Y + high * .5f;
            using (var p = new Pen(Pale, Px(1) + .6f))
                for (int i = 0; i < text.Length && y < words.Bottom + high;)
                {
                    g.MeasureString(text.Substring(i), f, new SizeF(words.Width, high * 1.3f), sf, out int fits, out _);
                    if (fits <= 0) break;
                    string part = text.Substring(i, fits);
                    int end = part.IndexOf('\n');
                    if (end >= 0) { part = part.Substring(0, end); fits = end + 1; }
                    if (part.Trim().Length > 0) g.DrawLine(p, words.X + Px(2), y, words.X + g.MeasureString(part.TrimEnd(), f).Width - Px(3), y);
                    y += high;
                    i += fits;
                }
        }

        private static PointF P(Rectangle r, float x, float y) => new PointF(r.X + r.Width * x, r.Y + r.Height * y);
    }
}
