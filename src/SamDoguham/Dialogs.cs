using System;
using System.Drawing;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 한결 모양의 안내 창.
    /// 윈도우 기본 안내 창(MessageBox)은 글꼴·색을 바꿀 수 없어서 직접 만든다.
    /// </summary>
    public static class Dialogs
    {
        /// <summary>안내 창을 띄우고, 누른 버튼의 번호(0부터)를 돌려준다. 그냥 닫으면 -1.</summary>
        public static int Ask(IWin32Window owner, string message, params string[] buttons)
        {
            using (var f = NewForm("한결"))
            {
                int result = -1;
                int width = f.LogicalToDeviceUnits(440);

                var text = new SmoothLabel
                {
                    Text = message,
                    AutoSize = true,
                    MaximumSize = new Size(width, 0),
                    Font = Theme.Body(11),
                    ForeColor = Theme.Text,
                    Margin = new Padding(0, 0, 0, f.LogicalToDeviceUnits(18))
                };

                var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, WrapContents = false };
                for (int i = buttons.Length - 1; i >= 0; i--)
                {
                    int index = i;
                    var b = Theme.FlatButton(buttons[i], primary: i == 0);
                    b.Click += (s, e) => { result = index; f.Close(); };
                    row.Controls.Add(b);
                    if (i == 0) f.AcceptButton = b;
                }

                var body = new TableLayoutPanel
                {
                    AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                    Padding = new Padding(f.LogicalToDeviceUnits(26), f.LogicalToDeviceUnits(22), f.LogicalToDeviceUnits(22), f.LogicalToDeviceUnits(18)),
                    MinimumSize = new Size(f.LogicalToDeviceUnits(360), 0)
                };
                body.Controls.Add(text);
                body.Controls.Add(row);
                f.Controls.Add(body);
                f.AutoSize = true;
                f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                f.KeyPreview = true;
                f.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) f.Close(); };
                f.ShowDialog(owner);
                return result;
            }
        }

        /// <summary>글자를 한 줄 입력받는다. 취소하면 null.</summary>
        public static string Input(IWin32Window owner, string question, string initial, int maxLength = 40)
        {
            using (var f = NewForm("한결"))
            {
                string result = null;
                var label = new SmoothLabel { Text = question, AutoSize = true, Font = Theme.Body(11), ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 8) };
                var box = new TextBox { Text = initial ?? "", Width = f.LogicalToDeviceUnits(340), Font = Theme.Plain(11), MaxLength = maxLength };
                var row = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 16, 0, 0) };
                var cancel = Theme.FlatButton("취소");
                cancel.Click += (s, e) => f.Close();
                var ok = Theme.FlatButton("확인", primary: true);
                ok.Click += (s, e) => { result = box.Text.Trim(); f.Close(); };
                row.Controls.Add(cancel);
                row.Controls.Add(ok);
                f.AcceptButton = ok;
                f.CancelButton = cancel;

                var body = new TableLayoutPanel
                {
                    AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                    Padding = new Padding(f.LogicalToDeviceUnits(24))
                };
                body.Controls.Add(label);
                body.Controls.Add(box);
                body.Controls.Add(row);
                f.Controls.Add(body);
                f.AutoSize = true;
                f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                f.Shown += (s, e) => { box.Focus(); box.SelectAll(); };
                f.ShowDialog(owner);
                return string.IsNullOrEmpty(result) ? null : result;
            }
        }

        private static Form NewForm(string title) => new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false,
            BackColor = Theme.Surface,
            Font = Theme.Body(10)
        };
    }

    /// <summary>오른쪽 클릭 메뉴를 한결 글꼴·색으로 그린다.</summary>
    public class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        public const int Left = 16, Right = 34;   // 글자 왼쪽·오른쪽 여백 (오른쪽은 ▶ 자리까지)

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item is ToolStripSeparator) return;
            var color = e.Item.Enabled ? Theme.Text : Theme.SubText;
            // e.TextRectangle은 내장 글꼴보다 낮아서 글자가 잘린다. 칸 전체를 쓰고 세로 가운데에 놓는다.
            int left = e.ToolStrip.LogicalToDeviceUnits(Left);
            var room = new RectangleF(left, 0, e.Item.Width - left, e.Item.Height);
            Theme.DrawText(e.Graphics, e.Text, Theme.Current, e.TextFont.SizeInPoints, false, room, color, StringAlignment.Near);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int side = e.ToolStrip.LogicalToDeviceUnits(10);
            using (var p = new Pen(Theme.Border))
                e.Graphics.DrawLine(p, side, e.Item.Height / 2, e.Item.Width - side, e.Item.Height / 2);
        }

        /// <summary>하위 메뉴가 있다는 ▶ 표시</summary>
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            float s = e.Item.Height / 32f, x = e.Item.Width - 18 * s, y = e.Item.Height / 2f;
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var p = new Pen(e.Item.Enabled ? Theme.SubText : Theme.Border, 1.6f * s))
                e.Graphics.DrawLines(p, new[] { new PointF(x, y - 4 * s), new PointF(x + 4 * s, y), new PointF(x, y + 4 * s) });
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            using (var b = new SolidBrush(e.Item.Selected ? Theme.AccentSoft : Theme.Surface))
                e.Graphics.FillRectangle(b, r);
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Surface))
                e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Theme.Border))
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
    }
}
