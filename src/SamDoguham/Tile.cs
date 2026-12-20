using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 아이콘 타일 하나 (흰 카드 + 아이콘 + 이름 + 하는 일 + 상태).
    /// 클릭하면 Activate, 오른쪽 클릭하면 Menu가 열린다.
    /// </summary>
    public class Tile : Control
    {
        public string Title { get; set; } = "";
        public string Caption { get; set; } = ""; // 하는 일 (이름 아래 작은 글씨)
        public string Status { get; set; } = "";  // 설치하기, 업데이트 있음처럼 할 일이 있을 때만
        public string ToolColor { get; set; } = "#5B6770";
        public string Icon { get; set; } = "";
        public string ToolId { get; set; } = ""; // 공식 도구면 id (아이콘 세트에서 그림을 찾는다)
        public bool Highlight { get; set; }     // 업데이트 있음 등 눈에 띄게
        public bool Faded { get; set; }         // 숨긴 도구(편집 중), 준비 중
        public bool IsAddButton { get; set; }   // "+ 추가" 타일

        public event EventHandler Activate;
        public ContextMenuStrip Menu { get; set; }

        /// <summary>끌어서 옮길 때 쓰는 이름표 ("tool:qr", "sc:3"). 비어 있으면 끌 수 없음.</summary>
        public string DragKey { get; set; }
        public event EventHandler DragStart;

        /// <summary>끌어 온 타일을 놓으면 들어갈 자리인지 (초록 바탕으로 보여 준다)</summary>
        public bool DropHere { get => _dropHere; set { _dropHere = value; Invalidate(); } }
        private bool _dropHere;

        private bool _hover;
        private bool _pressed, _dragged;
        private Point _down;

        public Tile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Margin = new Padding(6);
        }

        /// <summary>화면 배율(DPI)에 맞춰 크기를 정한다.</summary>
        public void FitSize() => Size = new Size(LogicalToDeviceUnits(156), LogicalToDeviceUnits(158));

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        /// <summary>마우스로 누르고 있는 중인지 (밖으로 끌어 나가면 풀린다)</summary>
        private bool PressedLook => _pressed && !_dragged && _inside;
        private bool _inside;

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _dragged = false;
            _pressed = e.Button == MouseButtons.Left;
            _inside = true;
            _down = e.Location;
            Invalidate();   // 누르는 순간 바로 눌린 모양을 보여 준다 (실행은 손을 뗄 때)
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool inside = ClientRectangle.Contains(e.Location);
            if (_pressed && inside != _inside) { _inside = inside; Invalidate(); }   // 누른 채 밖으로 나가면 눌린 모양을 푼다
            if (!_pressed || DragKey == null || e.Button != MouseButtons.Left) return;
            var drag = SystemInformation.DragSize;
            if (Math.Abs(e.X - _down.X) > drag.Width || Math.Abs(e.Y - _down.Y) > drag.Height)
            {
                _pressed = false;
                _dragged = true;
                Invalidate();   // 끌었으면 클릭(실행)으로 치지 않는다
                DragStart?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _pressed = false;
            Invalidate();
            if (_dragged) { _dragged = false; return; }
            if (!ClientRectangle.Contains(e.Location)) return;
            if (e.Button == MouseButtons.Left) Activate?.Invoke(this, EventArgs.Empty);
            else if (e.Button == MouseButtons.Right && Menu != null) Menu.Show(this, e.Location);
        }

        // 키보드로도 쓸 수 있게 (Tab으로 이동, Enter로 실행)
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) Activate?.Invoke(this, EventArgs.Empty);
            if (e.KeyCode == Keys.Apps && Menu != null) Menu.Show(this, new Point(Width / 2, Height / 2));
        }

        /// <summary>글이 한 줄에 다 보이는 글자 크기 (길면 least까지 조금씩 줄인다)</summary>
        private static float Fit(Graphics g, string text, Func<float, Font> font, float size, float least, float room)
        {
            for (; size > least; size -= 0.5f)
                using (var f = font(size))
                    if (g.MeasureString(text ?? "", f).Width <= room) break;
            return size;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            var card = new RectangleF(1, 1, Width - 3, Height - 3);
            bool down = PressedLook;
            if (down) card.Inflate(-3 * s, -3 * s);   // 누른 동안 살짝 작아진다 (애플 버튼처럼)

            // 카드
            using (var path = Theme.Rounded(card, 14 * s))
            {
                using (var fill = new SolidBrush(_dropHere || down ? Theme.AccentSoft : IsAddButton ? Theme.Back : Theme.Surface))
                    g.FillPath(fill, path);
                Color edge = _hover || Focused || _dropHere ? Theme.Accent : (Highlight ? Theme.Notice : Theme.Border);
                using (var pen = new Pen(edge, (_hover || Focused || Highlight || _dropHere ? 1.6f : 1f) * s))
                {
                    if (IsAddButton) pen.DashStyle = DashStyle.Dash;
                    g.DrawPath(pen, path);
                }
            }
            // 키보드(Tab)로 고른 타일은 안쪽에 링을 하나 더 그려서 마우스를 올린 것과 구별한다
            if (Focused)
            {
                var ring = RectangleF.Inflate(card, -4 * s, -4 * s);
                using (var path = Theme.Rounded(ring, 11 * s))
                using (var pen = new Pen(Color.FromArgb(150, Theme.Accent), 2f * s))
                    g.DrawPath(pen, path);
            }

            // 이름 아래 두 줄(하는 일, 상태) 중 하나만 있으면 전체를 조금 내려 가운데에 놓는다
            bool both = !string.IsNullOrEmpty(Caption) && !string.IsNullOrEmpty(Status);
            float top = (both ? 13 : 21) * s;
            float iconSize = 54 * s;
            var iconBox = new RectangleF((Width - iconSize) / 2f, top, iconSize, iconSize);
            if (IsAddButton)
            {
                Theme.DrawTitleText(g, "+", 26, iconBox, Theme.Accent);
            }
            else
            {
                if (!IconSet.Current.Draw(g, iconBox, ToolId, Faded))
                    Theme.DrawIcon(g, iconBox, ToolColor, Icon, Faded);
            }

            // 이름
            g.TextRenderingHint = Theme.TextHint;
            var nameRect = new RectangleF(6 * s, top + 60 * s, Width - 12 * s, 26 * s);
            Theme.DrawTitleText(g, Title, Fit(g, Title, Theme.Title, 12.5f, 11, nameRect.Width), nameRect, Faded ? Theme.SubText : Theme.Text);

            // 하는 일
            float next = top + 87 * s;
            if (!string.IsNullOrEmpty(Caption))
            {
                var capRect = new RectangleF(4 * s, next, Width - 8 * s, 20 * s);
                Theme.DrawText(g, Caption, Theme.Current, Fit(g, Caption, x => Theme.Body(x), 9.5f, 9, capRect.Width), false, capRect, Theme.SubText, StringAlignment.Center);
                next += 23 * s;
            }

            // 상태 한 줄 (업데이트 있음이면 색 띠)
            if (!string.IsNullOrEmpty(Status))
            {
                float textWidth;
                using (var f = Theme.Body(9f)) textWidth = g.MeasureString(Status, f).Width;
                int w = Math.Min((int)textWidth + (int)(14 * s), Width - (int)(12 * s));
                var chip = new Rectangle((Width - w) / 2, (int)next, w, (int)(22 * s));
                if (Highlight)
                {
                    using (var path = Theme.Rounded(chip, 11 * s))
                    using (var b = new SolidBrush(Theme.NoticeSoft))
                        g.FillPath(b, path);
                }
                if (Highlight) UpdateBadge.Draw(g, new RectangleF(Width - 30 * s, 8 * s, 20 * s, 20 * s), "1", 9f);
                Theme.DrawText(g, Status, Theme.Current, 9f, false, chip, Highlight ? Theme.Notice : both ? Theme.Accent : Theme.SubText, StringAlignment.Center);
            }
        }
    }
}
