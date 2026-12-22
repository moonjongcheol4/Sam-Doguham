using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>'학사일정' 탭: 나이스 학사일정 + 구글 캘린더를 한 달력에 보여 준다.</summary>
    public class CalendarPage : Panel
    {
        private const string GoogleId = "gcal";   // 비공개 주소는 인증키처럼 암호화해서 둔다
        private static readonly CultureInfo Ko = new CultureInfo("ko-KR");
        private static readonly Color SchoolColor = Theme.Accent, GoogleColor = Theme.Hex("#2F5FB5"), Red = Theme.Hex("#B8352A"), RestColor = Theme.Hex("#5B6F86");
        /// <summary>빨강은 진짜 공휴일만. 방학·재량휴업일은 차분한 색.</summary>
        private static Color Ink(CalEvent e) => e.Holiday ? Red : e.Rest ? RestColor : e.School ? SchoolColor : GoogleColor;

        private readonly Func<School> _school;
        private readonly Action<string> _open;
        private readonly Canvas _grid, _side;
        private readonly Label _month = new SmoothLabel { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label _info = new SmoothLabel { Dock = DockStyle.Bottom, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Button _connect, _export, _hide, _auto;
        private readonly Timer _timer = new Timer { Interval = 10000 };   // 10초마다 때가 됐는지만 본다
        private static readonly int[] AutoChoices = { 1, 5, 10, 30, 0 };
        private int _autoMinutes;
        private bool _loading;
        internal Action<int> SaveAuto;
        private readonly List<Tuple<Rectangle, CalEvent>> _rows = new List<Tuple<Rectangle, CalEvent>>();   // 오른쪽 목록에서 누를 수 있는 칸
        private bool _hideMine, _busy;
        internal Action<bool> SaveHide;
        private readonly ToolTip _tip = new ToolTip();

        // 화면 시험에서는 인터넷 대신 가짜 자료를 넣는다
        internal Func<DateTime, DateTime, Task<List<Neis.SchoolEvent>>> LoadSchool;
        internal Func<Task<string>> LoadGoogle;

        private DateTime _shown = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private DateTime _picked = DateTime.Today;
        private List<CalEvent> _events = new List<CalEvent>();
        private DateTime _loadedAt = DateTime.MinValue;
        private DateTime? _readAt;   // 마지막으로 잘 읽은 때 (화면에 보여 준다)
        private string ReadAt => _readAt == null ? "" : _readAt.Value.ToString(_readAt.Value.Date == DateTime.Today ? "tt h:mm" : "M월 d일 tt h:mm", Ko);
        private int _turn;

        public CalendarPage(Func<School> school, Action<string> open, bool hideMine = false, int autoMinutes = 5)
        {
            _hideMine = hideMine;
            _autoMinutes = autoMinutes;
            _school = school;
            _open = open;
            LoadSchool = (from, to) => Neis.ScheduleAsync(_school(), from, to, KeyVault.Get(KeyVault.Neis));
            LoadGoogle = FetchGoogleAsync;

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(0, Px(6), 0, Px(6)) };   // 창이 좁으면 두 줄로
            var prev = Theme.FlatButton("◀");
            var next = Theme.FlatButton("▶");
            var today = Theme.FlatButton("오늘");
            prev.Click += (s, e) => Turn(-1);
            next.Click += (s, e) => Turn(1);
            today.Click += (s, e) => Pick(DateTime.Today);
            prev.AccessibleName = "지난달";
            next.AccessibleName = "다음 달";
            _month.Font = Theme.Title(14);
            _month.Size = new Size(Px(140), Px(32));
            _month.Margin = new Padding(Px(4), 0, Px(4), 0);
            var add = Theme.FlatButton("일정 추가", true);
            add.Margin = new Padding(Px(16), 0, 0, 0);
            add.Click += (s, e) => AddEvent(_picked);
            _connect = Theme.FlatButton("구글 캘린더 연결");
            _connect.Click += async (s, e) => await ConnectAsync();
            _export = Theme.FlatButton("학사일정 파일 저장");
            _export.Click += async (s, e) => await ExportAsync();
            _hide = Theme.FlatButton("내 일정 숨기기");
            _tip.SetToolTip(_hide, "교실 화면에 띄울 때: 학사일정만 보여요");
            _hide.Click += (s, e) => { _hideMine = !_hideMine; SaveHide?.Invoke(_hideMine); Draw(); };
            var reload = Theme.FlatButton("새로고침");
            reload.Click += async (s, e) => await ReloadAsync();
            _auto = Theme.FlatButton(AutoLabel(_autoMinutes));
            _tip.SetToolTip(_auto, "이 탭을 켜 두면 스스로 새로고침하는 간격");
            var menu = new ContextMenuStrip { Font = Theme.Body(10) };
            foreach (int m in AutoChoices)
            {
                int minutes = m;
                menu.Items.Add(new ToolStripMenuItem(m == 0 ? "끄기" : m + "분마다", null, (s, e) => SetAuto(minutes)) { Tag = m });
            }
            menu.Opening += (s, e) => { foreach (ToolStripMenuItem i in menu.Items) i.Checked = (int)i.Tag == _autoMinutes; };
            _auto.Click += (s, e) => menu.Show(_auto, 0, _auto.Height);
            _timer.Tick += async (s, e) => await AutoTickAsync();
            _timer.Start();
            Disposed += (s, e) => { _timer.Dispose(); menu.Dispose(); };
            bar.Controls.AddRange(new Control[] { prev, _month, next, today, add, _connect, _export, _hide, reload, _auto });

            _info.Height = Px(28);
            _info.ForeColor = Theme.SubText;
            _info.Font = Theme.Body(9.5f);
            _info.AutoEllipsis = true;

            _side = new Canvas(PaintSide) { Dock = DockStyle.Right, Width = Px(230), AutoScroll = true };
            var gap = new Panel { Dock = DockStyle.Right, Width = Px(10) };
            _side.MouseDown += async (s, e) =>
            {
                var hit = _rows.FirstOrDefault(r => r.Item1.Contains(e.Location));
                if (hit != null && e.Button == MouseButtons.Left) await EditEventAsync(hit.Item2);
            };
            _side.MouseMove += (s, e) => _side.Cursor = _rows.Any(r => r.Item1.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            _grid = new Canvas(PaintGrid) { Dock = DockStyle.Fill, TabStop = true };
            _grid.AccessibleName = "달력";
            _grid.MouseDown += (s, e) => { var d = DayAt(e.Location); if (d != null) { _grid.Focus(); Pick(d.Value); } };
            _grid.MouseDoubleClick += (s, e) => { var d = DayAt(e.Location); if (d != null && e.Button == MouseButtons.Left) AddEvent(d.Value); };
            _grid.Arrow += key => Pick(_picked.AddDays(key == Keys.Left ? -1 : key == Keys.Right ? 1 : key == Keys.Up ? -7 : 7));

            Controls.Add(_grid);
            Controls.Add(gap);
            Controls.Add(_side);
            Controls.Add(_info);
            Controls.Add(bar);
            Draw();
        }

        private static int Px(int n) => Theme.Px(n);

        private class Canvas : Panel
        {
            private readonly Action<Canvas, Graphics> _paint;
            public event Action<Keys> Arrow;
            public Canvas(Action<Canvas, Graphics> paint)
            {
                _paint = paint;
                DoubleBuffered = true;
                ResizeRedraw = true;
                SetStyle(ControlStyles.Selectable, true);
                BackColor = Theme.Surface;
            }
            protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); _paint(this, e.Graphics); }
            protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(); }
            protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }
            protected override bool IsInputKey(Keys key) => key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(key);
            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) Arrow?.Invoke(e.KeyCode);
            }
        }

        // ── 읽기 ───────────────────────────────────────────────

        /// <summary>탭을 볼 때: 읽은 지 5분이 넘었으면 다시 읽는다.</summary>
        public async void Wake()
        {
            if (DateTime.Now - _loadedAt > TimeSpan.FromMinutes(5)) await ReloadAsync();
        }

        private static string AutoLabel(int minutes) => minutes <= 0 ? "자동: 끔" : "자동: " + minutes + "분";

        private void SetAuto(int minutes)
        {
            _autoMinutes = minutes;
            _auto.Text = AutoLabel(minutes);
            SaveAuto?.Invoke(minutes);
        }

        /// <summary>켜 둔 채 정해진 시간이 지나면 조용히 새로고침한다. 안 보이거나 창을 내렸으면 쉰다.</summary>
        internal async Task AutoTickAsync()
        {
            var form = FindForm();
            if (_autoMinutes <= 0 || _loading || !Visible || form == null || form.WindowState == FormWindowState.Minimized) return;
            if (DateTime.Now - _loadedAt < TimeSpan.FromMinutes(_autoMinutes)) return;
            await ReloadAsync(true);
        }

        private DateTime GridStart => _shown.AddDays(-(int)_shown.DayOfWeek);

        /// <param name="quiet">자동 새로고침: 화면 글을 건드리지 않고, 실패하면 보이던 일정을 그대로 둔다.</param>
        public async Task ReloadAsync(bool quiet = false)
        {
            int turn = ++_turn;
            _loading = true;
            DateTime from = GridStart, to = from.AddDays(42);
            _loadedAt = DateTime.Now;
            if (!quiet) _info.Text = "일정을 읽는 중…";
            var list = new List<CalEvent>();
            var notes = new List<string>();

            try
            {
                foreach (var e in await LoadSchool(from, to.AddDays(-1)))
                    list.Add(new CalEvent { Start = e.Date, End = e.Date.AddDays(1), AllDay = true, Title = e.Name, School = true, Holiday = e.Holiday, Rest = e.Rest });
            }
            catch (Exception ex) { notes.Add("학사일정: " + MainForm.Friendly(ex, "가져오지 못했어요.")); }

            bool linked = false;
            bool direct = GoogleLink.Linked;
            try
            {
                string ics = direct ? null : await LoadGoogle();
                if (direct) { linked = true; list.AddRange(await GoogleLink.ListAsync(from, to)); }
                else if (ics != null) { linked = true; list.AddRange(CalendarData.Read(ics, from, to)); }
                else notes.Add("내 일정도 보려면 [구글 캘린더 연결]을 눌러 주세요.");
            }
            catch (Exception ex) { notes.Add("구글 캘린더: " + MainForm.Friendly(ex, "가져오지 못했어요.")); }

            if (turn != _turn || IsDisposed) return;   // 그사이 다른 달로 넘겼다
            _loading = false;
            // "연결해 주세요" 안내는 실패가 아니다
            if (quiet && notes.Any(n => n.StartsWith("학사일정:") || n.StartsWith("구글 캘린더:")))
            {
                _info.Text = "자동 새로고침을 못 했어요." + (_readAt == null ? "" : " 보이는 일정은 " + ReadAt + "에 읽은 것이에요.");
                _tip.SetToolTip(_info, string.Join("\n", notes));
                return;
            }
            _events = list.OrderByDescending(e => e.Holiday).ThenByDescending(e => e.School).ThenByDescending(e => e.AllDay).ThenBy(e => e.Start).ToList();
            _connect.Text = linked || direct ? "연결 바꾸기" : "구글 캘린더 연결";
            _export.Text = direct ? "학사일정 구글에 넣기" : "학사일정 파일 저장";
            _tip.SetToolTip(_export, direct ? "올해 학사일정을 구글의 '학사일정 (한결)' 캘린더에 넣기 (폰에서도 보여요)" : "올해 학사일정을 파일로 저장해서 구글 캘린더에 가져오기");
            bool failed = notes.Any(n => n.StartsWith("학사일정:") || n.StartsWith("구글 캘린더:"));
            if (!failed) _readAt = DateTime.Now;
            string words = notes.Count > 0 ? string.Join("  ·  ", notes).Replace("\n", " ") : "초록: 학사일정 · 회색: 방학·휴업일 · 파랑: 구글 캘린더 · 날짜를 두 번 누르면 일정 추가";
            _info.Text = failed ? words : "마지막 새로고침 " + ReadAt + "  ·  " + words;
            _tip.SetToolTip(_info, _info.Text);
            Draw();
        }

        private static async Task<string> FetchGoogleAsync()
        {
            string url = KeyVault.Get(GoogleId);
            if (url.Length == 0) return null;
            return await DownloadAsync(url);
        }

        private static readonly HttpClient Http = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate, UseCookies = false
        }) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 20 * 1024 * 1024 };

        private static async Task<string> DownloadAsync(string url)
        {
            if (!CalendarData.IsSecretAddress(url)) throw new ToolboxException("구글 캘린더 비공개 주소가 아니에요.");
            using (var res = await Http.GetAsync(url))
            {
                if (!res.IsSuccessStatusCode) throw new ToolboxException("주소가 더 이상 맞지 않아요. [연결 바꾸기]에서 다시 붙여 넣어 주세요.");
                return Encoding.UTF8.GetString(await res.Content.ReadAsByteArrayAsync());
            }
        }

        // ── 움직이기 ───────────────────────────────────────────

        private async void Turn(int months)
        {
            _shown = _shown.AddMonths(months);
            _picked = _shown.Year == DateTime.Today.Year && _shown.Month == DateTime.Today.Month ? DateTime.Today : _shown;
            _events = new List<CalEvent>();
            Draw();
            await ReloadAsync();
        }

        public async void Pick(DateTime day)
        {
            _picked = day.Date;
            bool other = day.Year != _shown.Year || day.Month != _shown.Month;
            if (other) { _shown = new DateTime(day.Year, day.Month, 1); _events = new List<CalEvent>(); }
            _side.AutoScrollPosition = Point.Empty;
            Draw();
            if (other) await ReloadAsync();
        }

        private void Draw()
        {
            _month.Text = _shown.ToString("yyyy년 M월", Ko);
            _hide.Text = _hideMine ? "내 일정 보이기" : "내 일정 숨기기";
            _grid.Invalidate();
            _side.Invalidate();
        }

        private IEnumerable<CalEvent> On(DateTime day) => _events.Where(e => (e.School || !_hideMine) && e.On(day));

        private int HeadHeight => Px(28);
        private int Weeks => ((int)_shown.DayOfWeek + DateTime.DaysInMonth(_shown.Year, _shown.Month) + 6) / 7;

        private Rectangle Cell(int i)
        {
            float w = (_grid.ClientSize.Width - 1) / 7f, h = (_grid.ClientSize.Height - 1 - HeadHeight) / (float)Weeks;
            int x = (int)(i % 7 * w), y = HeadHeight + (int)(i / 7 * h);
            return new Rectangle(x, y, (int)((i % 7 + 1) * w) - x, HeadHeight + (int)((i / 7 + 1) * h) - y);
        }

        internal DateTime? DayAt(Point p)
        {
            for (int i = 0; i < Weeks * 7; i++) if (Cell(i).Contains(p)) return GridStart.AddDays(i);
            return null;
        }

        private void PaintGrid(Canvas c, Graphics g)
        {
            g.TextRenderingHint = Theme.TextHint;
            float w = c.ClientSize.Width / 7f;
            string[] week = { "일", "월", "화", "수", "목", "금", "토" };
            for (int i = 0; i < 7; i++)
                Theme.DrawTitleText(g, week[i], 10, new RectangleF(i * w, 0, w, HeadHeight), i == 0 ? Red : i == 6 ? GoogleColor : Theme.SubText);

            using (var num = Theme.Body(10))
            using (var item = Theme.Body(9))
            using (var line = new Pen(Theme.Border))
            using (var sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
                for (int i = 0; i < Weeks * 7; i++)
                {
                    var r = Cell(i);
                    var day = GridStart.AddDays(i);
                    bool mine = day.Month == _shown.Month;
                    var here = On(day).ToList();
                    if (day == _picked) using (var b = new SolidBrush(Theme.AccentSoft)) g.FillRectangle(b, r);
                    g.DrawRectangle(line, r);

                    if (day == DateTime.Today)
                        using (var b = new SolidBrush(Theme.Accent))
                        {
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            g.FillEllipse(b, r.X + Px(3), r.Y + Px(3), Px(22), Px(22));
                            g.SmoothingMode = SmoothingMode.Default;
                        }
                    Color color = day == DateTime.Today ? Color.White
                        : !mine ? Theme.Hex("#A8ADA9")
                        : day.DayOfWeek == DayOfWeek.Sunday || here.Any(e => e.Holiday) ? Red : Theme.Text;
                    using (var b = new SolidBrush(color))
                    using (var mid = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(day.Day.ToString(), num, b, new RectangleF(r.X + Px(3), r.Y + Px(4), Px(22), Px(22)), mid);

                    int tall = (int)Math.Ceiling(item.GetHeight(g)) + Px(3);
                    int fit = Math.Max(0, (r.Height - Px(28)) / tall);
                    // 칸이 낮아 한 줄만 들어가면 첫 일정 뒤에 +숫자를 붙인다
                    bool tight = fit == 1 && here.Count > 1;
                    int show = here.Count <= fit ? here.Count : tight ? 1 : Math.Max(0, fit - 1);
                    int y = r.Y + Px(27);
                    for (int k = 0; k < show; k++, y += tall)
                    {
                        var e = here[k];
                        var at = new Rectangle(r.X + Px(3), y, r.Width - Px(6), tall - Px(1));
                        Color ink = Ink(e);
                        using (var back = new SolidBrush(Color.FromArgb(mine ? e.Rest ? 22 : 34 : 16, ink))) g.FillRectangle(back, at);
                        string label = tight ? "+" + (here.Count - 1) + " " + e.Title : e.Title;
                        using (var b = new SolidBrush(mine ? ink : Color.FromArgb(120, ink))) g.DrawString(label, item, b, at, sf);
                    }
                    // 칸이 더 낮으면 날짜 오른쪽에 이름을 적는다 (창 크기가 달라도 늘 이름이 보이게)
                    if (fit == 0 && here.Count > 0)
                    {
                        var e = here[0];
                        var at = new Rectangle(r.X + Px(26), r.Y + Px(4), r.Width - Px(27), Px(22));
                        string label = here.Count > 1 ? "+" + (here.Count - 1) + " " + e.Title : e.Title;
                        // 자리가 모자라면 숫자 대신 이름을 살리고, 더 있다는 것은 구석의 점으로 알린다
                        if (here.Count > 1 && g.MeasureString(label, item).Width > at.Width)
                        {
                            label = e.Title;
                            g.SmoothingMode = SmoothingMode.AntiAlias;
                            using (var b = new SolidBrush(Theme.SubText)) g.FillEllipse(b, r.Right - Px(7), r.Y + Px(3), Px(4), Px(4));
                            g.SmoothingMode = SmoothingMode.Default;
                        }
                        using (var small = Theme.Body(g.MeasureString(label, item).Width > at.Width ? 8 : 9))
                        using (var b = new SolidBrush(mine ? Ink(e) : Color.FromArgb(120, Ink(e))))
                        using (var cut = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.Character, LineAlignment = StringAlignment.Center })
                            g.DrawString(label, small, b, at, cut);
                    }
                    else if (here.Count > show && !tight)
                        using (var b = new SolidBrush(Theme.SubText)) g.DrawString("+" + (here.Count - show) + "개", item, b, r.X + Px(3), y);
                }
        }

        private void PaintSide(Canvas c, Graphics g)
        {
            g.TextRenderingHint = Theme.TextHint;
            float pad = Px(12), width = c.ClientSize.Width - pad * 2, y = c.AutoScrollPosition.Y + Px(12), top = c.AutoScrollPosition.Y;
            using (var head = Theme.Title(12))
            using (var small = Theme.Body(9))
            using (var body = Theme.Body(10.5f))
            {
                y = WordWrap.Draw(g, _picked.ToString("M월 d일 (ddd)", Ko), head, Theme.Text, new RectangleF(pad, y, width, 0), StringAlignment.Near) + Px(8);
                var here = On(_picked).ToList();
                _rows.Clear();
                if (here.Count == 0) y = WordWrap.Draw(g, "일정이 없어요.", body, Theme.SubText, new RectangleF(pad, y, width, 0), StringAlignment.Near);
                foreach (var e in here)
                {
                    Color ink = Ink(e);
                    string when = e.School ? "학사일정" : e.AllDay ? "하루 종일"
                        : e.Start.ToString("tt h:mm", Ko) + (e.End > e.Start ? " ~ " + e.End.ToString("tt h:mm", Ko) : "");
                    float from = y;
                    y = WordWrap.Draw(g, when, small, ink, new RectangleF(pad + Px(9), y, width - Px(9), 0), StringAlignment.Near);
                    y = WordWrap.Draw(g, e.Title, body, Theme.Text, new RectangleF(pad + Px(9), y, width - Px(9), 0), StringAlignment.Near);
                    using (var b = new SolidBrush(ink)) g.FillRectangle(b, pad, from + Px(2), Px(3), y - from - Px(4));
                    if (!e.School && e.Id != null)
                    {
                        y = WordWrap.Draw(g, e.Repeats ? "반복 일정 · 구글에서 고쳐요" : "눌러서 고치기·지우기", small, Theme.SubText, new RectangleF(pad + Px(9), y, width - Px(9), 0), StringAlignment.Near);
                        _rows.Add(Tuple.Create(Rectangle.FromLTRB((int)pad, (int)from, (int)(pad + width), (int)y), e));
                    }
                    y += Px(10);
                }
            }
            var size = new Size(0, (int)(y - top) + Px(12));
            if (c.AutoScrollMinSize != size) c.BeginInvoke(new Action(() => c.AutoScrollMinSize = size));
        }

        // ── 일정 추가·연결·내보내기 ────────────────────────────

        private async void AddEvent(DateTime day)
        {
            bool direct = GoogleLink.Linked;
            using (var d = new EventDialog(day))
            {
                if (direct) d.UseDirect(GoogleLink.AddAsync);
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (direct)
                {
                    _picked = d.Data.Start.Date;
                    _shown = new DateTime(_picked.Year, _picked.Month, 1);
                    Draw();
                    await ReloadAsync();
                    if (_hideMine) _info.Text = "구글에 저장했어요. 지금은 [내 일정 숨기기] 상태라 달력에는 안 보여요.";
                    return;
                }
                _open(d.Url);
                _info.Text = "구글 캘린더 화면에서 [저장]을 누른 다음, 여기로 돌아와 [새로고침]을 눌러 주세요.";
                _loadedAt = DateTime.MinValue;
            }
        }

        private async Task EditEventAsync(CalEvent e)
        {
            if (e.Repeats) { Dialogs.Ask(FindForm(), "반복 일정은 실수로 전부 바뀔 수 있어서\n구글 캘린더에서 고쳐 주세요.", "확인"); return; }
            using (var d = new EventDialog(e.Start.Date))
            {
                d.Load(e, data => GoogleLink.ChangeAsync(e.Id, data), () => GoogleLink.RemoveAsync(e.Id));
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                await ReloadAsync();
            }
        }

        private async Task ConnectAsync()
        {
            if (GoogleLink.Linked)
            {
                int c = Dialogs.Ask(FindForm(), "구글 캘린더와 바로 연동돼 있어요.", "다른 컴퓨터 연결", "다시 설정", "연결 끊기", "취소");
                if (c == 0)
                {
                    if (Dialogs.Ask(FindForm(), "연결 코드를 복사해서 다른 컴퓨터의\n[구글 캘린더 연결] → [바로 저장] 칸에 붙여 넣어요.\n\n이 코드는 비밀번호와 같아요.\n나만 보는 곳으로 옮기고, 옮긴 뒤에는 지워 주세요.", "연결 코드 복사", "취소") != 0) return;
                    try { Clipboard.SetText(GoogleLink.PairCode()); _info.Text = "연결 코드를 복사했어요."; }
                    catch (Exception) { _info.Text = "복사하지 못했어요. 다시 눌러 주세요."; }
                }
                else if (c == 2)
                {
                    try { GoogleLink.Disconnect(); } catch (Exception) { _info.Text = "연결을 끊지 못했어요."; return; }
                    await ReloadAsync();
                }
                else if (c == 1) await SetupDirectAsync();
                return;
            }
            int how = Dialogs.Ask(FindForm(), "어떻게 연결할까요?\n\n바로 저장: 한결에서 추가·수정·삭제하면\n구글에 바로 반영돼요. (처음 설정 5분쯤)\n\n보기만: 구글 일정을 보여 주기만 해요.",
                "바로 저장 (추천)", "보기만", "취소");
            if (how == 0) { await SetupDirectAsync(); return; }
            if (how != 1) return;

            bool linked = KeyVault.Has(GoogleId);
            if (linked)
            {
                int a = Dialogs.Ask(FindForm(), "구글 캘린더가 연결돼 있어요.", "주소 바꾸기", "연결 끊기", "취소");
                if (a == 1)
                {
                    try { KeyVault.Remove(GoogleId); } catch (Exception) { _info.Text = "연결을 끊지 못했어요."; return; }
                    await ReloadAsync();
                }
                if (a != 0) return;
            }
            else if (Dialogs.Ask(FindForm(),
                "컴퓨터에서 구글 캘린더를 열고 이 순서로 주소를 복사해 주세요.\n\n" +
                "① 오른쪽 위 톱니바퀴 → [설정]\n② 왼쪽에서 내 캘린더 이름 누르기\n③ 아래쪽 '캘린더 통합'의 '비공개 주소(iCal 형식)' 복사\n\n" +
                "이 주소를 아는 사람은 내 일정을 볼 수 있어요.\n남에게 보여 주지 마세요. 이 컴퓨터에만 암호화해서 저장해요.",
                "주소 넣기", "취소") != 0) return;

            string url = Dialogs.Input(FindForm(), "비공개 주소를 붙여 넣어 주세요.", "", 400);
            if (url == null) return;
            url = url.Trim();
            if (!CalendarData.IsSecretAddress(url))
            {
                Dialogs.Ask(FindForm(), "비공개 주소가 아닌 것 같아요.\nhttps://calendar.google.com/calendar/ical/ 로 시작하고\n.ics 로 끝나야 해요.", "확인");
                return;
            }
            try { KeyVault.Set(GoogleId, url); }
            catch (Exception) { _info.Text = "주소를 저장하지 못했어요."; return; }
            await ReloadAsync();
        }

        private async Task SetupDirectAsync()
        {
            using (var d = new GoogleLinkDialog(_open))
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
            await ReloadAsync();
        }

        private async Task ExportAsync()
        {
            if (_busy) return;
            _busy = true;
            _export.Enabled = false;
            try { await ExportCoreAsync(); }
            finally { _busy = false; _export.Enabled = true; }
        }

        private async Task ExportCoreAsync()
        {
            // 학년도: 3월 ~ 다음 해 2월
            int year = _shown.Month >= 3 ? _shown.Year : _shown.Year - 1;
            _info.Text = year + "학년도 학사일정을 모으는 중…";
            try
            {
                var events = await LoadSchool(new DateTime(year, 3, 1), new DateTime(year + 1, 3, 1).AddDays(-1));
                if (events.Count == 0) { _info.Text = year + "학년도 학사일정이 아직 나이스에 없어요."; return; }
                if (GoogleLink.Linked)
                {
                    if (Dialogs.Ask(FindForm(), $"{year}학년도 학사일정 {events.Count}개를\n구글의 '학사일정 (한결)' 캘린더에 넣을까요?\n\n이미 넣은 것은 건너뛰어요.", "넣기", "취소") != 0) { _info.Text = ""; return; }
                    _info.Text = "구글에 넣는 중… (1분 정도 걸릴 수 있어요)";
                    var done = await GoogleLink.SchoolAsync(events);
                    _info.Text = $"새로 {done.Item1}개를 넣었어요. 이미 있던 {done.Item2}개는 건너뛰었어요.";
                    return;
                }
                using (var d = new SaveFileDialog { Filter = "캘린더 파일 (*.ics)|*.ics", FileName = year + "학년도 학사일정.ics" })
                {
                    if (d.ShowDialog(FindForm()) != DialogResult.OK) { _info.Text = ""; return; }
                    File.WriteAllText(d.FileName, CalendarData.Export(events, _school()?.Code ?? "school"), new UTF8Encoding(false));
                }
                _info.Text = $"{events.Count}개를 저장했어요.";
                if (Dialogs.Ask(FindForm(), $"학사일정 {events.Count}개를 파일로 저장했어요.\n\n구글 캘린더의 [설정] → [가져오기 및 내보내기]에서\n이 파일을 고르면 폰에서도 보여요.\n\n'학사일정' 캘린더를 새로 만들어 거기에 넣으면\n나중에 통째로 지우기 쉬워요.\n\n가져온 뒤에는 달력에 같은 일정이\n두 번(초록·파랑) 보이는 게 정상이에요.",
                    "가져오기 화면 열기", "나중에") == 0) _open("https://calendar.google.com/calendar/r/settings/export");
            }
            catch (Exception ex) { _info.Text = MainForm.Friendly(ex, GoogleLink.Linked ? "구글에 넣지 못했어요." : "내보내지 못했어요.").Replace("\n", " "); }
        }
    }

    /// <summary>일정 적는 창. [구글 캘린더에서 저장하기]를 누르면 채워진 화면 주소를 돌려준다.</summary>
    public class EventDialog : Form
    {
        internal readonly TextBox TitleBox = new TextBox { MaxLength = 60 };
        internal readonly TextBox Memo = new TextBox { MaxLength = 120, Multiline = true, ScrollBars = ScrollBars.Vertical };
        internal readonly DateTimePicker Day = new DateTimePicker { Format = DateTimePickerFormat.Short };
        internal readonly CheckBox AllDay = new CheckBox { Text = "하루 종일", Checked = true, AutoSize = true };
        internal readonly DateTimePicker From = Clock(9), To = Clock(10);
        private readonly Label _warn = new SmoothLabel { AutoSize = true, ForeColor = Theme.Notice };

        public string Url { get; private set; }
        public EventData Data { get; private set; }
        private Func<EventData, Task> _send;
        private Func<Task> _remove;
        private readonly Button _ok = Theme.FlatButton("구글 캘린더에서 저장하기", true);
        internal readonly Button Delete = Theme.FlatButton("삭제");
        private bool _sending;

        /// <summary>바로 연동: 창에서 바로 구글에 보낸다. 실패하면 창이 남아 적은 것이 안 사라진다.</summary>
        public void UseDirect(Func<EventData, Task> send) { _send = send; _ok.Text = "저장"; }

        /// <summary>이미 있는 일정 고치기·지우기</summary>
        public void Load(CalEvent e, Func<EventData, Task> change, Func<Task> remove)
        {
            UseDirect(change);
            _remove = remove;
            Text = "일정 고치기";
            Delete.Visible = true;
            TitleBox.MaxLength = Math.Max(60, e.Title.Length);
            Memo.MaxLength = Math.Max(120, e.Memo.Length);
            TitleBox.Text = e.Title;
            Memo.Text = e.Memo;
            AllDay.Checked = e.AllDay;
            if (!e.AllDay) { From.Value = DateTime.Today + e.Start.TimeOfDay; To.Value = DateTime.Today + e.End.TimeOfDay; }
            // 여러 날짜에 걸친 일정은 여기서 고치면 하루로 줄어들 수 있어서 지우기만
            if (e.End > (e.AllDay ? e.Start.AddDays(1) : e.Start.Date.AddDays(1)))
            {
                _ok.Enabled = false;
                _warn.Text = "여러 날짜 일정은 구글에서 고쳐요.";
            }
        }

        private async Task SendAsync(Func<Task> work, string doing)
        {
            _sending = true;
            bool could = _ok.Enabled;
            _ok.Enabled = Delete.Enabled = false;
            _warn.Text = doing;
            try
            {
                await work();
                _sending = false;
                if (!IsDisposed) DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                _sending = false;
                if (IsDisposed) return;
                _warn.Text = MainForm.Friendly(ex, "구글에 보내지 못했어요.").Replace("\n", " ");
                _ok.Enabled = could;
                Delete.Enabled = true;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_sending) e.Cancel = true;   // 보내는 중에는 닫지 않는다 (두 번 저장하지 않게)
            base.OnFormClosing(e);
        }

        private static DateTimePicker Clock(int hour) => new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Value = DateTime.Today.AddHours(hour)
        };

        public EventDialog(DateTime day)
        {
            Text = "일정 추가";
            Font = Theme.Body(10);
            BackColor = Theme.Back;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(Px(420), Px(330));
            Day.Value = day;

            void Put(Control c, int x, int y, int w, int h = 0)
            {
                c.SetBounds(Px(x), Px(y), Px(w), h > 0 ? Px(h) : c.Height);
                Controls.Add(c);
            }
            void Caption(string t, int y) { Controls.Add(new SmoothLabel { Text = t, AutoSize = true, Location = new Point(Px(18), Px(y)) }); }

            TitleBox.Font = Memo.Font = Theme.Plain(11);
            Caption("제목", 20); Put(TitleBox, 80, 17, 320);
            Caption("날짜", 60); Put(Day, 80, 57, 160); Put(AllDay, 260, 58, 120);
            Caption("시간", 100); Put(From, 80, 97, 90); Put(To, 200, 97, 90);
            Controls.Add(new SmoothLabel { Text = "~", AutoSize = true, Location = new Point(Px(178), Px(100)) });
            Caption("메모", 140); Put(Memo, 80, 137, 320, 90);
            _warn.Location = new Point(Px(80), Px(234));
            Controls.Add(_warn);

            void Enable() { From.Enabled = To.Enabled = !AllDay.Checked; }
            AllDay.CheckedChanged += (s, e) => Enable();
            Enable();

            var cancel = Theme.FlatButton("취소");
            cancel.DialogResult = DialogResult.Cancel;
            _ok.Click += (s, e) => Accept();
            Delete.Visible = false;
            Delete.Click += async (s, e) =>
            {
                if (Dialogs.Ask(this, "이 일정을 구글 캘린더에서 지울까요?\n폰에서도 사라져요.", "지우기", "취소") == 0)
                    await SendAsync(_remove, "지우는 중…");
            };
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            row.Controls.Add(cancel);
            row.Controls.Add(_ok);
            row.Controls.Add(Delete);
            Put(row, 18, 270, 384, 44);
            CancelButton = cancel;
            Shown += (s, e) => TitleBox.Focus();
            TitleBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; BeginInvoke(new Action(() => { if (_ok.Enabled) Accept(); })); } };
        }

        private static int Px(int n) => Theme.Px(n);

        internal bool Accept()
        {
            string title = TitleBox.Text.Trim();
            if (_sending) return false;
            if (title.Length == 0) { _warn.Text = "제목을 적어 주세요."; return false; }
            var date = Day.Value.Date;
            var start = date + From.Value.TimeOfDay;
            var end = date + To.Value.TimeOfDay;
            if (!AllDay.Checked && end <= start) { _warn.Text = "끝나는 시간이 시작보다 뒤여야 해요."; return false; }
            Data = new EventData { Title = title, Memo = Memo.Text.Trim(), AllDay = AllDay.Checked, Start = AllDay.Checked ? date : start, End = AllDay.Checked ? date : end };
            if (_send != null) { var sending = SendAsync(() => _send(Data), "저장하는 중…"); return true; }
            Url = AllDay.Checked ? CalendarData.AddUrl(title, date, date, true, Memo.Text) : CalendarData.AddUrl(title, start, end, false, Memo.Text);
            DialogResult = DialogResult.OK;
            return true;
        }
    }
}
