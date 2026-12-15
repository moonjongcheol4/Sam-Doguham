using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>설정 창에서 아이콘 세트를 고르는 칸. 그 세트의 그림을 몇 개 보여 준다.</summary>
    public class IconSetTile : Control
    {
        private static readonly string[] Samples = { "sam", "qr", "pdf", "pumui", "attendance" };
        private readonly IconSet _set;
        private bool _hover;

        public IconSetTile(IconSet set)
        {
            _set = set;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            Size = new Size(LogicalToDeviceUnits(276), LogicalToDeviceUnits(108));
            Margin = new Padding(0, 0, LogicalToDeviceUnits(8), 0);
            AccessibleName = "아이콘 세트: " + set.Name;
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
            bool selected = _set == IconSet.Current;
            using (var path = Theme.Rounded(new RectangleF(1, 1, Width - 3, Height - 3), 10 * s))
            using (var fill = new SolidBrush(selected ? Theme.AccentSoft : Theme.Surface))
            using (var pen = new Pen(selected || _hover || Focused ? Theme.Accent : Theme.Border, (selected ? 2f : 1f) * s))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            float size = 40 * s, gap = 10 * s;
            float x = (Width - Samples.Length * size - (Samples.Length - 1) * gap) / 2f;
            foreach (string id in Samples)
            {
                _set.Draw(g, new RectangleF(x, 12 * s, size, size), id, false);
                x += size + gap;
            }
            Theme.DrawText(g, _set.Name, Theme.Current, 11.5f, true, new RectangleF(0, 57 * s, Width, 24 * s), selected ? Theme.Accent : Theme.Text, StringAlignment.Center);
            Theme.DrawText(g, selected ? "지금 쓰는 아이콘" : _set.Hint, Theme.Current, 9f, false, new RectangleF(0, 81 * s, Width, 20 * s), Theme.SubText, StringAlignment.Center);
        }
    }
}
