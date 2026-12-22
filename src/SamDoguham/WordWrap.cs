using System;
using System.Collections.Generic;
using System.Drawing;

namespace SamDoguham
{
    /// <summary>어절(띄어쓰기) 단위로 줄을 바꾼다. 윈도우 기본 줄 바꿈은 한글을 글자 중간에서 끊는다.</summary>
    public static class WordWrap
    {
        public static List<string> Lines(Graphics g, string text, Font font, float width)
        {
            var lines = new List<string>();
            string line = "";
            foreach (var word in (text ?? "").Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (Fits(g, next, font, width)) { line = next; continue; }
                if (line.Length > 0) lines.Add(line);
                line = word;
                // 한 어절이 칸보다 길 때만 글자 단위로 끊는다
                while (line.Length > 1 && !Fits(g, line, font, width))
                {
                    int n = line.Length - 1;
                    while (n > 1 && !Fits(g, line.Substring(0, n), font, width)) n--;
                    lines.Add(line.Substring(0, n));
                    line = line.Substring(n);
                }
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }

        private static bool Fits(Graphics g, string s, Font font, float width) => g.MeasureString(s, font).Width <= width;

        /// <summary>여러 줄을 r.Y부터 그리고 다음 y를 돌려준다. g에 그리지 않고 높이만 재려면 paint를 false로.</summary>
        public static float Draw(Graphics g, string text, Font font, Color color, RectangleF r, StringAlignment align, bool paint = true)
        {
            float y = r.Y, h = font.GetHeight(g) * 1.25f;
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Alignment = align })
                foreach (var line in Lines(g, text, font, r.Width))
                {
                    if (paint) g.DrawString(line, font, brush, new RectangleF(r.X, y, r.Width, h + 2), sf);
                    y += h;
                }
            return y;
        }
    }
}
