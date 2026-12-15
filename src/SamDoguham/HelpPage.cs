using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 설명서 한 장. 글을 칸마다 Label로 만들지 않고 한 판에 직접 그린다.
    /// Label 수십 개로 만들면 하나씩 나타나는 것이 보여서 깜빡이고, 스크롤도 뚝뚝 끊긴다.
    /// </summary>
    public class HelpPage : Control
    {
        private static readonly Regex LinkLine = new Regex(@"^\[([^\]]+)\]\((https://[^\s)]+)\)$");
        private static readonly Regex StepLine = new Regex(@"^(\d{1,2})\.\s+(.+)$");

        private class Piece { public string Text; public Font Font; public Color Color; public RectangleF Box; public Rectangle Back; }

        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly Font _h1 = Theme.Title(19), _h2 = Theme.Title(13.5f), _body = Theme.Body(10.5f), _bold = Theme.Body(10.5f, true);
        private readonly Action<string> _open;

        public HelpPage(Action<string> open)
        {
            _open = open;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Theme.Surface;
            AccessibleRole = AccessibleRole.Document;
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        /// <summary>설명서를 읽어 자리를 모두 정해 둔다. 실제로 그리는 것은 OnPaint.</summary>
        public void SetPage(string text)
        {
            SuspendLayout();
            while (Controls.Count > 0) Controls[0].Dispose();
            _pieces.Clear();
            AccessibleName = text;

            int left = Px(28), full = Px(530), indent = Px(26), y = Px(20);
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
            {
                g.TextRenderingHint = Theme.TextHint;
                int Tall(string t, Font f, int width) => (int)Math.Ceiling(g.MeasureString(t, f, width).Height);
                void Put(string t, Font f, Color color, int top, int bottom)
                {
                    y += Px(top);
                    int h = Tall(t, f, full);
                    _pieces.Add(new Piece { Text = t, Font = f, Color = color, Box = new RectangleF(left, y, full, h + 1) });
                    y += h + Px(bottom);
                }

                foreach (string raw in text.Split('\n'))
                {
                    string line = raw.Trim().Replace("**", "");
                    if (line.Length == 0) continue;
                    var link = LinkLine.Match(line);
                    var step = StepLine.Match(line);
                    if (line.StartsWith("## ")) Put(line.Substring(3), _h2, Theme.Accent, 18, 5);
                    else if (line.StartsWith("# ")) Put(line.Substring(2), _h1, Theme.Text, 0, 4);
                    else if (link.Success)
                    {
                        string url = link.Groups[2].Value;
                        var b = Theme.FlatButton(link.Groups[1].Value);
                        b.Location = new Point(left, y + Px(5));
                        b.Click += (s, e) => _open(url);
                        Controls.Add(b);
                        y += b.PreferredSize.Height + Px(9);
                    }
                    else if (line.StartsWith("> "))
                    {
                        string tip = line.Substring(2);
                        int side = Px(12), h = Tall(tip, _body, full - side * 2);
                        y += Px(8);
                        _pieces.Add(new Piece
                        {
                            Text = tip, Font = _body, Color = Theme.Notice,
                            Box = new RectangleF(left + side, y + Px(8), full - side * 2, h + 1),
                            Back = new Rectangle(left, y, full, h + Px(16))
                        });
                        y += h + Px(22);
                    }
                    else if (step.Success || line.StartsWith("- "))
                    {
                        string t = step.Success ? step.Groups[2].Value : line.Substring(2);
                        int h = Tall(t, _body, full - indent);
                        y += Px(4);
                        _pieces.Add(new Piece { Text = step.Success ? step.Groups[1].Value + "." : "•", Font = _bold, Color = Theme.Accent, Box = new RectangleF(left, y, Px(40), h + 1) });
                        _pieces.Add(new Piece { Text = t, Font = _body, Color = Theme.Text, Box = new RectangleF(left + indent, y, full - indent, h + 1) });
                        y += h + Px(4);
                    }
                    else Put(line, _body, Theme.SubText, 2, 5);
                }
            }
            Size = new Size(left + full + Px(8), y + Px(24));
            ResumeLayout();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.TextRenderingHint = Theme.TextHint;
            foreach (var p in _pieces)
            {
                // 화면에 보이는 줄만 그린다 (스크롤이 부드러워진다)
                var area = p.Back.IsEmpty ? Rectangle.Round(p.Box) : p.Back;
                if (!area.IntersectsWith(e.ClipRectangle)) continue;
                if (!p.Back.IsEmpty) using (var b = new SolidBrush(Theme.NoticeSoft)) g.FillRectangle(b, p.Back);
                using (var b = new SolidBrush(p.Color)) g.DrawString(p.Text, p.Font, b, p.Box);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) foreach (var f in new[] { _h1, _h2, _body, _bold }) f.Dispose();
        }
    }
}
