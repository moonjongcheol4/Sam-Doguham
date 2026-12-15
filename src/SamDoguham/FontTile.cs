using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>설정 창에서 글꼴을 고르는 칸. 그 글꼴로 직접 써서 보여 준다.</summary>
    public class FontTile : Control
    {
        private readonly AppFont _font;
        private readonly bool _selected;
        private bool _hover;

        public FontTile(AppFont font, bool selected)
        {
            _font = font;
            _selected = selected;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            Size = new Size(LogicalToDeviceUnits(134), LogicalToDeviceUnits(74));
            Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
            AccessibleName = font.Name;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = DeviceDpi / 96f;
            using (var path = Theme.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 10 * s))
            using (var fill = new SolidBrush(_selected ? Theme.AccentSoft : Theme.Surface))
            using (var pen = new Pen(_selected || _hover || Focused ? Theme.Accent : Theme.Border, (_selected ? 2f : 1f) * s))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            Theme.DrawText(g, _font.Name, _font, 13f, true, new RectangleF(0, 10 * s, Width, 28 * s), _selected ? Theme.Accent : Theme.Text, StringAlignment.Center);
            Theme.DrawText(g, !_font.Usable ? "이 PC에서 안 돼요" : _selected ? "지금 쓰는 글꼴" : "가나다 ABC 123", _font, 9.5f, false, new RectangleF(0, 40 * s, Width, 22 * s), Theme.SubText, StringAlignment.Center);
        }
    }
}
