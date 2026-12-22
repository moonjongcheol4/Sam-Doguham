using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 색·글꼴·아이콘 그리기. 디자인을 바꾸고 싶으면 이 파일만 고치면 된다.
    /// 바탕은 밝고 차분한 미색, 강조색은 짙은 초록(출석체크 앱과 같은 계열).
    /// </summary>
    public static class Theme
    {
        // ── 색 ────────────────────────────────────────────────
        public static readonly Color Back = Hex("#F3F4F1");        // 전체 바탕
        public static readonly Color Surface = Hex("#FFFFFF");     // 타일·카드
        public static readonly Color Border = Hex("#E1E3DD");      // 테두리
        public static readonly Color Text = Hex("#2B302E");        // 본문 글자
        public static readonly Color SubText = Hex("#5C6360");     // 보조 글자 (바탕 위에서도 대비 4.5:1 이상)
        public static readonly Color Accent = Hex("#2F6F5E");      // 강조 (짙은 초록)
        public static readonly Color AccentSoft = Hex("#E4EFEA");  // 강조 연한 바탕
        public static readonly Color Notice = Hex("#8F4E00");      // 업데이트 있음 (연한 주황 위에서 대비 5.7:1)
        public static readonly Color NoticeSoft = Hex("#FCEFD9");

        public static Color Hex(string h)
        {
            try { return ColorTranslator.FromHtml(h); } catch (Exception) { return Color.SlateGray; }
        }

        // ── 글꼴 ──────────────────────────────────────────────
        // 화면 글자는 모두 설정에서 고른 글꼴(AppFont.cs, exe 안에 내장).
        // 단, 입력칸·폴더 목록처럼 윈도우가 직접 그리는 칸은 내장 글꼴을 못 써서 맑은 고딕(Plain).

        /// <summary>지금 쓰는 글꼴. 바꾸면 한결을 다시 켜서 적용한다.</summary>
        public static AppFont Current { get; private set; } = AppFont.Default;

        /// <summary>프로그램 시작 때 한 번 부른다 (아이콘 세트도 여기서 정한다). 글꼴을 못 올리면 맑은 고딕으로 대신 쓴다.</summary>
        public static void LoadFonts()
        {
            Current = AppFont.Chosen();
            IconSet.Load(AppFont.ReadTheme().icons);
            AppFont.EnsureShared(Current);
        }

        public static string FontName => Current.Usable ? Current.Name : "기본 글꼴";

        /// <summary>글자를 가로·세로 모두 부드럽게 그리는 방식 (SmoothText.cs 참고)</summary>
        public const TextRenderingHint TextHint = TextRenderingHint.AntiAlias;

        private static Font Make(AppFont font, float size, bool bold) => font.Make(size, bold) ?? Plain(size, bold);

        /// <summary>제목용 (굵은 글꼴이 있으면 굵게)</summary>
        public static Font Title(float size) => Make(Current, size, true);

        /// <summary>본문용</summary>
        public static Font Body(float size, bool bold = false) => Make(Current, size, bold);

        /// <summary>글 적는 칸용: 되도록 고른 글꼴로, 안 되면 맑은 고딕</summary>
        public static Font Typing(float size) => Current.MakeForTyping(size) ?? Plain(size);

        /// <summary>
        /// 글자 그리기. 내장 글꼴은 윈도우 기본 글자 그리기(GDI)로는 안 보일 때가 있어서
        /// 그림 그리기 방식(GDI+)으로 직접 그린다.
        /// </summary>
        public static void DrawText(Graphics g, string text, AppFont font, float size, bool bold, RectangleF r, Color color, StringAlignment align)
        {
            using (var f = Make(font, size, bold))
            using (var brush = new SolidBrush(color))
            using (var sf = new StringFormat(StringFormatFlags.NoWrap)
            {
                Alignment = align, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter
            })
            {
                // 글꼴의 줄 높이가 칸보다 크면 글자가 위로 밀리고 잘린다 → 가운데는 그대로 두고 칸을 늘려서 그린다
                float need = f.GetHeight(g) * 1.15f;
                if (r.Height < need) r = new RectangleF(r.X, r.Y - (need - r.Height) / 2, r.Width, need);
                var old = g.TextRenderingHint;
                g.TextRenderingHint = TextHint;
                g.DrawString(text ?? "", f, brush, r, sf);
                g.TextRenderingHint = old;
            }
        }

        /// <summary>
        /// 작은 이름표 글자: 글자의 실제 윤곽을 재서 칸 한가운데에 놓는다 (글꼴마다 위아래 여백이 달라도 치우치지 않게).
        /// 그린 글자의 너비를 돌려준다. g에 null을 주면 재기만 한다.
        /// </summary>
        public static float DrawLabel(Graphics g, string text, float size, bool bold, RectangleF r, Color color, float dpi)
        {
            using (var f = Body(size, bold))
            using (var sf = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
            using (var p = new GraphicsPath(FillMode.Winding))
            using (var model = new GraphicsPath())
            {
                float em = size * dpi / 72;
                p.AddString(text, f.FontFamily, (int)f.Style, em, PointF.Empty, sf);
                model.AddString("할0", f.FontFamily, (int)f.Style, em, PointF.Empty, sf);   // 높이는 늘 같은 글자로 재서 글이 바뀌어도 흔들리지 않게
                var b = p.GetBounds();
                if (g == null) return b.Width;
                var h = model.GetBounds();
                var old = g.TextRenderingHint;
                g.TextRenderingHint = TextHint;
                using (var brush = new SolidBrush(color))
                    g.DrawString(text, f, brush, r.X + (r.Width - b.Width) / 2 - b.X, r.Y + (r.Height - h.Height) / 2 - h.Y, sf);
                g.TextRenderingHint = old;
                return b.Width;
            }
        }

        public static void DrawTitleText(Graphics g, string text, float size, RectangleF r, Color color) =>
            DrawText(g, text, Current, size, true, r, color, StringAlignment.Center);

        private static float _scale;

        /// <summary>윈도우 화면 배율(125%, 150%…)에 맞춘 크기. pt 글꼴이 커지는 만큼 칸도 키운다.
        /// (.NET Framework의 LogicalToDeviceUnits는 app.config가 없으면 배율을 반영하지 않는다.)</summary>
        public static int Px(int n)
        {
            if (_scale == 0)
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) _scale = g.DpiY / 96f;
            return (int)Math.Round(n * _scale);
        }

        public static Font Plain(float size, bool bold = false) =>
            new Font("맑은 고딕", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        /// <summary>
        /// 화면을 멈춰 두고 여러 칸을 바꾼 다음 한 번에 보여 준다 (하나씩 지워지고 나타나는 깜빡임을 없앤다).
        /// 숨은 칸에 쓰면 윈도우가 그 칸을 보이게 바꿔 버리므로 보이는 칸에만 쓴다.
        /// </summary>
        public static void AtOnce(Control c, Action change)
        {
            const int SetRedraw = 0x000B;
            if (!c.IsHandleCreated || !c.Visible || _frozen) { change(); return; }
            _frozen = true;
            SendMessage(c.Handle, SetRedraw, IntPtr.Zero, IntPtr.Zero);
            try { change(); }
            finally
            {
                _frozen = false;
                SendMessage(c.Handle, SetRedraw, new IntPtr(1), IntPtr.Zero);
                c.Invalidate(true);
                c.Update();
            }
        }
        private static bool _frozen;

        /// <summary>한결 모양의 오른쪽 클릭 메뉴</summary>
        public static ContextMenuStrip NewMenu()
        {
            var m = new ContextMenuStrip();
            StyleMenu(m);
            return m;
        }

        /// <summary>
        /// 메뉴를 한결 모양으로 바꾼다 (하위 메뉴에도 쓴다). 항목을 넣기 전에 부른다.
        /// 윈도우는 내장 글꼴의 높이를 잘못 재서 글자 위쪽이 잘리므로, 칸 크기를 직접 정한다.
        /// </summary>
        public static void StyleMenu(ToolStripDropDownMenu m)
        {
            m.Font = Body(10.5f);
            m.Renderer = new ThemedMenuRenderer();
            m.ShowImageMargin = false;
            m.ItemAdded += (s, e) => FitMenu(m);
        }

        private static void FitMenu(ToolStripDropDownMenu m)
        {
            float width = m.LogicalToDeviceUnits(150);
            using (var g = Graphics.FromHwnd(IntPtr.Zero))   // 화면과 같은 배율로 글자 너비를 잰다
                foreach (ToolStripItem item in m.Items)
                    if (!(item is ToolStripSeparator))
                        width = Math.Max(width, g.MeasureString(item.Text, m.Font).Width + m.LogicalToDeviceUnits(ThemedMenuRenderer.Left + ThemedMenuRenderer.Right));
            int tall = Math.Max(m.LogicalToDeviceUnits(32), m.Font.Height + m.LogicalToDeviceUnits(10));
            foreach (ToolStripItem item in m.Items)
            {
                item.AutoSize = false;
                item.Size = new Size((int)Math.Ceiling(width), item is ToolStripSeparator ? m.LogicalToDeviceUnits(9) : item is ToolStripControlHost ? m.LogicalToDeviceUnits(52) : tall);
            }
        }

        // ── 모양 ──────────────────────────────────────────────

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>
        /// 도구 아이콘: 둥근 사각형(도구 색) + 흰 그림.
        /// icon이 "T:품"처럼 시작하면 그 글자를 크게 쓴다.
        /// </summary>
        public static void DrawIcon(Graphics g, RectangleF box, string color, string icon, bool faded = false)
        {
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = Hex(Store.IsColor(color) ? color : "#5B6770");
            if (faded) bg = Color.FromArgb(90, bg);
            using (var path = Rounded(box, box.Width * 0.24f))
            using (var brush = new SolidBrush(bg))
                g.FillPath(brush, path);

            icon = icon ?? "";
            if (icon.StartsWith("T:") && icon.Length > 2)
            {
                using (var f = Title(box.Height * 0.36f))
                using (var white = new SolidBrush(Color.White))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.TextRenderingHint = TextHint;
                    g.DrawString(icon.Substring(2, 1), f, white, new RectangleF(box.X, box.Y + box.Height * 0.04f, box.Width, box.Height), sf);
                }
                g.Restore(state);
                return;
            }

            // 48×48 칸에 그린다고 생각하고 크기를 맞춘다
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(box.Width / 48f, box.Height / 48f);
            using (var pen = new Pen(Color.White, 2.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                void Line(float x, float y, float u, float v) => g.DrawLine(pen, x, y, u, v);
                void Box(float x, float y, float w, float h) => g.DrawRectangle(pen, x, y, w, h);
                void Poly(params PointF[] p) => g.DrawLines(pen, p);
                PointF P(float x, float y) => new PointF(x, y);

                switch (icon)
                {
                    case "qr":
                        Box(13, 13, 8, 8); Box(27, 13, 8, 8); Box(13, 27, 8, 8);
                        Poly(P(27, 27), P(27, 35), P(35, 35), P(35, 29)); break;
                    case "pdf":
                        Poly(P(28, 12), P(15, 12), P(15, 36), P(33, 36), P(33, 17), P(28, 12), P(28, 17), P(33, 17));
                        Line(19, 24, 29, 24); Line(19, 30, 26, 30); break;
                    case "chart":
                        Poly(P(12, 13), P(12, 35), P(36, 35));
                        Line(18, 30, 18, 24); Line(25, 30, 25, 19); Line(32, 30, 32, 14); break;
                    case "check":
                        Box(13, 13, 22, 22); Poly(P(18, 24), P(22, 28), P(30, 19)); break;
                    case "notebook":
                        Box(15, 12, 19, 24); Line(19, 12, 19, 36); Line(23, 19, 30, 19); Line(23, 25, 30, 25); break;
                    case "flask":
                        Poly(P(20, 12), P(28, 12));
                        Poly(P(21, 12), P(21, 22), P(13, 35), P(35, 35), P(27, 22), P(27, 12));
                        Line(17, 29, 31, 29); break;
                    case "folder":
                        Poly(P(12, 16), P(20, 16), P(23, 19), P(36, 19), P(36, 34), P(12, 34), P(12, 16)); break;
                    case "web":
                        g.DrawEllipse(pen, 12, 12, 24, 24); Line(12, 24, 36, 24);
                        g.DrawEllipse(pen, 19, 12, 10, 24); break;
                    case "slides":
                        Box(11, 14, 26, 18); Line(24, 32, 24, 37); Line(18, 37, 30, 37); Poly(P(21, 19), P(21, 27), P(28, 23), P(21, 19)); break;
                    default:
                        Poly(P(28, 12), P(15, 12), P(15, 36), P(33, 36), P(33, 17), P(28, 12));
                        Line(19, 24, 29, 24); Line(19, 30, 29, 30); break;
                }
            }
            g.Restore(state);
        }

        /// <summary>테두리 없는 납작한 버튼</summary>
        public static Button FlatButton(string text, bool primary = false)
        {
            var b = new SmoothButton
            {
                Text = text,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = primary ? Accent : Surface,
                ForeColor = primary ? Color.White : Text,
                Font = Body(10.5f),
                Padding = new Padding(10, 4, 10, 3),
                Margin = new Padding(4, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = primary ? Accent : Border;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = primary ? Hex("#285F50") : AccentSoft;
            return b;
        }
    }
}
