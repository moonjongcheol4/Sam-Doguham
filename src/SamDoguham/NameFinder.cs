using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>이름 몇 글자, 초성, 학번으로 학생을 찾는다. 한글을 치는 중간(김잇 → 김이서)에도 걸리게 한다.</summary>
    public static class NameSearch
    {
        private const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        private static readonly string[] Jong = { "", "ㄱ", "ㄲ", "ㄳ", "ㄴ", "ㄵ", "ㄶ", "ㄷ", "ㄹ", "ㄺ", "ㄻ", "ㄼ", "ㄽ", "ㄾ", "ㄿ", "ㅀ", "ㅁ", "ㅂ", "ㅄ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
        private static readonly Dictionary<string, string> Split = new Dictionary<string, string>
            { ["ㄳ"] = "ㄱㅅ", ["ㄵ"] = "ㄴㅈ", ["ㄶ"] = "ㄴㅎ", ["ㄺ"] = "ㄹㄱ", ["ㄻ"] = "ㄹㅁ", ["ㄼ"] = "ㄹㅂ", ["ㄽ"] = "ㄹㅅ", ["ㄾ"] = "ㄹㅌ", ["ㄿ"] = "ㄹㅍ", ["ㅀ"] = "ㄹㅎ", ["ㅄ"] = "ㅂㅅ" };

        private static bool Syllable(char c) => c >= '가' && c <= '힣';
        private static char First(char c) => Syllable(c) ? Cho[(c - '가') / 588] : c;

        /// <summary>다 치지 않은 마지막 글자: 받침이 없으면 받침이 있는 글자에도 맞는다 (서 → 석).</summary>
        private static bool Fits(char typed, char real, bool last)
        {
            if (typed == real) return true;
            if (Cho.IndexOf(typed) >= 0) return First(real) == typed;
            return last && Syllable(typed) && Syllable(real) && (typed - '가') % 28 == 0 && (typed - '가') / 28 == (real - '가') / 28;
        }

        private static int At(string name, string q)
        {
            for (int i = 0; i + q.Length <= name.Length; i++)
            {
                int k = 0;
                while (k < q.Length && Fits(q[k], name[i + k], k == q.Length - 1)) k++;
                if (k == q.Length) return i;
            }
            return -1;
        }

        /// <summary>친 글자 그대로와, 마지막 받침이 다음 글자의 첫소리일 때(김잇 = 김이+ㅅ)를 함께 본다.</summary>
        private static IEnumerable<string> Readings(string q)
        {
            yield return q;
            char c = q[q.Length - 1];
            if (!Syllable(c) || (c - '가') % 28 == 0) yield break;
            string tail = Jong[(c - '가') % 28], head = q.Substring(0, q.Length - 1);
            char open = (char)(c - (c - '가') % 28);
            if (Split.TryGetValue(tail, out string two)) yield return head + (char)(open + Array.IndexOf(Jong, two.Substring(0, 1))) + two[1];
            else yield return head + open + tail;
        }

        public static List<RosterReader.Pupil> Find(IEnumerable<RosterReader.Pupil> all, string text, int most = 8)
        {
            string q = new string((text ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
            if (q.Length == 0) return new List<RosterReader.Pupil>();
            if (q.All(char.IsDigit))
                return all.Where(p => p.N > 0).Where(p => Id(p, false).StartsWith(q) || Id(p, true).StartsWith(q)).Take(most).ToList();
            var ways = Readings(q).ToList();
            return all.Select(p =>
                {
                    string n = p.Name.Replace(" ", "");
                    // 앞에서 맞은 이름부터, 그중에서는 친 글자와 똑같은 이름부터
                    int best = ways.Select((w, i) => { int at = At(n, w); return at < 0 ? 99 : at * 2 + (string.CompareOrdinal(n, at, w, 0, w.Length) == 0 ? 0 : 1) + i; }).Min();
                    return new { p, score = n == q ? -1 : best };
                })
                .Where(x => x.score < 99).OrderBy(x => x.score).ThenBy(x => x.p.G).ThenBy(x => x.p.C).ThenBy(x => x.p.N).Take(most).Select(x => x.p).ToList();
        }

        public static string Id(RosterReader.Pupil p, bool longer) => p.G + (longer ? p.C.ToString("00") : p.C.ToString()) + p.N.ToString("00");

        public static readonly string[] Shapes = { "2학년 3반 14번 김이서", "2-3 김이서", "김이서(2-3)", "2314 김이서", "20314 김이서", "김이서", "엑셀 칸 나누기: 2 | 3 | 14 | 김이서" };

        public static string Room(RosterReader.Pupil p) => p.N > 0 ? $"{p.G}학년 {p.C}반 {p.N}번" : p.G > 0 && p.C > 0 ? $"{p.G}학년 {p.C}반" : "";

        public static string Shape(RosterReader.Pupil p, int shape)
        {
            // 학년·반·번호를 모르는 학생은 아는 것만 (엑셀은 이름이 제 칸에 가게)
            if (p.N == 0 && shape != 5) return shape == 6 ? $"{(p.G > 0 ? p.G + "" : "")}\t{(p.C > 0 ? p.C + "" : "")}\t\t{p.Name}" : p.G > 0 && p.C > 0 && shape < 3 ? (shape == 0 ? Room(p) + " " + p.Name : shape == 1 ? $"{p.G}-{p.C} {p.Name}" : $"{p.Name}({p.G}-{p.C})") : p.Name;
            switch (shape)
            {
                case 1: return $"{p.G}-{p.C} {p.Name}";
                case 2: return $"{p.Name}({p.G}-{p.C})";
                case 3: return Id(p, false) + " " + p.Name;
                case 4: return Id(p, true) + " " + p.Name;
                case 5: return p.Name;
                case 6: return $"{p.G}\t{p.C}\t{p.N}\t{p.Name}";
                default: return $"{p.G}학년 {p.C}반 {p.N}번 {p.Name}";
            }
        }
    }

    /// <summary>어느 프로그램에 있든 듣는 단축키 하나</summary>
    public class HotKey : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr window, int id, uint mods, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr window, int id);
        private const int WM_HOTKEY = 0x0312;
        private const uint Ctrl = 2, Alt = 1, Shift = 4, NoRepeat = 0x4000;

        public static readonly string[] Names = { "Ctrl + Shift + F", "Ctrl + Alt + F", "Ctrl + Alt + 스페이스", "Alt + F1", "쓰지 않기" };
        private static readonly uint[,] Keys = { { Ctrl | Shift, 0x46 }, { Ctrl | Alt, 0x46 }, { Ctrl | Alt, 0x20 }, { Alt, 0x70 } };

        private readonly Action _pressed;
        /// <summary>다른 프로그램이 이미 쓰는 단축키면 false</summary>
        public bool Works { get; private set; }

        public HotKey(Action pressed) { _pressed = pressed; CreateHandle(new CreateParams()); }

        public void Use(int which)
        {
            UnregisterHotKey(Handle, 1);
            Works = which >= 0 && which < Keys.GetLength(0) && RegisterHotKey(Handle, 1, Keys[which, 0] | NoRepeat, Keys[which, 1]);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY) _pressed();
            else base.WndProc(ref m);
        }

        public void Dispose() { if (Handle == IntPtr.Zero) return; UnregisterHotKey(Handle, 1); DestroyHandle(); }
    }

    /// <summary>빠른 학생 검색 창. 단축키로 떠서, 고르면 복사하고 바로 사라진다. 다른 곳을 눌러도 사라진다.</summary>
    public class FinderForm : Form
    {
        private readonly UserSettings _settings;
        private readonly Func<bool> _save;
        private readonly NameBox _box;
        private readonly Canvas _list;
        private readonly Button _shape;
        private readonly SmoothLabel _hint;
        private readonly Timer _bye = new Timer { Interval = 700 };
        private List<RosterReader.Pupil> _all = new List<RosterReader.Pupil>(), _hits = new List<RosterReader.Pupil>();
        private int _cur;
        private bool _menuOpen;
        internal Action OpenRoster;
        internal Func<List<RosterReader.Pupil>> Load = PassDesk.Pupils;
        internal Func<string, bool> Copy = PutOnClipboard;

        private class Canvas : Panel { public Canvas() { DoubleBuffered = true; ResizeRedraw = true; } }

        /// <summary>한글을 치는 중인 글자까지 알려 주는 칸</summary>
        private class NameBox : TextBox
        {
            [DllImport("imm32.dll")] private static extern IntPtr ImmGetContext(IntPtr window);
            [DllImport("imm32.dll")] private static extern bool ImmReleaseContext(IntPtr window, IntPtr context);
            [DllImport("imm32.dll", CharSet = CharSet.Unicode)] private static extern int ImmGetCompositionString(IntPtr context, int what, byte[] buffer, int length);
            private const int WM_IME_COMPOSITION = 0x010F, WM_IME_ENDCOMPOSITION = 0x010E, GCS_COMPSTR = 8;
            public event Action Typed;
            private string _making = "";

            /// <summary>칸에 적힌 글 + 아직 치는 중인 글자 (칸에 이미 보이면 한 번만)</summary>
            public string Now
            {
                get
                {
                    if (_making.Length == 0) return Text;
                    int at = Math.Min(SelectionStart, Text.Length);
                    bool shown = string.CompareOrdinal(Text, at, _making, 0, _making.Length) == 0 || (at >= _making.Length && string.CompareOrdinal(Text, at - _making.Length, _making, 0, _making.Length) == 0);
                    return shown ? Text : Text.Insert(at, _making);
                }
            }

            protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Typed?.Invoke(); }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != WM_IME_COMPOSITION && m.Msg != WM_IME_ENDCOMPOSITION) return;
                _making = m.Msg == WM_IME_ENDCOMPOSITION ? "" : Making();
                Typed?.Invoke();
            }

            private string Making()
            {
                IntPtr c = ImmGetContext(Handle);
                if (c == IntPtr.Zero) return "";
                try
                {
                    var b = new byte[64];
                    int n = ImmGetCompositionString(c, GCS_COMPSTR, b, b.Length);
                    return n > 0 ? Encoding.Unicode.GetString(b, 0, Math.Min(n, b.Length)) : "";
                }
                finally { ImmReleaseContext(Handle, c); }
            }

            // Enter·Esc에서 '띵' 소리가 나지 않게
            protected override void OnKeyPress(KeyPressEventArgs e) { if (e.KeyChar == '\r' || e.KeyChar == '\n' || e.KeyChar == 27) e.Handled = true; base.OnKeyPress(e); }
        }

        public FinderForm(UserSettings settings, Func<bool> save)
        {
            _settings = settings;
            _save = save;
            Text = "빠른 학생 검색";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;
            BackColor = Theme.Surface;
            Font = Theme.Body(10);
            Width = Px(480);
            Padding = new Padding(1);

            var top = new Panel { Dock = DockStyle.Top, Height = Px(58), BackColor = Theme.Surface, Padding = new Padding(Px(18), Px(14), Px(18), 0) };
            _box = new NameBox { Dock = DockStyle.Top, BorderStyle = BorderStyle.None, Font = Theme.Typing(17), BackColor = Theme.Surface, ForeColor = Theme.Text, MaxLength = 20, ImeMode = ImeMode.Hangul, AccessibleName = "학생 이름" };
            top.Controls.Add(_box);
            _list = new Canvas { Dock = DockStyle.Fill, BackColor = Theme.Surface, Cursor = Cursors.Hand };
            var foot = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Px(48), WrapContents = false, BackColor = Theme.Back, Padding = new Padding(Px(12), Px(6), 0, 0) };
            _shape = Theme.FlatButton("");
            _shape.TabStop = false;
            _shape.Click += (s, e) => ShapeMenu();
            _hint = new SmoothLabel { AutoSize = true, ForeColor = Theme.SubText, Margin = new Padding(Px(8), Px(9), 0, 0) };
            foot.Controls.Add(_shape);
            foot.Controls.Add(_hint);
            Controls.Add(_list);
            Controls.Add(top);
            Controls.Add(foot);

            _box.Typed += Look;
            _list.Paint += (s, e) => DrawList(e.Graphics);
            _list.MouseMove += (s, e) => { int i = e.Y / RowHeight; if (i != _cur && i >= 0 && i < _hits.Count) { _cur = i; _list.Invalidate(); } };
            _list.MouseClick += (s, e) => { if (_all.Count == 0) { Hide(); OpenRoster?.Invoke(); return; } int i = e.Y / RowHeight; if (e.Button == MouseButtons.Left && i < _hits.Count) { _cur = i; Choose(); } };
            _bye.Tick += (s, e) => { _bye.Stop(); Hide(); };
            Paint += (s, e) => { using (var p = new Pen(Theme.Accent)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
            Deactivate += (s, e) => { if (!_menuOpen) Hide(); };
            FormClosing += (s, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
            Disposed += (s, e) => _bye.Dispose();
        }

        private static int Px(int n) => Theme.Px(n);
        private static int RowHeight => Px(38);

        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ClassStyle |= 0x20000; p.ExStyle |= 0x80; return p; } }

        protected override void WndProc(ref Message m) { base.WndProc(ref m); Awake.Keep(this, ref m); }

        /// <summary>단축키를 눌렀을 때. 떠 있으면 닫는다.</summary>
        public void Toggle()
        {
            if (Visible && !_bye.Enabled) { Hide(); return; }
            _bye.Stop();
            try { _all = Load(); } catch (Exception) { _all = new List<RosterReader.Pupil>(); }
            _box.Text = "";
            _hits.Clear();
            Say(null);
            _shape.Text = "모양 바꾸기";
            var room = Screen.FromPoint(Cursor.Position).WorkingArea;
            Fit();
            Location = new Point(room.Left + (room.Width - Width) / 2, room.Top + room.Height / 5);
            Show();
            Activate();
            _box.Focus();
        }

        private void Say(string done)
        {
            _hint.Text = done ?? "Enter: " + (_settings.NameShape == 6 ? "엑셀 칸 나누기" : NameSearch.Shapes[Math.Max(0, Math.Min(5, _settings.NameShape))]) + " 복사";
            _hint.ForeColor = done == null ? Theme.SubText : Theme.Accent;
        }

        private void Look()
        {
            _hits = NameSearch.Find(_all, _box.Now);
            _cur = 0;
            Fit();
        }

        private void Fit()
        {
            int rows = _hits.Count > 0 ? _hits.Count * RowHeight : _all.Count == 0 || _box.Now.Trim().Length > 0 ? RowHeight : 0;
            Height = Px(58) + rows + Px(48) + 2 + (rows > 0 ? Px(6) : 0);
            _list.Invalidate();
        }

        private void DrawList(Graphics g)
        {
            g.TextRenderingHint = Theme.TextHint;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var big = Theme.Title(12.5f))
            using (var small = Theme.Body(10.5f))
            using (var ink = new SolidBrush(Theme.Text))
            using (var sub = new SolidBrush(Theme.SubText))
            using (var soft = new SolidBrush(Theme.AccentSoft))
            using (var mid = new StringFormat { LineAlignment = StringAlignment.Center })
            using (var right = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Far })
            {
                int w = _list.Width, pad = Px(18);
                if (_hits.Count == 0)
                {
                    g.DrawString(_all.Count == 0 ? "넣은 학생이 없어요. 여기를 눌러 학생 명단을 넣어 주세요." : "그런 이름이 없어요.", small, sub, new RectangleF(pad, 0, w - pad * 2, RowHeight), mid);
                    return;
                }
                for (int i = 0; i < _hits.Count; i++)
                {
                    var r = new RectangleF(pad, i * RowHeight, w - pad * 2, RowHeight);
                    if (i == _cur) using (var path = Theme.Rounded(new RectangleF(Px(8), r.Y, w - Px(16), RowHeight), Px(8))) g.FillPath(soft, path);
                    g.DrawString(_hits[i].Name, big, ink, r, mid);
                    g.DrawString(NameSearch.Room(_hits[i]), small, sub, r, right);
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            switch (key)
            {
                case Keys.Escape: Hide(); return true;
                case Keys.Down: Step(1); return true;
                case Keys.Up: Step(-1); return true;
                case Keys.Enter: Choose(); return true;
            }
            return base.ProcessCmdKey(ref msg, key);
        }

        private void Step(int d) { if (_hits.Count == 0) return; _cur = (_cur + d + _hits.Count) % _hits.Count; _list.Invalidate(); }

        internal void Choose()
        {
            if (_cur >= _hits.Count) return;
            bool ok = Copy(NameSearch.Shape(_hits[_cur], _settings.NameShape));
            Say(ok ? _hits[_cur].Name + " 복사했어요. 붙여 넣으세요" : "복사하지 못했어요. 한 번 더 눌러 주세요.");
            if (ok) _bye.Start();
        }

        private static bool PutOnClipboard(string text)
        {
            try { Clipboard.SetDataObject(text, true, 5, 50); return true; }   // 다른 프로그램이 잡고 있으면 조금 기다린다
            catch (ExternalException) { return false; }
        }

        private void ShapeMenu()
        {
            var m = Theme.NewMenu();
            for (int i = 0; i < NameSearch.Shapes.Length; i++)
            {
                int which = i;
                var item = new ToolStripMenuItem(NameSearch.Shapes[i]) { Checked = i == _settings.NameShape };
                item.Click += (s, e) => { _settings.NameShape = which; _save(); Say(null); };
                m.Items.Add(item);
            }
            _menuOpen = true;
            m.Closed += (s, e) => { _menuOpen = false; BeginInvoke(new Action(() => { m.Dispose(); if (Visible) { Activate(); _box.Focus(); } })); };
            m.Show(_shape, new Point(0, _shape.Height));
        }
    }
}
