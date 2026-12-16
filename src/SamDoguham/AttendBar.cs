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

        private class Rows : ScrollableControl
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

    /// <summary>출석 창. 앱은 폰에서 쓰므로 QR 하나를 띄운다. 폰 카메라로 찍으면 앱이 열리고 이 컴퓨터와도 이어진다.</summary>
    public class LinkDialog : Form
    {
        private readonly AttendBook _book;
        private readonly SmoothLabel _say = new SmoothLabel();
        private readonly PictureBox _qr = new PictureBox { SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Color.White };
        private readonly Timer _look = new Timer { Interval = 3000 };
        private readonly FlowLayoutPanel _row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };

        public event Action JustMet, OpenRoster;
        private bool _was;

        public LinkDialog(AttendBook book)
        {
            _book = book;
            Text = "출석";
            Font = Theme.Body(10);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Px(460), Px(590));
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            _say.SetBounds(Px(24), Px(18), Px(412), Px(112));
            _say.Font = Theme.Body(11);
            _qr.SetBounds(Px(60), Px(138), Px(340), Px(340));
            _row.Location = new Point(Px(22), Px(474));
            Controls.AddRange(new Control[] { _say, _qr, _row });
            if (!book.On) book.StartLink();
            _was = book.Met;
            Fill();
            book.Changed += Fill;
            _look.Tick += async (s, e) => { if (!_book.Met) await _book.SyncAsync(); };
            _look.Start();
            Disposed += (s, e) => { _look.Dispose(); book.Changed -= Fill; _qr.Image?.Dispose(); };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        private void Fill()
        {
            if (IsDisposed || !_book.On) return;
            while (_row.Controls.Count > 0) _row.Controls[0].Dispose();
            _qr.Visible = !_book.Met;
            ClientSize = new Size(Px(460), Px(_book.Met ? 236 : 590));
            _row.Top = Px(_book.Met ? 176 : 530);
            if (_book.Met)
            {
                _say.Text = "폰과 이어져 있어요!\n\n출석은 폰 앱에서 적어요. [오늘 출결]에 적으면 메모장에 저절로 올라오고, 메모장에서 동그라미를 누르면 폰에도 나이스에 넣은 것으로 표시돼요.";
                _say.Height = Px(150);
                Add("닫기", true, Close);
                Roster();
                Add("다른 폰으로", false, () => { if (Sure("지금 폰과는 끊어지고 새 QR이 나와요. 바꿀까요?", "바꾸기")) { _was = false; _book.StartLink(); } });
            }
            else
            {
                _say.Text = "출석은 폰에서 쓰는 앱이에요.\n폰 카메라로 아래 QR을 찍으면 앱이 열리고, 이 컴퓨터의 메모장과도 이어져요.\n(아이폰은 홈 화면에 넣은 앱의 설정 → [컴퓨터 메모장과 잇기]에서 찍어 주세요.)";
                _say.Height = Px(112);
                var old = _qr.Image;
                _qr.Image = Picture(Mailbox.QrText(_book.Secret), _qr.Width);
                old?.Dispose();
                Add("닫기", true, Close);
                Roster();
            }
            if (_book.Met && !_was) { _was = true; BeginInvoke(new Action(() => JustMet?.Invoke())); }
            if (_book.Met) Add("잇기 끊기", false, async () =>
            {
                if (!Sure("폰과 끊고 이 컴퓨터의 출결도 지울까요?\n폰에 있는 기록은 그대로 있어요.", "끊기")) return;
                var done = _book.UnlinkAsync();
                Close();
                await done;
            });
        }

        private void Roster() => Add("엑셀로 명렬 넣기", false, () => OpenRoster?.Invoke());

        private bool Sure(string ask, string yes) { TopMost = false; bool ok = Dialogs.Ask(this, ask, yes, "취소") == 0; TopMost = true; return ok; }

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
