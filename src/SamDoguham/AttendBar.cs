using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 메모장 속 '오늘 출결' 칸. 평소에는 몇 건인지만 한 줄로 보이고, 눌러야 번호가 펼쳐진다 (TV에 떠 있어도 학생이 못 보게).
    /// 동그라미를 누르면 나이스에 넣은 것으로 표시하고, 폰에도 똑같이 표시된다.
    /// </summary>
    public class AttendBar : Panel
    {
        private readonly AttendBook _book;
        private readonly Head _head;
        private readonly Rows _rows;
        public bool Opened { get; private set; }

        public AttendBar(AttendBook book)
        {
            _book = book;
            BackColor = MemoList.Paper;
            Padding = new Padding(Px(8), Px(2), Px(8), Px(6));
            _rows = new Rows(book) { Dock = DockStyle.Fill };
            _head = new Head(this) { Dock = DockStyle.Top, Height = Px(34) };
            Controls.Add(_rows);
            Controls.Add(_head);
            book.Changed += Renew;
            Disposed += (s, e) => book.Changed -= Renew;
            Renew();
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        public void Open(bool open) { Opened = open; Renew(); }

        /// <summary>날이 바뀌거나 출결이 들어오면 다시 그린다.</summary>
        public void Renew()
        {
            if (IsDisposed) return;
            Visible = _book.Met;
            int n = _book.Shown().Count;
            if (n == 0) Opened = false;
            _head.Text = _book.Title();
            _rows.Visible = Opened;
            _rows.Build();
            Height = _head.Height + Padding.Vertical + (Opened ? Math.Min(n, 6) * _rows.RowHeight + Px(4) : 0);
            _head.Invalidate();
        }

        internal bool CanOpen => _book.Shown().Count > 0;

        private class Head : Control
        {
            private readonly AttendBar _bar;
            private bool _hot;
            public Head(AttendBar bar)
            {
                _bar = bar;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                BackColor = MemoList.Paper;
                Cursor = Cursors.Hand;
                AccessibleName = "오늘 출결";
            }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hot = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hot = false; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (e.Button == MouseButtons.Left && _bar.CanOpen) _bar.Open(!_bar.Opened); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float u = Height / 34f;
                using (var path = Theme.Rounded(new RectangleF(.5f, .5f, Width - 1.5f, Height - 1.5f), 9 * u))
                using (var b = new SolidBrush(_hot && _bar.CanOpen ? Theme.Hex("#CFE6F7") : Theme.Hex("#DDEEFA"))) g.FillPath(b, path);
                var ink = Theme.Hex("#1D4E72");
                Theme.DrawText(g, Text, Theme.Current, 11, true, new RectangleF(12 * u, 0, Width - 40 * u, Height), ink, StringAlignment.Near);
                if (!_bar.CanOpen) return;
                float x = Width - 20 * u, y = Height / 2f, d = _bar.Opened ? -1 : 1;
                using (var p = new Pen(ink, 2 * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(p, new[] { new PointF(x - 5 * u, y - 2.5f * u * d), new PointF(x, y + 2.5f * u * d), new PointF(x + 5 * u, y - 2.5f * u * d) });
            }
        }

        internal class Rows : ScrollableControl
        {
            private readonly AttendBook _book;
            private List<Attend> _items = new List<Attend>();
            /// <summary>줄에 쓸 글. 메모장은 번호만, [출석] 창은 이름까지.</summary>
            public Func<Attend, string> Label = a => a.Words();
            public int RowHeight => LogicalToDeviceUnits(34);

            public Rows(AttendBook book)
            {
                _book = book;
                AutoScroll = true;
                BackColor = MemoList.Paper;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            public void Build()
            {
                _items = _book.Shown();
                AutoScrollMinSize = new Size(0, _items.Count * RowHeight);
                Invalidate();
            }

            protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(); }
            protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                int i = (e.Y - AutoScrollPosition.Y) / RowHeight;
                if (e.Button == MouseButtons.Left && i >= 0 && i < _items.Count) _book.Toggle(_items[i]);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float u = RowHeight / 34f, w = ClientSize.Width;
                string today = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                for (int i = 0; i < _items.Count; i++)
                {
                    var a = _items[i];
                    float y = i * RowHeight + AutoScrollPosition.Y;
                    if (y > ClientSize.Height || y + RowHeight < 0) continue;
                    var dot = new RectangleF(10 * u, y + 8 * u, 18 * u, 18 * u);
                    using (var b = new SolidBrush(a.Done ? MemoList.Check : MemoList.Field)) g.FillEllipse(b, dot);
                    using (var p = new Pen(MemoList.Check, 1.8f * u)) g.DrawEllipse(p, dot);
                    if (a.Done)
                        using (var p = new Pen(Color.White, 2.2f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(p, new[] { new PointF(dot.X + 4.5f * u, dot.Y + 9.5f * u), new PointF(dot.X + 8 * u, dot.Y + 13 * u), new PointF(dot.X + 13.5f * u, dot.Y + 6 * u) });
                    string when = a.When(today);
                    float side = Theme.DrawLabel(null, when, 9.5f, false, RectangleF.Empty, MemoList.Pale, DeviceDpi) + 14 * u;
                    Theme.DrawText(g, Label(a), Theme.Current, 11, false, new RectangleF(38 * u, y, Math.Max(40, w - 38 * u - side), RowHeight), a.Done ? MemoList.Pale : MemoList.Ink, StringAlignment.Near);
                    Theme.DrawLabel(g, when, 9.5f, false, new RectangleF(w - side, y, side - 6 * u, RowHeight), MemoList.Pale, DeviceDpi);
                    if (a.Done)
                        using (var p = new Pen(MemoList.Pale, 1.2f * u))
                            g.DrawLine(p, 38 * u, y + RowHeight / 2f, 38 * u + Math.Min(w - 38 * u - side, Theme.DrawLabel(null, Label(a), 11, false, RectangleF.Empty, MemoList.Pale, DeviceDpi)), y + RowHeight / 2f);
                }
            }
        }
    }

    /// <summary>
    /// [출석]을 누르면 뜨는 창. 앱은 폰에서 쓴다.
    /// 폰에 아무것도 없거나 명렬이 바뀌었으면 QR을, 다 맞으면 폰에서 온 오늘 출결을 보여 준다.
    /// QR 하나에 우리 반 명렬과 이 컴퓨터의 열쇠가 같이 들어 있다.
    /// </summary>
    public class LinkDialog : Form
    {
        private readonly AttendBook _book;
        private readonly ClassBook _class;
        private readonly SmoothLabel _head = new SmoothLabel { UseCompatibleTextRendering = true }, _say = new SmoothLabel { UseCompatibleTextRendering = true };
        private readonly PictureBox _qr = new PictureBox { SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Color.White };
        private readonly AttendBar.Rows _rows;
        private readonly Timer _look = new Timer { Interval = 3000 };
        private readonly FlowLayoutPanel _row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
        private bool _was, _later, _again;   // 예전에 이어져 있었는지, 명렬은 나중에 옮기기로 했는지, 일부러 QR을 열었는지
        private long _rev;
        private int _ticks;

        public event Action JustMet, OpenClass, OpenHelp;

        public LinkDialog(AttendBook book, ClassBook cls)
        {
            _book = book;
            _class = cls;
            _rows = new AttendBar.Rows(book) { Label = WithName };
            Text = "출석";
            Font = Theme.Body(10);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            _head.Font = Theme.Body(14, true);
            _say.Font = Theme.Body(11);
            Controls.AddRange(new Control[] { _head, _say, _qr, _rows, _row });
            if (!book.On) book.StartLink();
            _was = book.Met;
            _rev = book.PhoneRev;
            Fill();
            book.Changed += Fill;
            cls.Changed += Fill;
            // QR을 찍기를 기다릴 때는 3초마다, 아니면 15초마다 우체통을 본다
            _look.Tick += async (s, e) => { if (_qr.Visible || _ticks++ % 5 == 0) await _book.SyncAsync(); };
            _look.Start();
            if (book.Met) _ = book.SyncAsync();
            Disposed += (s, e) => { _look.Dispose(); book.Changed -= Fill; cls.Changed -= Fill; _qr.Image?.Dispose(); };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        /// <summary>폰 명렬이 이 컴퓨터 명렬과 다른지</summary>
        private bool Stale => _class.Any && _book.PhoneRev != _class.Rev;

        /// <summary>폰은 번호만 보내므로, 이름은 이 컴퓨터의 명렬에서 찾아 붙인다.</summary>
        private string WithName(Attend a)
        {
            var s = a.Class.Length > 0 ? null : _class.All.FirstOrDefault(x => x.No == a.No && x.Here) ?? _class.All.FirstOrDefault(x => x.No == a.No);
            return s == null || s.Name == a.No + "번" ? a.Words() : a.Words().Replace(a.No + "번", a.No + "번 " + s.Name);
        }

        private void Fill()
        {
            if (IsDisposed || !_book.On) return;
            SuspendLayout();
            while (_row.Controls.Count > 0) _row.Controls[0].Dispose();
            if (_book.PhoneRev != _rev) { _rev = _book.PhoneRev; _again = false; }   // 방금 폰이 찍었다
            bool met = _book.Met, qr = !met || _again || Stale && !_later;
            int n = qr ? 0 : _book.Shown().Count;
            _qr.Visible = qr;
            _rows.Visible = n > 0;
            int size = 0;
            if (qr)
            {
                string roster = _class.Any ? _class.PhoneText() : "";
                Bitmap image;
                try { image = Picture(Mailbox.QrText(_book.Secret, roster), Px(roster.Length > 0 ? 480 : 310)); }
                catch (ArgumentException) { roster = ""; image = Picture(Mailbox.QrText(_book.Secret), Px(310)); }   // 학생이 너무 많아 안 들어갈 때
                var old = _qr.Image;
                _qr.Image = image;
                old?.Dispose();
                size = Math.Max(image.Width, Px(310)) + Px(6);
                string who = (_class.Name.Length > 0 ? _class.Name + " " : "") + _class.Here().Count + "명";
                bool full = roster.Length > 0;
                _head.Text = !met ? "폰으로 이 QR을 찍으세요" : "폰 명렬 새로 맞추기";
                _say.Text = !met
                    ? "출석은 폰에서 적어요. 이 QR 하나면 " + (full ? "우리 반 명렬(" + who + ")이 폰에 들어가고, 폰과 이 컴퓨터도 이어져요." : "폰에서 앱이 열리고 이 컴퓨터와 이어져요.")
                      + "\n\n1. 폰 기본 카메라로 찍고, 나온 주소를 누르세요.\n2. 폰에서 [" + (full ? "넣고 잇기" : "잇기") + "]를 누르세요."
                      + (full ? "\n\n이름과 연락처가 들어 있으니 다른 사람에게 보이지 마세요." : "\n\n아래 [우리 반 명렬]에 명렬을 먼저 넣으면 이 QR로 명렬까지 한 번에 넘어가요.")
                    : "우리 반 명렬이 바뀌었으면 폰으로 이 QR을 한 번 찍으세요. 폰 명렬이 컴퓨터와 똑같이(" + who + ") 바뀌어요.\n\n폰에 적어 둔 출결과 체험학습 확인은 그대로 있어요.\n\n이름과 연락처가 들어 있으니 다른 사람에게 보이지 마세요.";
                _say.Text += "\n\n아이폰은 홈 화면에 넣은 앱을 열고 설정 → [컴퓨터와 잇기]에서 찍으세요.";
            }
            else
            {
                _head.Text = n > 0 ? _book.Title() : "오늘 출결 없음";
                _say.Text = n > 0
                    ? "동그라미를 누르면 나이스에 넣은 것으로 표시되고, 폰에도 똑같이 표시돼요."
                    : "폰과 이어져 있어요. 폰의 [오늘 출결]에서 이름을 눌러 적으면 1분 안에 여기와 메모장에 올라와요.";
                if (Stale) _say.Text += "\n폰 명렬이 컴퓨터와 달라요. [폰 명렬 맞추기]를 눌러 주세요.";
            }
            Add("닫기", true, Close);
            if (qr && met) Add("오늘 출결 보기", false, () => { _later = true; _again = false; Fill(); });
            Add("우리 반 명렬", false, () => { TopMost = false; OpenClass?.Invoke(); });
            if (!qr && _class.Any) Add("폰 명렬 맞추기", false, () => { _later = false; _again = true; Fill(); });
            Add("사용법", false, () => { TopMost = false; OpenHelp?.Invoke(); });
            if (met) Add("잇기 바꾸기", false, Change);
            Arrange(qr, n, size);
            ResumeLayout();
            if (met && !_was) { _was = true; if (IsHandleCreated) BeginInvoke(new Action(() => JustMet?.Invoke())); }
        }

        /// <summary>그릴 때와 같은 방식으로 글의 높이를 잰다. 끝줄이 잘리지 않게 조금 넉넉히.</summary>
        private static int Tall(Label l, int room)
        {
            using (var g = l.CreateGraphics())
            {
                g.TextRenderingHint = Theme.TextHint;
                return (int)Math.Ceiling(g.MeasureString(l.Text, l.Font, room - 4).Height + l.Font.GetHeight(g) * .4f);
            }
        }

        /// <summary>글꼴마다 너비가 달라서, 글과 단추의 실제 크기를 재서 놓는다.</summary>
        private void Arrange(bool qr, int n, int size)
        {
            int gap = Px(22), room = Px(qr ? 340 : 520), left = qr ? gap + size + gap : gap, width = left + room + gap;
            _head.SetBounds(left, gap, room, Tall(_head, room));
            int y = _head.Bottom + Px(8);
            if (n > 0)
            {
                _rows.SetBounds(left, y, room, Math.Min(n, 10) * _rows.RowHeight + Px(4));
                _rows.Build();
                y = _rows.Bottom + Px(12);
            }
            _say.SetBounds(left, y, room, Tall(_say, room));
            y = _say.Bottom;
            if (qr) { _qr.SetBounds(gap, gap, size, size); y = Math.Max(y, _qr.Bottom); }
            int wide = width - 2 * gap + Px(4);
            _row.MaximumSize = new Size(wide, 0);
            _row.Location = new Point(gap - Px(4), y + Px(12));
            ClientSize = new Size(width, _row.Top + _row.GetPreferredSize(new Size(wide, 0)).Height + Px(18));
        }

        /// <summary>폰을 바꾸거나 끊는다. 자주 쓰지 않으므로 한 번 더 들어와서 고른다.</summary>
        private async void Change()
        {
            TopMost = false;
            int pick = Dialogs.Ask(this, "폰을 바꿨으면 [다른 폰으로]를 누르고 새 QR을 찍으세요.\n지금 폰과는 끊어지고, 폰에 있는 명렬과 기록은 그대로 있어요.\n\n[잇기 끊기]를 누르면 이 컴퓨터에 온 출결도 지워요.", "취소", "다른 폰으로", "잇기 끊기");
            if (IsDisposed) return;
            TopMost = true;
            if (pick == 1) { _was = false; _book.StartLink(); }
            if (pick == 2) { var done = _book.UnlinkAsync(); Close(); await done; }
        }

        private void Add(string text, bool main, Action run)
        {
            var b = Theme.FlatButton(text, main);
            b.Click += (s, e) => BeginInvoke(run);   // 누른 단추가 다시 그리면서 없어질 수 있다
            _row.Controls.Add(b);
        }

        internal static Bitmap Picture(string text, int room)
        {
            var m = QrCode.Make(text);
            int n = m.GetLength(0), cell = Math.Max(2, room / (n + 8)), size = (n + 8) * cell;
            var bmp = new Bitmap(size, size, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (m[y, x]) g.FillRectangle(Brushes.Black, (x + 4) * cell, (y + 4) * cell, cell, cell);
            }
            return bmp;
        }
    }
}
