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
                    Theme.DrawText(g, a.Words(), Theme.Current, 11, false, new RectangleF(38 * u, y, Math.Max(40, w - 38 * u - side), RowHeight), a.Done ? MemoList.Pale : MemoList.Ink, StringAlignment.Near);
                    Theme.DrawLabel(g, when, 9.5f, false, new RectangleF(w - side, y, side - 6 * u, RowHeight), MemoList.Pale, DeviceDpi);
                    if (a.Done)
                        using (var p = new Pen(MemoList.Pale, 1.2f * u))
                            g.DrawLine(p, 38 * u, y + RowHeight / 2f, 38 * u + Math.Min(w - 38 * u - side, Theme.DrawLabel(null, a.Words(), 11, false, RectangleF.Empty, MemoList.Pale, DeviceDpi)), y + RowHeight / 2f);
                }
            }
        }
    }

    /// <summary>
    /// [출석]을 누르면 뜨는 창. 앱은 폰에서 쓴다.
    /// 잇기 전에는 폰과 이 컴퓨터를 짝짓는 '잇기 QR'을, 이은 뒤에는 폰에서 온 오늘 출결을 보여 준다.
    /// </summary>
    public class LinkDialog : Form
    {
        private readonly AttendBook _book;
        private readonly SmoothLabel _head = new SmoothLabel { UseCompatibleTextRendering = true }, _say = new SmoothLabel { UseCompatibleTextRendering = true };
        private readonly PictureBox _qr = new PictureBox { SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Color.White };
        private readonly AttendBar.Rows _rows;
        private readonly Timer _look = new Timer { Interval = 3000 };
        private readonly FlowLayoutPanel _row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
        private bool _was;
        private int _ticks;

        public event Action JustMet, OpenRoster, OpenHelp;

        public LinkDialog(AttendBook book)
        {
            _book = book;
            _rows = new AttendBar.Rows(book);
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
            Fill();
            book.Changed += Fill;
            // 잇기를 기다릴 때는 3초마다, 이은 뒤에는 15초마다 우체통을 본다
            _look.Tick += async (s, e) => { if (!_book.Met || _ticks++ % 5 == 0) await _book.SyncAsync(); };
            _look.Start();
            if (book.Met) _ = book.SyncAsync();
            Disposed += (s, e) => { _look.Dispose(); book.Changed -= Fill; _qr.Image?.Dispose(); };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        private void Fill()
        {
            if (IsDisposed || !_book.On) return;
            SuspendLayout();
            while (_row.Controls.Count > 0) _row.Controls[0].Dispose();
            bool met = _book.Met;
            int n = met ? _book.Shown().Count : 0;
            _qr.Visible = !met;
            _rows.Visible = n > 0;
            if (met)
            {
                _head.Text = n > 0 ? _book.Title() : "폰과 이어져 있어요";
                _say.Text = n > 0
                    ? "동그라미를 누르면 나이스에 넣은 것으로 표시되고, 폰에도 똑같이 표시돼요. 이름은 폰에만 있어서 여기에는 번호만 보여요."
                    : "오늘 적은 출결이 아직 없어요. 폰의 [오늘 출결]에서 이름을 눌러 적으면 1분 안에 여기와 메모장에 번호로 올라와요.\n\n폰에 명렬을 아직 안 넣었다면 폰에 번호와 이름을 붙여넣으세요. 엑셀로 있으면 아래 [엑셀로 명렬 넣기]를 누르세요.";
            }
            else
            {
                _head.Text = "폰과 이 컴퓨터 잇기";
                _say.Text = "출석은 폰에서 적어요. 이 QR은 폰과 이 컴퓨터를 짝짓는 [잇기 QR]이에요. 처음 한 번만 찍으면 돼요.\n\n"
                    + "1. 폰 카메라로 QR을 찍으면 앱이 열려요.\n2. 폰에서 [잇기]를 누르세요.\n3. 폰에 번호와 이름을 붙여넣으세요.\n\n"
                    + "명렬은 이 QR로 넘어가지 않아요. 엑셀에 있는 명렬은 아래 [엑셀로 명렬 넣기]에서 나오는 [명렬 QR]을 따로 찍어요.\n\n"
                    + "아이폰은 홈 화면에 넣은 앱을 열고 설정 → [컴퓨터 메모장과 잇기]에서 찍으세요.";
                var old = _qr.Image;
                _qr.Image = Picture(Mailbox.QrText(_book.Secret), Px(310));
                old?.Dispose();
            }
            Add("닫기", true, Close);
            Add("엑셀로 명렬 넣기", false, () => { TopMost = false; OpenRoster?.Invoke(); });
            Add("사용법", false, () => { TopMost = false; OpenHelp?.Invoke(); });
            if (met) Add("잇기 바꾸기", false, Change);
            Arrange(met, n);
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
        private void Arrange(bool met, int n)
        {
            int gap = Px(22), room = Px(met ? 420 : 400), left = met ? gap : gap + Px(310) + gap, width = left + room + gap;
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
            if (!met) { _qr.SetBounds(gap, gap, Px(310), Px(310)); y = Math.Max(y, _qr.Bottom); }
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
