using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace SamDoguham
{
    /// <summary>
    /// 칸에 꽉 차는 큰 글자. 글꼴마다 위아래 여백이 달라 잘리는 일이 없게 글자의 실제 윤곽을 재서 그린다.
    /// 숫자는 모두 같은 너비의 자리에 놓아서, 시간이 바뀌어도 크기와 자리가 흔들리지 않는다.
    /// </summary>
    public static class BigDigits
    {
        private const float Em = 100;
        private static readonly Dictionary<char, RectangleF> Bounds = new Dictionary<char, RectangleF>();

        private static GraphicsPath Shape(char c)
        {
            var p = new GraphicsPath(FillMode.Winding);   // 획이 겹친 자리에 틈이 생기지 않게
            using (var f = Theme.Title(20))
            using (var sf = new StringFormat(StringFormat.GenericTypographic))
                p.AddString(c.ToString(), f.FontFamily, (int)f.Style, Em, PointF.Empty, sf);
            return p;
        }

        private static RectangleF Box(char c)
        {
            if (!Bounds.TryGetValue(c, out var r)) using (var p = Shape(c)) Bounds[c] = r = p.GetBounds();
            return r;
        }

        /// <summary>글자마다 놓일 자리를 구한다. pad는 글자 사이를 더 벌리는 정도.</summary>
        public static RectangleF[] Measure(string text, RectangleF room, float pad = 0) => Fit(text, room, pad, out _, out _);

        private static RectangleF[] Fit(string text, RectangleF room, float pad, out float scale, out float top)
        {
            const string digits = "0123456789";
            float digit = digits.Max(c => Box(c).Width);
            var tall = text.Select(c => char.IsDigit(c) || c == ':' ? digits : c.ToString()).SelectMany(s => s).Distinct().Select(Box).ToArray();
            top = tall.Min(b => b.Top);
            float height = tall.Max(b => b.Bottom) - top, gap = Em * .07f;
            var widths = text.Select(c => char.IsDigit(c) ? digit : Box(c).Width + (c == ':' ? Em * pad * 2 : 0)).ToArray();
            float width = widths.Sum() + gap * (text.Length - 1);
            scale = Math.Min(room.Width / width, room.Height / height);
            float x = room.X + (room.Width - width * scale) / 2, y = room.Y + (room.Height - height * scale) / 2;
            var cells = new RectangleF[text.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new RectangleF(x, y, widths[i] * scale, height * scale);
                x += (widths[i] + gap) * scale;
            }
            return cells;
        }

        public static void Draw(Graphics g, string text, RectangleF room, Color color, float pad = 0)
        {
            if (room.Width < 8 || room.Height < 8) return;
            var cells = Fit(text, room, pad, out float scale, out float top);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(color))
                for (int i = 0; i < text.Length; i++)
                    using (var p = Shape(text[i]))
                    using (var m = new Matrix())
                    {
                        var r = Box(text[i]);
                        m.Translate(cells[i].X + (cells[i].Width - r.Width * scale) / 2 - r.X * scale, cells[i].Y - top * scale);
                        m.Scale(scale, scale);
                        p.Transform(m);
                        g.FillPath(b, p);
                    }
        }
    }
}
