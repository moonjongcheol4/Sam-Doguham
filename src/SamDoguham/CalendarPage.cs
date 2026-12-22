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
        private static readonly Color SchoolColor = Theme.Accent, GoogleColor = Theme.Hex("#2F5FB5"), Red = Theme.Hex("#B8352A");

        private readonly Func<School> _school;
        private readonly Action<string> _open;
        private readonly Canvas _grid, _side;
        private readonly Label _month = new SmoothLabel { AutoSize = false, TextAlign = ContentAlignment.MiddleCenter };
        private readonly Label _info = new SmoothLabel { Dock = DockStyle.Bottom, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Button _connect;
        private readonly ToolTip _tip = new ToolTip();

        // 화면 시험에서는 인터넷 대신 가짜 자료를 넣는다
        internal Func<DateTime, DateTime, Task<List<Neis.SchoolEvent>>> LoadSchool;
        internal Func<Task<string>> LoadGoogle;

        private DateTime _shown = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        private DateTime _picked = DateTime.Today;
        private List<CalEvent> _events = new List<CalEvent>();
        private DateTime _loadedAt = DateTime.MinValue;
        private int _turn;

        public CalendarPage(Func<School> school, Action<string> open)
        {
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
            var export = Theme.FlatButton("폰으로 내보내기");
            export.Click += async (s, e) => await ExportAsync();
            _tip.SetToolTip(export, "올해 학사일정을 파일로 저장해서 구글 캘린더에 가져오기");
            var reload = Theme.FlatButton("다시 읽기");
            reload.Click += async (s, e) => await ReloadAsync();
            bar.Controls.AddRange(new Control[] { prev, _month, next, today, add, _connect, export, reload });

            _info.Height = Px(28);
            _info.ForeColor = Theme.SubText;
            _info.Font = Theme.Body(9.5f);
            _info.AutoEllipsis = true;

            _side = new Canvas(PaintSide) { Dock = DockStyle.Right, Width = Px(230), AutoScroll = true };
            var gap = new Panel { Dock = DockStyle.Right, Width = Px(10) };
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

        private DateTime GridStart => _shown.AddDays(-(int)_shown.DayOfWeek);

        public async Task ReloadAsync()
        {
            int turn = ++_turn;
            DateTime from = GridStart, to = from.AddDays(42);
            _loadedAt = DateTime.Now;
            _info.Text = "일정을 읽는 중…";
            var list = new List<CalEvent>();
            var notes = new List<string>();

            try
            {
                foreach (var e in await LoadSchool(from, to.AddDays(-1)))
                    list.Add(new CalEvent { Start = e.Date, End = e.Date.AddDays(1), AllDay = true, Title = e.Name, School = true, Holiday = e.Holiday });
            }
            catch (Exception ex) { notes.Add("학사일정: " + MainForm.Friendly(ex, "가져오지 못했어요.")); }

            bool linked = false;
            try
            {
                string ics = await LoadGoogle();
                if (ics != null) { linked = true; list.AddRange(CalendarData.Read(ics, from, to)); }
                else notes.Add("내 일정도 보려면 [구글 캘린더 연결]을 눌러 주세요.");
            }
            catch (Exception ex) { notes.Add("구글 캘린더: " + MainForm.Friendly(ex, "가져오지 못했어요.")); }

            if (turn != _turn || IsDisposed) return;   // 그사이 다른 달로 넘겼다
            _events = list.OrderByDescending(e => e.School).ThenByDescending(e => e.AllDay).ThenBy(e => e.Start).ToList();
            _connect.Text = linked ? "연결 바꾸기" : "구글 캘린더 연결";
            _info.Text = notes.Count > 0 ? string.Join("  ·  ", notes).Replace("\n", " ") : "초록: 학사일정 · 파랑: 구글 캘린더 · 날짜를 두 번 누르면 일정 추가";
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
            _grid.Invalidate();
            _side.Invalidate();
        }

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
                    var here = _events.Where(e => e.On(day)).ToList();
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
                        Color ink = e.Holiday ? Red : e.School ? SchoolColor : GoogleColor;
                        using (var back = new SolidBrush(Color.FromArgb(mine ? 34 : 16, ink))) g.FillRectangle(back, at);
                        string label = tight ? "+" + (here.Count - 1) + " " + e.Title : e.Title;
                        using (var b = new SolidBrush(mine ? ink : Color.FromArgb(120, ink))) g.DrawString(label, item, b, at, sf);
                    }
                    if (here.Count > show && !tight)
                        using (var b = new SolidBrush(Theme.SubText))
                            g.DrawString(fit == 0 ? "●" : "+" + (here.Count - show) + "개", item, b, r.X + Px(fit == 0 ? 28 : 3), fit == 0 ? r.Y + Px(6) : y);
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
                var here = _events.Where(e => e.On(_picked)).ToList();
                if (here.Count == 0) y = WordWrap.Draw(g, "일정이 없어요.", body, Theme.SubText, new RectangleF(pad, y, width, 0), StringAlignment.Near);
                foreach (var e in here)
                {
                    Color ink = e.Holiday ? Red : e.School ? SchoolColor : GoogleColor;
                    string when = e.School ? "학사일정" : e.AllDay ? "하루 종일"
                        : e.Start.ToString("tt h:mm", Ko) + (e.End > e.Start ? " ~ " + e.End.ToString("tt h:mm", Ko) : "");
                    float from = y;
                    y = WordWrap.Draw(g, when, small, ink, new RectangleF(pad + Px(9), y, width - Px(9), 0), StringAlignment.Near);
                    y = WordWrap.Draw(g, e.Title, body, Theme.Text, new RectangleF(pad + Px(9), y, width - Px(9), 0), StringAlignment.Near);
                    using (var b = new SolidBrush(ink)) g.FillRectangle(b, pad, from + Px(2), Px(3), y - from - Px(4));
                    y += Px(10);
                }
            }
            var size = new Size(0, (int)(y - top) + Px(12));
            if (c.AutoScrollMinSize != size) c.BeginInvoke(new Action(() => c.AutoScrollMinSize = size));
        }

        // ── 일정 추가·연결·내보내기 ────────────────────────────

        private void AddEvent(DateTime day)
        {
            using (var d = new EventDialog(day))
            {
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                _open(d.Url);
                _info.Text = "구글 캘린더 화면에서 [저장]을 누른 다음, 여기로 돌아와 [다시 읽기]를 눌러 주세요.";
                _loadedAt = DateTime.MinValue;
            }
        }

        private async Task ConnectAsync()
        {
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

        private async Task ExportAsync()
        {
            // 학년도: 3월 ~ 다음 해 2월
            int year = _shown.Month >= 3 ? _shown.Year : _shown.Year - 1;
            _info.Text = year + "학년도 학사일정을 모으는 중…";
            try
            {
                var events = await LoadSchool(new DateTime(year, 3, 1), new DateTime(year + 1, 3, 1).AddDays(-1));
                if (events.Count == 0) { _info.Text = year + "학년도 학사일정이 아직 나이스에 없어요."; return; }
                using (var d = new SaveFileDialog { Filter = "캘린더 파일 (*.ics)|*.ics", FileName = year + "학년도 학사일정.ics" })
                {
                    if (d.ShowDialog(FindForm()) != DialogResult.OK) { _info.Text = ""; return; }
                    File.WriteAllText(d.FileName, CalendarData.Export(events, _school()?.Code ?? "school"), new UTF8Encoding(false));
                }
                _info.Text = $"{events.Count}개를 저장했어요.";
                if (Dialogs.Ask(FindForm(), $"학사일정 {events.Count}개를 파일로 저장했어요.\n\n구글 캘린더의 [설정] → [가져오기 및 내보내기]에서\n이 파일을 고르면 폰에서도 보여요.\n\n'학사일정' 캘린더를 새로 만들어 거기에 넣으면\n나중에 통째로 지우기 쉬워요.\n\n가져온 뒤에는 달력에 같은 일정이\n두 번(초록·파랑) 보이는 게 정상이에요.",
                    "가져오기 화면 열기", "나중에") == 0) _open("https://calendar.google.com/calendar/r/settings/export");
            }
            catch (Exception ex) { _info.Text = MainForm.Friendly(ex, "내보내지 못했어요.").Replace("\n", " "); }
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

            var ok = Theme.FlatButton("구글 캘린더에서 저장하기", true);
            var cancel = Theme.FlatButton("취소");
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Accept();
            var row = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            Put(row, 18, 270, 384, 44);
            CancelButton = cancel;
            Shown += (s, e) => TitleBox.Focus();
            TitleBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; BeginInvoke(new Action(() => Accept())); } };
        }

        private static int Px(int n) => Theme.Px(n);

        internal bool Accept()
        {
            string title = TitleBox.Text.Trim();
            if (title.Length == 0) { _warn.Text = "제목을 적어 주세요."; return false; }
            var date = Day.Value.Date;
            var start = date + From.Value.TimeOfDay;
            var end = date + To.Value.TimeOfDay;
            if (!AllDay.Checked && end <= start) { _warn.Text = "끝나는 시간이 시작보다 뒤여야 해요."; return false; }
            Url = AllDay.Checked ? CalendarData.AddUrl(title, date, date, true, Memo.Text) : CalendarData.AddUrl(title, start, end, false, Memo.Text);
            DialogResult = DialogResult.OK;
            return true;
        }
    }
}
