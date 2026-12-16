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
    /// 다 한 일은 동그라미를 눌러 지운다. 크기·자리·진하기는 기억해 둔다.
    /// </summary>
    public class MemoForm : Form
    {
        private readonly MemoBook _book;
        private readonly TextBox _input = new TextBox { Multiline = true, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, AcceptsReturn = true };
        private readonly SmoothLabel _hint = new SmoothLabel { Dock = DockStyle.Top };
        private readonly MemoList _list;
        private readonly Timer _later = new Timer { Interval = 700 };
        private bool _warned;

        public const string Hint = "엔터: 저장   ·   Shift+엔터: 줄 바꿈";

        public MemoForm(MemoBook book, Action showMain, Action showTimer, Action showPick)
        {
            _book = book;
            Text = "메모";
            Font = Theme.Body(10);
            BackColor = MemoList.Paper;
            ForeColor = MemoList.Ink;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(Px(290), Px(300));
            Bounds = Place(book, Screen.AllScreens.Select(s => s.WorkingArea).ToArray(), Screen.PrimaryScreen.WorkingArea, new Size(Px(360), Px(480)), MinimumSize);
            TopMost = book.OnTop;
            Opacity = book.Clear / 100.0;

            _input.Font = Theme.Plain(12);
            _input.ForeColor = MemoList.Ink;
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

            var paper = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(Px(10), Px(8), Px(6), Px(4)) };
            paper.Controls.Add(_input);
            var top = new Panel { Dock = DockStyle.Top, Height = Px(72), Padding = new Padding(Px(12), Px(12), Px(12), 0) };
            top.Controls.Add(paper);
            _hint.Height = Px(24);
            _hint.Padding = new Padding(Px(14), 0, 0, 0);
            _hint.TextAlign = ContentAlignment.MiddleLeft;
            _hint.Font = Theme.Body(9);
            _hint.ForeColor = MemoList.Pale;
            _hint.Text = Hint;

            _list = new MemoList(book, () => Keep()) { Dock = DockStyle.Fill };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Px(48), WrapContents = false, Padding = new Padding(Px(8), Px(8), 0, 0) };
            Button Key(string text, Action click)
            {
                var b = Theme.FlatButton(text);
                b.BackColor = Color.White;
                b.ForeColor = MemoList.Ink;
                b.Padding = new Padding(Px(4), Px(3), Px(4), Px(2));
                b.FlatAppearance.BorderColor = MemoList.Line;
                b.FlatAppearance.MouseOverBackColor = Theme.Hex("#FFE79A");
                b.Click += (s, e) => click();
                bar.Controls.Add(b);
                return b;
            }
            Key("타이머", showTimer);
            Key("뽑기", showPick);
            Key("한결", showMain);
            Button more = null;
            more = Key("더보기", () => MoreMenu().Show(more, new Point(0, 0), ToolStripDropDownDirection.AboveRight));

            Controls.Add(_list);
            Controls.Add(_hint);
            Controls.Add(top);
            Controls.Add(bar);

            Shown += (s, e) => _input.Focus();
            Activated += (s, e) => _list.Invalidate();   // 날이 바뀌면 "오늘"이 "어제"로
            FormClosing += (s, e) => { _later.Stop(); Remember(); Keep(); };
            ResizeEnd += (s, e) => { Remember(); Keep(); };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        /// <summary>지난번 자리. 모니터를 뺐거나 해상도가 바뀌어 화면 밖이면 주 화면 오른쪽 위로 데려온다.</summary>
        internal static Rectangle Place(MemoBook b, Rectangle[] screens, Rectangle main, Size normal, Size min)
        {
            if (b.W > 0)
            {
                var r = new Rectangle(b.X, b.Y, Math.Max(min.Width, b.W), Math.Max(min.Height, b.H));
                // 제목 줄을 잡아서 끌 수 있을 만큼은 보여야 한다
                var grip = new Rectangle(r.X + 20, r.Y, Math.Max(40, r.Width - 40), 24);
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
            _book.X = Left; _book.Y = Top; _book.W = Width; _book.H = Height;
        }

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
        }

        private ContextMenuStrip MoreMenu()
        {
            var m = Theme.NewMenu();
            m.Items.Add((_book.OnTop ? "✓ " : "") + "항상 맨 위에 두기", null, (s, e) => { _book.OnTop = TopMost = !_book.OnTop; Keep(); });
            m.Items.Add(new ToolStripSeparator());
            foreach (var (name, value) in new[] { ("진하게", 100), ("조금 투명하게", 85), ("많이 투명하게", 65) })
                m.Items.Add((_book.Clear == value ? "✓ " : "") + name, null, (s, e) => { _book.Clear = value; Opacity = value / 100.0; Keep(); });
            m.Items.Add(new ToolStripSeparator());
            int done = _book.Memos.Count(x => x.Done);
            m.Items.Add(done > 0 ? $"다 한 메모 {done}개 지우기" : "다 한 메모 지우기", null, (s, e) => _list.Remove(x => x.Done)).Enabled = done > 0;
            m.Items.Add("방금 지운 메모 되살리기", null, (s, e) => _list.Undo()).Enabled = _list.CanUndo;
            return m;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _later.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>메모 목록. 글 길이에 맞춰 줄을 나눠 직접 그린다.</summary>
    public class MemoList : ScrollableControl
    {
        public static readonly Color Paper = Theme.Hex("#FFF3BF"), Ink = Theme.Hex("#33301F"), Pale = Theme.Hex("#7A6F45"), Line = Theme.Hex("#E6D28A"), Check = Theme.Hex("#D98E04");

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
            int y = Px(2), side = Px(12), w = Math.Max(Px(120), ClientSize.Width - side * 2), dot = Px(22);
            using (var g = CreateGraphics())
            using (var f = Theme.Body(12))
            using (var sf = Wrap())
                foreach (var m in _book.InOrder())
                {
                    g.TextRenderingHint = Theme.TextHint;
                    int left = side + Px(10) + dot + Px(8), tw = side + w - Px(30) - left;
                    int th = (int)Math.Ceiling(g.MeasureString(m.Text, f, tw, sf).Height);
                    var box = new Rectangle(side, y, w, th + Px(34));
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
                Multiline = true, Text = r.Memo.Text.Replace("\n", "\r\n"), Font = Theme.Plain(11.5f), ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "메모 고치기",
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
            using (var gone = new Font(f, f.Style | FontStyle.Strikeout))
            using (var small = Theme.Body(9))
            using (var ink = new SolidBrush(Ink))
            using (var pale = new SolidBrush(Pale))
            using (var sf = Wrap())
                foreach (var r in _rows)
                {
                    bool done = r.Memo.Done;
                    using (var path = Theme.Rounded(r.Box, Px(10)))
                    using (var b = new SolidBrush(done ? Theme.Hex("#FBECAE") : Color.White)) g.FillPath(b, path);
                    if (done)
                    {
                        using (var b = new SolidBrush(Check)) g.FillEllipse(b, r.Dot);
                        using (var p = new Pen(Color.White, Px(2) + .6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(p, new[] { P(r.Dot, .27f, .52f), P(r.Dot, .44f, .68f), P(r.Dot, .74f, .34f) });
                    }
                    else using (var p = new Pen(Check, Px(2))) g.DrawEllipse(p, r.Dot);
                    g.DrawString(r.Memo.Text, done ? gone : f, done ? pale : ink, r.Words, sf);
                    g.DrawString(r.Memo.When(now), small, pale, r.Words.X, r.Box.Bottom - Px(22));
                    if (r == _hover)
                        using (var p = new Pen(Pale, Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawLine(p, P(r.Cross, .32f, .32f), P(r.Cross, .68f, .68f));
                            g.DrawLine(p, P(r.Cross, .68f, .32f), P(r.Cross, .32f, .68f));
                        }
                }
        }

        private static PointF P(Rectangle r, float x, float y) => new PointF(r.X + r.Width * x, r.Y + r.Height * y);
    }
}
