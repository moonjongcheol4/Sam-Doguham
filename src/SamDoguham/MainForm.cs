using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 한결 메인 화면.
    ///  ┌ 머리줄: 제목 · [새로 확인] [목록 편집] [설정] [도움말]
    ///  ├ 새 버전 알림 줄 (한결 새 버전이 있을 때만)
    ///  ├ 탭: 업무 도구 | 수업 도구 | 내 목록 | + 탭   (탭은 사용자가 이름·순서·추가·삭제 가능)
    ///  ├ 본문 (탭마다 다른 화면)
    ///  └ 상태 표시줄
    /// 1.2의 달력·급식, 1.3의 부서 업무 칸은 _calendarSlot, _lunchSlot에 들어갈 예정 (지금은 숨김).
    /// </summary>
    public class MainForm : Form
    {
        // ── 화면 부품 ──
        private readonly Panel _body = new Panel { Dock = DockStyle.Fill };
        private readonly FlowLayoutPanel _tabBar = new FlowLayoutPanel { Dock = DockStyle.Top, WrapContents = false, AutoScroll = false };
        private readonly Dictionary<string, FlowLayoutPanel> _areas = new Dictionary<string, FlowLayoutPanel>(); // 탭 id → 타일 칸
        private readonly Dictionary<string, Control> _pages = new Dictionary<string, Control>();          // 탭 id → 화면
        private readonly Panel _calendarSlot = new Panel { Dock = DockStyle.Fill, Visible = false }; // 1.2 달력·1.3 부서 업무 자리
        private readonly Panel _lunchSlot = new Panel { Dock = DockStyle.Fill, Visible = false };    // 1.2 급식 자리
        private Panel _lessonSection;                       // "내 수업 자료" 묶음 (지정한 탭에 붙음)
        private readonly TreeView _lessonTree = new TreeView();
        private readonly Label _lessonInfo = new SmoothLabel();
        private readonly FlowLayoutPanel _lessonKinds = new FlowLayoutPanel { Dock = DockStyle.Top, WrapContents = false };
        private List<string> _lessonFiles = new List<string>();
        private List<string> _lessonMissing = new List<string>();   // 연결했지만 지금 찾을 수 없는 것
        private string _lessonKind;   // 골라 보는 종류 (null이면 전체)
        private readonly Label _status = new SmoothLabel();
        private Button _refreshButton, _editButton;
        private readonly UpdateBadge _badge = new UpdateBadge();
        private readonly System.Windows.Forms.Timer _auto = new System.Windows.Forms.Timer(); // 켜 둔 동안 가끔 저절로 확인
        private int _retry;          // 저절로 확인이 잇달아 실패한 횟수
        private readonly Panel _updateBar = new Panel { Dock = DockStyle.Top, Visible = false };
        private readonly Label _updateText = new SmoothLabel();
        private Button _updateButton;
        private bool _updateLater;   // [나중에]를 눌렀으면 이번에는 다시 띄우지 않는다
        private readonly ToolTip _tips = new ToolTip();

        // ── 자료 ──
        private Catalog _catalog;
        private UserSettings _settings;
        private ReleaseCache _releases;
        private bool _busy;      // 확인·설치 중
        private bool _editing;   // 목록 편집 중
        private string _tab;     // 지금 보고 있는 탭 id
        private CancellationTokenSource _lessonScan;

        // ── 떠 있는 창 ──
        private readonly MemoBook _memos = MemoBook.Load();
        private readonly AttendBook _attend = AttendBook.Load();   // 폰 출결 (이어 두었을 때만)
        private readonly System.Windows.Forms.Timer _mail = new System.Windows.Forms.Timer { Interval = 60000 };
        private LinkDialog _linking;
        private readonly ClassBook _class = ClassBook.Load();      // 우리 반 명렬 (담임 도구가 모두 같이 쓴다)
        private ClassForm _classForm;
        private MemoForm _memo;
        private TimerForm _timer;
        private bool _leaving;   // 정말 끝내는 중 (메모 창이 떠 있어도 한결을 끈다)

        public MainForm()
        {
            Text = "한결 · " + Slogan;
            Font = Theme.Body(10);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(Px(940), Px(660));
            MinimumSize = new Size(Px(780), Px(480));
            ShowWindowIcon();
            IconSet.Changed += OnIconsChanged;
            Disposed += (s, e) => IconSet.Changed -= OnIconsChanged;

            _settings = Store.LoadSettings(out string warning);
            _catalog = Store.InitialCatalog();
            _releases = Store.LoadReleaseCache();
            EnsureTabs();
            EnsureCalendarTab();

            BuildLayout();
            ShowLunchButton();
            RebuildTabs();

            Shown += async (s, e) =>
            {
                _ = SelfUpdate.CleanUpAsync();
                Startup.FixPath();
                if (_memos.Open) ShowMemo();
                StartAlarm();
                JoinPeople();
                StartFinder();
                _mail.Tick += (t, x) => { _ = _attend.SyncAsync(); };
                _mail.Start();
                _ = _attend.SyncAsync();
                ShowBadges();
                if (warning != null) Note(warning);
                _ = ScanLessonsAsync();
                ShowUpdateBar();
                await RefreshAsync(force: false);
            };
            FormClosed += (s, e) => { _leaving = true; _alarm?.Dispose(); _hotKey?.Dispose(); _finder?.Dispose(); _memo?.Close(); _lunchWatch.Stop(); _lunch?.Dispose(); };   // 적던 메모까지 저장하고 끝낸다
            _auto.Tick += async (s, e) =>
            {
                if (InTheMiddle()) { Again(1); return; }
                await RefreshAsync(force: false);
            };
            Microsoft.Win32.SystemEvents.PowerModeChanged += OnPower;
            Disposed += (s, e) => { _auto.Dispose(); _mail.Dispose(); Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPower; };
            FormClosing += (s, e) =>
            {
                if (_busy && _installing)
                {
                    e.Cancel = true;
                    Note("도구를 내려받는 중입니다. 끝난 뒤에 닫아 주세요.");
                }
                else if (!_leaving && e.CloseReason == CloseReason.UserClosing && _memo != null)
                {
                    e.Cancel = true;   // 메모 창은 계속 떠 있게, 큰 창만 숨긴다
                    Hide();
                }
            };
        }

        private const string Slogan = "선생님 업무 도구";   // 이름 옆 작은 설명

        private int Px(int n) => LogicalToDeviceUnits(n);

        // ── 저절로 확인하기 ──

        /// <summary>minutes분 뒤에 저절로 다시 확인한다.</summary>
        private void Again(int minutes)
        {
            if (IsDisposed) return;
            _auto.Stop();
            _auto.Interval = minutes * 60 * 1000;
            _auto.Start();
        }

        /// <summary>끌고 있거나 메뉴·안내 창이 열려 있으면 화면을 바꾸지 않고 기다린다.</summary>
        private bool InTheMiddle() =>
            _busy || _editing || MouseButtons != MouseButtons.None || !CanFocus ||
            _areas.Values.Any(a => a.Controls.OfType<Tile>().Any(x => x.Menu != null && x.Menu.Visible));

        /// <summary>노트북을 덮었다 열면(절전에서 깨면) 인터넷이 붙을 때쯤 확인한다.</summary>
        private void OnPower(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode != Microsoft.Win32.PowerModes.Resume) return;
            try { BeginInvoke(new Action(() => Again(1))); } catch (InvalidOperationException) { }
        }

        /// <summary>창·작업 표시줄 아이콘을 고른 세트로 바꾼다.</summary>
        private void ShowWindowIcon()
        {
            try { Icon = IconSet.Current.WindowIcon() ?? Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }
        }

        private void OnIconsChanged()
        {
            ShowWindowIcon();
            foreach (var area in _areas.Values)
                foreach (Control tile in area.Controls) tile.Invalidate();
        }

        // ════════════════════════════════════════════════════════
        //  탭 목록 (이름·순서·추가·삭제를 사용자가 마음대로)
        // ════════════════════════════════════════════════════════

        /// <summary>처음 켰을 때 기본 탭을 만든다. 예전부터 쓰던 사람에게는 '담임 도구' 탭을 한 번만 끼워 준다.</summary>
        private const string CalendarId = "calendar";
        private CalendarPage _calendar;
        private LunchForm _lunch;
        private Button _lunchButton;
        private readonly System.Windows.Forms.Timer _lunchWatch = new System.Windows.Forms.Timer { Interval = 120 };
        private int _away;

        /// <summary>도구·바로가기를 놓을 수 있는 탭 (학사일정 탭은 달력만 보인다)</summary>
        private IEnumerable<TabDef> TileTabs => _settings.Tabs.Where(x => x.Id != CalendarId);
        private bool HasTileTab(string id) => id != CalendarId && HasTab(id);

        private void EnsureCalendarTab()
        {
            if (_settings.CalendarTab) return;
            _settings.CalendarTab = true;
            if (HasTab(CalendarId)) return;
            int at = _settings.Tabs.FindIndex(x => x.Id == "homeroom");
            _settings.Tabs.Insert(at < 0 ? _settings.Tabs.Count : at + 1, new TabDef { Id = CalendarId, Name = "학사일정" });
        }

        private void EnsureTabs()
        {
            if (_settings.Tabs.Count == 0)
            {
                _settings.Tabs.Add(new TabDef { Id = "work", Name = "업무 도구" });
                _settings.Tabs.Add(new TabDef { Id = "lesson", Name = "수업 도구" });
                _settings.Tabs.Add(new TabDef { Id = "mine", Name = "내 목록" });
            }
            if (_settings.HomeroomTab) return;
            _settings.HomeroomTab = true;
            if (HasTab("homeroom")) return;
            int at = _settings.Tabs.FindIndex(x => x.Id == "lesson");   // 수업 도구 바로 오른쪽
            _settings.Tabs.Insert(at < 0 ? _settings.Tabs.Count : at + 1, new TabDef { Id = "homeroom", Name = "담임 도구" });
        }

        private bool HasTab(string id) => _settings.Tabs.Any(x => x.Id == id);
        private string FirstTab => _settings.Tabs[0].Id;
        private string FirstTileTab => TileTabs.FirstOrDefault()?.Id ?? FirstTab;

        /// <summary>도구가 실제로 보일 탭 (내가 옮긴 탭 → 원래 탭 → 그 탭을 지웠으면 첫 탭)</summary>
        private string TabOf(ToolSpec t)
        {
            if (_settings.TabOf.TryGetValue(t.Id, out var mine) && HasTileTab(mine)) return mine;
            return HasTileTab(t.Tab) ? t.Tab : FirstTileTab;
        }

        private string TabOf(Shortcut sc)
        {
            string id = string.IsNullOrEmpty(sc.Tab) ? "mine" : sc.Tab;
            return HasTileTab(id) ? id : TileTabs.LastOrDefault()?.Id ?? FirstTab;
        }

        private string NameOf(ToolSpec t) =>
            _settings.NameOf.TryGetValue(t.Id, out var name) && !string.IsNullOrWhiteSpace(name) ? name : t.Label();

        /// <summary>탭이 바뀌면 탭 줄과 화면을 새로 만든다.</summary>
        private void RebuildTabs()
        {
            _tabBar.SuspendLayout();
            while (_tabBar.Controls.Count > 0) _tabBar.Controls[0].Dispose();
            foreach (var def in _settings.Tabs)
            {
                var tab = def;
                var label = new SmoothLabel
                {
                    Text = tab.Name, AutoSize = false, Height = Px(42), TextAlign = ContentAlignment.MiddleCenter,
                    Font = Theme.Title(13f), Cursor = Cursors.Hand, Margin = new Padding(0), Tag = tab.Id
                };
                label.Width = Math.Max(Px(96), TextRenderer.MeasureText(tab.Name, label.Font).Width + Px(36));
                label.MouseUp += (s, e) =>
                {
                    if (e.Button == MouseButtons.Left) SelectTab(tab.Id);
                    else if (e.Button == MouseButtons.Right) TabMenu(tab).Show(label, e.Location);
                };
                label.Paint += (s, e) =>
                {
                    if (Updates().Any(u => u.Tool.Id != SelfUpdate.Key && TabOf(u.Tool) == tab.Id))
                        UpdateBadge.Draw(e.Graphics, new RectangleF(label.Width - Px(15), Px(9), Px(8), Px(8)), "", 1);
                    if (_tab != tab.Id) return;
                    using (var b = new SolidBrush(Theme.Accent))
                        e.Graphics.FillRectangle(b, Px(16), label.Height - Px(3), label.Width - Px(32), Px(3));
                };
                _tips.SetToolTip(label, "끌어서 순서 바꾸기 · 오른쪽 클릭: 이름 바꾸기·삭제");
                MakeTabDraggable(label, tab);
                _tabBar.Controls.Add(label);
            }
            var add = new SmoothLabel
            {
                Text = "+ 탭", AutoSize = false, Size = new Size(Px(64), Px(42)), TextAlign = ContentAlignment.MiddleCenter,
                Font = Theme.Title(12f), ForeColor = Theme.SubText, Cursor = Cursors.Hand, Margin = new Padding(0)
            };
            add.Click += (s, e) => AddTab();
            _tips.SetToolTip(add, "새 탭 만들기");
            _tabBar.Controls.Add(add);
            _tabBar.ResumeLayout();

            BuildPages();
            if (_tab == null || !HasTab(_tab)) _tab = FirstTab;
            SelectTab(_tab);
            RenderAll();
        }

        private ContextMenuStrip TabMenu(TabDef tab)
        {
            var m = Theme.NewMenu();
            m.Items.Add("이름 바꾸기", null, (s, e) =>
            {
                string name = Dialogs.Input(this, "탭 이름을 적어 주세요.", tab.Name);
                if (name == null) return;
                tab.Name = name;
                SaveTabs();
            });
            m.Items.Add("◀ 왼쪽으로", null, (s, e) => MoveTab(tab, -1));
            m.Items.Add("▶ 오른쪽으로", null, (s, e) => MoveTab(tab, +1));
            if (tab.Id != CalendarId) m.Items.Add("여기에 바로가기 추가", null, (s, e) => AddShortcut(tab.Id));
            if (tab.Id != CalendarId && _settings.LessonTab != tab.Id)
                m.Items.Add("'내 수업 자료'를 이 탭에 보이기", null, (s, e) => { _settings.LessonTab = tab.Id; SaveTabs(); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("탭 삭제", null, (s, e) => DeleteTab(tab));
            return m;
        }

        private void AddTab()
        {
            string name = Dialogs.Input(this, "새 탭 이름을 적어 주세요. (예: 담임 업무)", "");
            if (name == null) return;
            var tab = new TabDef { Id = "t" + DateTime.Now.Ticks.ToString(), Name = name };
            _settings.Tabs.Add(tab);
            _tab = tab.Id;
            SaveTabs();
            _status.Text = $"'{name}' 탭을 만들었어요. 도구를 오른쪽 클릭 → [다른 탭으로 옮기기]로 넣을 수 있어요.";
        }

        private void MoveTab(TabDef tab, int delta)
        {
            int i = _settings.Tabs.IndexOf(tab), j = i + delta;
            if (i < 0 || j < 0 || j >= _settings.Tabs.Count) return;
            _settings.Tabs[i] = _settings.Tabs[j];
            _settings.Tabs[j] = tab;
            SaveTabs();
        }

        private void DeleteTab(TabDef tab)
        {
            if (_settings.Tabs.Count <= 1) { Note("탭은 하나 이상 있어야 해요."); return; }
            if (tab.Id != CalendarId && TileTabs.Count() <= 1) { Note("도구를 담을 탭은 하나 이상 있어야 해요."); return; }
            if (!Confirm($"'{tab.Name}' 탭을 지울까요?\n안에 있던 도구와 바로가기는 지워지지 않고 다른 탭으로 옮겨져요.")) return;
            _settings.Tabs.Remove(tab);
            // 이 탭으로 옮겨 둔 기록은 지운다 → 도구는 원래 탭(없으면 첫 탭)으로 돌아감
            foreach (var key in _settings.TabOf.Where(p => p.Value == tab.Id).Select(p => p.Key).ToList())
                _settings.TabOf.Remove(key);
            foreach (var sc in _settings.Shortcuts.Where(x => TabOf(x) == tab.Id || x.Tab == tab.Id))
                sc.Tab = TileTabs.Last().Id;
            if (_settings.LessonTab == tab.Id) _settings.LessonTab = FirstTileTab;
            if (_tab == tab.Id) _tab = FirstTab;
            SaveTabs();
        }

        private void SaveTabs()
        {
            if (SaveSettingsQuiet()) RebuildTabs();
        }

        // ════════════════════════════════════════════════════════
        //  화면 만들기
        // ════════════════════════════════════════════════════════

        private void BuildLayout()
        {
            _body.Padding = new Padding(Px(18), Px(8), Px(18), Px(4));
            _tabBar.Height = Px(44);
            _tabBar.Padding = new Padding(Px(14), 0, 0, 0);
            _lessonSection = BuildLessonSection();

            // 상태 표시줄
            _status.Dock = DockStyle.Bottom;
            _status.Height = Px(30);
            _status.Padding = new Padding(Px(20), 0, Px(20), 0);
            _status.TextAlign = ContentAlignment.MiddleLeft;
            _status.ForeColor = Theme.SubText;
            _status.Font = Theme.Body(9.5f);
            _status.AutoEllipsis = true;

            var line = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Theme.Border };

            // 머리줄
            var header = new Panel { Dock = DockStyle.Top, Height = Px(64), Padding = new Padding(Px(22), Px(12), Px(18), 0) };
            var title = new SmoothLabel { Text = "한결", AutoSize = true, Font = Theme.Title(20), ForeColor = Theme.Text, Dock = DockStyle.Left };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, Px(6), 0, 0) };
            _refreshButton = Theme.FlatButton("새로 확인");
            _refreshButton.Click += async (s, e) => await RefreshAsync(force: true);
            _editButton = Theme.FlatButton("목록 편집");
            _editButton.Click += (s, e) => ToggleEdit();
            var settings = Theme.FlatButton("설정");
            settings.Click += (s, e) => ShowSettings();
            var help = Theme.FlatButton("도움말");
            help.Click += (s, e) => ShowHelp();
            var memo = Theme.FlatButton("메모장");
            memo.Click += (s, e) => ShowMemo();
            _tips.SetToolTip(memo, "떠 있는 메모장 열기");
            _lunchButton = Theme.FlatButton("급식");
            _lunchButton.AccessibleName = "급식";
            _lunchButton.MouseEnter += (s, e) => PeekLunch();
            _lunchButton.Click += (s, e) =>
            {
                if (_lunch != null && _lunch.Visible && _lunch.Pinned) { _lunch.Dismiss(); return; }
                PeekLunch();
                _lunch.Pin();
                _lunch.Activate();
            };
            _lunchWatch.Tick += (s, e) => WatchLunch();
            // 빨간 숫자는 [새로 확인]의 오른쪽 위 모서리에 걸친다. 단추 줄 위쪽에 그만큼 자리를 둔다.
            int above = Px(6);
            buttons.Padding = Padding.Empty;
            foreach (var b in new[] { memo, _lunchButton, _editButton, settings, help }) b.Margin = new Padding(b.Margin.Left, above, 0, 0);
            var refresh = new BadgedButton(_refreshButton, _badge, above, Px(8));
            refresh.Margin = new Padding(refresh.Margin.Left + Px(14), refresh.Margin.Top, refresh.Margin.Right, refresh.Margin.Bottom);   // 메모장 단추와 사이 띄우기
            _badge.Click += (s, e) => UpdateMenu().Show(_badge, new Point(0, _badge.Height + Px(2)));
            buttons.Controls.AddRange(new Control[] { memo, _lunchButton, refresh, _editButton, settings, help });
            header.Controls.Add(buttons);
            // 이름 오른쪽에 작은 설명. 나중에 넣은 것이 왼쪽 끝에 붙으므로 설명을 먼저 넣는다.
            var slogan = new SmoothLabel { Text = Slogan, AutoSize = true, Font = Theme.Body(10.5f), ForeColor = Theme.SubText, Dock = DockStyle.Left, Padding = new Padding(Px(6), Px(13), 0, 0) };
            header.Controls.Add(slogan);
            header.Controls.Add(title);

            // 나중에 추가한 것이 바깥쪽에 붙는다 → 머리줄이 맨 위
            Controls.Add(_body);
            Controls.Add(_status);
            Controls.Add(line);
            Controls.Add(_tabBar);
            Controls.Add(BuildUpdateBar());
            Controls.Add(header);
        }

        /// <summary>탭마다 화면을 만든다. 첫 탭에는 (1.2) 달력·급식 자리, 지정한 탭에는 "내 수업 자료"가 붙는다.</summary>
        private void BuildPages()
        {
            _body.SuspendLayout();
            _lessonSection.Parent = null;
            _calendarSlot.Parent = null;
            _lunchSlot.Parent = null;
            if (_calendar != null) _calendar.Parent = null;   // 읽어 둔 일정을 그대로 쓴다
            foreach (var p in _pages.Values) p.Dispose();
            _pages.Clear();
            _areas.Clear();

            string lessonTab = HasTileTab(_settings.LessonTab) ? _settings.LessonTab : FirstTileTab;
            foreach (var def in _settings.Tabs)
            {
                if (def.Id == CalendarId)
                {
                    if (_calendar == null) _calendar = new CalendarPage(() => _settings.School, OpenTarget, _settings.CalendarHideMine, _settings.CalendarRefreshMinutes);
                    _calendar.SaveHide = hide => { _settings.CalendarHideMine = hide; SaveSettingsQuiet(); };
                    _calendar.SaveAuto = minutes => { _settings.CalendarRefreshMinutes = minutes; SaveSettingsQuiet(); };
                    _calendar.Changed = () => _alarm?.Reread();
                    var box = new Panel { Dock = DockStyle.Fill, Visible = false };
                    _calendar.Dock = DockStyle.Fill;
                    box.Controls.Add(_calendar);
                    _pages[def.Id] = box;
                    _body.Controls.Add(box);
                    continue;
                }
                var area = TileArea();
                _areas[def.Id] = area;

                Control content;
                if (def.Id == lessonTab)
                {
                    var holder = new Panel { Dock = DockStyle.Fill };
                    area.Dock = DockStyle.Top;
                    area.AutoSize = true;
                    area.AutoScroll = false;
                    holder.Controls.Add(_lessonSection);
                    holder.Controls.Add(area);
                    content = holder;
                }
                else content = area;

                Control page = content;
                if (def.Id == FirstTileTab)
                {
                    // 왼쪽: 도구 / 오른쪽: (1.2) 달력 / 왼쪽 아래: (1.2) 급식
                    var grid = new TableLayoutPanel { ColumnCount = 2, RowCount = 2 };
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                    grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));   // 1.2에서 달력 너비로 바꿈
                    grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                    grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));         // 1.2에서 급식 높이로 바꿈
                    content.Dock = DockStyle.Fill;
                    grid.Controls.Add(content, 0, 0);
                    grid.Controls.Add(_lunchSlot, 0, 1);
                    grid.Controls.Add(_calendarSlot, 1, 0);
                    grid.SetRowSpan(_calendarSlot, 2);
                    page = grid;
                }
                page.Dock = DockStyle.Fill;
                page.Visible = false;
                _pages[def.Id] = page;
                _body.Controls.Add(page);
            }
            _body.ResumeLayout();
        }

        private Panel BuildLessonSection()
        {
            var section = new Panel { Dock = DockStyle.Fill };

            var head = new Panel { Dock = DockStyle.Top, Height = Px(52), Padding = new Padding(Px(6), Px(12), 0, 0) };
            var caption = new SmoothLabel { Text = "내 수업 자료", Font = Theme.Title(14), AutoSize = true, Dock = DockStyle.Left };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(Px(10), 0, 0, 0) };
            var addFolder = Theme.FlatButton("폴더 추가", true);
            addFolder.Click += async (s, e) => await ChooseLessonFolderAsync();
            var addFiles = Theme.FlatButton("파일 추가", true);
            addFiles.Click += async (s, e) => await ChooseLessonFilesAsync();
            var reload = Theme.FlatButton("다시 읽기");
            reload.Click += async (s, e) => await ScanLessonsAsync();
            var clear = Theme.FlatButton("모두 빼기");
            clear.Click += async (s, e) =>
            {
                int n = _settings.LessonItems.Count;
                if (n == 0 || !Confirm($"연결한 수업 자료 {n}개를 모두 목록에서 뺄까요?\n컴퓨터에 있는 파일은 지워지지 않아요.")) return;
                _settings.LessonItems.Clear();
                _settings.LessonHidden.Clear();
                if (SaveSettings()) await ScanLessonsAsync();
            };
            bar.Controls.AddRange(new Control[] { addFolder, addFiles, reload, clear });
            head.Controls.Add(bar);
            head.Controls.Add(caption);

            _lessonInfo.Dock = DockStyle.Top;
            _lessonInfo.Height = Px(26);
            _lessonInfo.ForeColor = Theme.SubText;
            _lessonInfo.Padding = new Padding(Px(8), 0, 0, 0);
            _lessonInfo.TextAlign = ContentAlignment.MiddleLeft;
            _lessonInfo.AutoEllipsis = true;

            var treeBox = new Panel { Dock = DockStyle.Fill, Padding = new Padding(1), BackColor = Theme.Border };
            _lessonTree.Dock = DockStyle.Fill;
            _lessonTree.BorderStyle = BorderStyle.None;
            _lessonTree.BackColor = Theme.Surface;
            _lessonTree.ForeColor = Theme.Text;
            _lessonTree.Font = Theme.Plain(10.5f); // 윈도우가 직접 그리는 칸이라 맑은 고딕
            _lessonTree.ItemHeight = Px(28);
            _lessonTree.ShowNodeToolTips = true;
            _lessonTree.HotTracking = true;
            _lessonTree.NodeMouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && e.Node.Tag is string path) OpenTarget(path);
                if (e.Button == MouseButtons.Right)
                {
                    _lessonTree.SelectedNode = e.Node;
                    LessonMenu(e.Node)?.Show(_lessonTree, e.Location);
                }
            };
            // 탐색기에서 폴더나 파일을 여러 개 끌어다 놓아도 된다
            foreach (Control c in new Control[] { _lessonTree, _lessonInfo })
            {
                c.AllowDrop = true;
                c.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                c.DragDrop += (s, e) =>
                {
                    if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) BeginInvoke(new Action(async () => await AddLessonsAsync(paths)));
                };
            }
            _lessonTree.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && _lessonTree.SelectedNode?.Tag is string path) { e.SuppressKeyPress = true; OpenTarget(path); }
            };
            treeBox.Controls.Add(_lessonTree);

            section.Controls.Add(treeBox);
            _lessonKinds.Height = Px(40);
            _lessonKinds.Padding = new Padding(Px(4), Px(2), 0, 0);
            _lessonKinds.Visible = false;
            section.Controls.Add(_lessonKinds);
            section.Controls.Add(_lessonInfo);
            section.Controls.Add(head);
            return section;
        }

        private static FlowLayoutPanel TileArea() => new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(0, 6, 0, 6)
        };

        private void SelectTab(string id)
        {
            _tab = id;
            Theme.AtOnce(_body, () => { foreach (var p in _pages) p.Value.Visible = p.Key == id; });
            foreach (Control c in _tabBar.Controls)
            {
                if (!(c.Tag is string tabId)) continue;
                c.ForeColor = tabId == id ? Theme.Accent : Theme.SubText;
                c.Invalidate();
            }
            if (id == CalendarId && IsHandleCreated) _calendar?.Wake();
        }

        // ════════════════════════════════════════════════════════
        //  타일 그리기
        // ════════════════════════════════════════════════════════

        private void RenderAll() => Theme.AtOnce(_body, () =>
        {
            foreach (var def in _settings.Tabs)
                if (_areas.TryGetValue(def.Id, out var area)) RenderTab(area, def.Id);
            ShowBadges();
        });

        private static void Replace(FlowLayoutPanel area, IEnumerable<Control> items)
        {
            var scrolled = area.AutoScrollPosition;   // 아래로 내려 둔 자리를 지킨다
            area.SuspendLayout();
            while (area.Controls.Count > 0) area.Controls[0].Dispose();
            foreach (var c in items) area.Controls.Add(c);
            area.ResumeLayout();
            area.AutoScrollPosition = new Point(-scrolled.X, -scrolled.Y);
        }

        /// <summary>
        /// 한결 안에 들어 있는 도구. tools.json에 넣으면 예전 한결이 못 알아보므로 여기에 적는다.
        /// 다른 도구와 똑같이 옮기고, 숨기고, 이름을 바꿀 수 있다.
        /// </summary>
        private static readonly ToolSpec[] Inside =
        {
            new ToolSpec { Id = "timer", Name = "타이머", Desc = "수업 시간 재기", Tab = "lesson", Kind = "inside", Color = "#2F6FB5", Icon = "T:타" },
            new ToolSpec { Id = "pick", Name = "뽑기", Desc = "번호·이름·모둠 뽑기", Tab = "lesson", Kind = "inside", Color = "#D8503F", Icon = "T:뽑" },
            new ToolSpec { Id = "egg", Name = "알깨기", Desc = "칭찬으로 함께 키우기", Tab = "lesson", Kind = "inside", Color = "#C98512", Icon = "T:알" },
            new ToolSpec { Id = "pass", Name = "확인증", Desc = "급식 우선·외출·조퇴증", Tab = "homeroom", Kind = "inside", Color = "#B4532A", Icon = "T:확" },
            new ToolSpec { Id = "class", Name = "학생 명단", Desc = "전교생·우리 반·동아리", Tab = "homeroom", Kind = "inside", Color = "#4A6FA5", Icon = "T:명" },
            new ToolSpec { Id = "seat", Name = "자리 바꾸기", Desc = "짝·자리 랜덤 배치", Tab = "homeroom", Kind = "inside", Color = "#8A6A3B", Icon = "T:자" },
            new ToolSpec { Id = "photo", Name = "사진관", Desc = "우리 반·수업 기념사진", Tab = "homeroom", Kind = "inside", Color = "#E0567A", Icon = "T:사" }
        };

        private List<ToolSpec> AllTools() => Inside.Concat(_catalog.Tools.Where(t => Inside.All(x => x.Id != t.Id))).ToList();

        /// <summary>내 순서 설정을 반영한 공식 도구 목록</summary>
        private List<ToolSpec> OrderedTools()
        {
            var all = AllTools();
            var byId = all.ToDictionary(t => t.Id);
            return _settings.Order.Concat(all.Select(t => t.Id))
                .Where(byId.ContainsKey).Distinct().Select(id => byId[id]).ToList();
        }

        /// <summary>탭 하나 그리기: 공식 도구 → 내 바로가기 → [추가하기]</summary>
        private void RenderTab(FlowLayoutPanel area, string tabId)
        {
            var tiles = new List<Control>();
            foreach (var t in OrderedTools().Where(x => TabOf(x) == tabId))
            {
                bool hidden = _settings.Hidden.Contains(t.Id);
                if (hidden && !_editing) continue;

                var tile = new Tile { Title = NameOf(t), ToolColor = t.Color, Icon = t.Icon, ToolId = t.Id };
                tile.FitSize();
                DescribeTile(tile, t);
                var tool = t;
                if (_editing)
                {
                    tile.Faded = hidden;
                    tile.Status = hidden ? "숨김" : "누르면 편집 메뉴";
                    tile.Highlight = false;
                    tile.Activate += (s, e) => EditMenu(tool).Show(tile, new Point(tile.Width / 2, tile.Height / 2));
                }
                else
                {
                    tile.Activate += async (s, e) => await ActivateToolAsync(tool);
                    tile.Menu = ToolMenu(tool);
                }
                var have = t.Kind == "app" ? Store.GetInstalled(t) : null;
                _tips.SetToolTip(tile, have != null ? t.Label() + " " + have.Tag + " 설치됨" : t.Desc ?? "");
                MakeDraggable(tile, "tool:" + t.Id, tabId);
                tiles.Add(tile);
            }

            foreach (var sc in _settings.Shortcuts.Where(x => TabOf(x) == tabId))
            {
                bool web = Store.IsWeb(sc.Target);
                bool isFolder = !web && Directory.Exists(sc.Target);
                string ext = web ? "" : Path.GetExtension(sc.Target).ToLowerInvariant();
                string icon = web ? "web" : isFolder ? "folder" : (ext == ".html" || ext == ".htm") ? "slides" : "file";
                var tile = new Tile { Title = sc.Name, ToolColor = sc.Color, Icon = icon, Status = web ? "웹" : isFolder ? "폴더" : "파일" };
                tile.FitSize();
                var shortcut = sc;
                if (_editing) tile.Activate += (s, e) => ShortcutMenu(shortcut).Show(tile, new Point(tile.Width / 2, tile.Height / 2));
                else tile.Activate += (s, e) => OpenTarget(shortcut.Target);
                tile.Menu = ShortcutMenu(shortcut);
                _tips.SetToolTip(tile, sc.Target);
                MakeDraggable(tile, "sc:" + _settings.Shortcuts.IndexOf(sc), tabId);
                tiles.Add(tile);
            }

            var add = new Tile { Title = "추가하기", Status = "사이트·파일·폴더", IsAddButton = true };
            add.FitSize();
            add.Activate += (s, e) => AddShortcut(tabId);
            MakeDropTarget(add, tabId);
            tiles.Add(add);
            Replace(area, tiles);
            MakeDropTarget(area, tabId);
        }

        // ════════════════════════════════════════════════════════
        //  끌어서 옮기기 (타일 순서, 다른 탭으로, 탭 순서)
        // ════════════════════════════════════════════════════════

        private void MakeDraggable(Tile tile, string key, string tabId)
        {
            tile.DragKey = key;
            tile.DragStart += (s, e) => tile.DoDragDrop(key, DragDropEffects.Move);
            MakeDropTarget(tile, tabId);
        }

        private Tile _dropTile;   // 지금 놓으면 들어갈 자리 (초록 테두리로 보여 준다)

        private void ShowDropTile(Tile tile)
        {
            if (_dropTile == tile) return;
            if (_dropTile != null && !_dropTile.IsDisposed) _dropTile.DropHere = false;
            _dropTile = tile;
            if (tile != null) tile.DropHere = true;
        }

        /// <summary>이 칸 위에 타일을 놓을 수 있게 한다. 타일 위에 놓으면 그 자리로, 틈에 놓으면 가장 가까운 타일 자리로 들어간다.</summary>
        private void MakeDropTarget(Control c, string tabId)
        {
            if (c.AllowDrop) return;
            c.AllowDrop = true;
            c.DragOver += (s, e) =>
            {
                string key = DragText(e);
                bool ok = key != null && (key.StartsWith("tool:") || key.StartsWith("sc:"));
                e.Effect = ok ? DragDropEffects.Move : DragDropEffects.None;
                var place = ok ? DropPlace(c, new Point(e.X, e.Y)) : null;
                ShowDropTile(place != null && place.DragKey != key ? place : null);
            };
            c.DragLeave += (s, e) => ShowDropTile(null);
            c.DragDrop += (s, e) =>
            {
                string key = DragText(e);
                string at = DropPlace(c, new Point(e.X, e.Y))?.DragKey;   // 놓은 자리의 타일 (없으면 맨 뒤)
                ShowDropTile(null);
                if (key == null) return;
                BeginInvoke(new Action(() => DropItem(key, tabId, at)));
            };
        }

        /// <summary>놓은 곳에 해당하는 타일. 타일 뒤쪽 빈 곳이나 [추가하기] 위면 null(맨 뒤).</summary>
        private static Tile DropPlace(Control c, Point screen)
        {
            if (c is Tile tile) return tile.DragKey == null ? null : tile;
            var p = c.PointToClient(screen);
            var tiles = c.Controls.OfType<Tile>().ToList();
            // 같은 줄에서 가장 가까운 타일. 줄 사이 틈이면 위아래 중 가까운 줄로 본다.
            var near = tiles.OrderBy(x => Gap(p.Y, x.Top, x.Bottom)).ThenBy(x => Gap(p.X, x.Left, x.Right)).FirstOrDefault();
            if (near == null || near.DragKey == null) return null;
            bool below = p.Y > tiles.Max(x => x.Bottom) + near.Margin.Vertical;
            return below ? null : near;
        }

        private static int Gap(int v, int from, int to) => v < from ? from - v : v > to ? v - to : 0;

        private static string DragText(DragEventArgs e) =>
            e.Data != null && e.Data.GetDataPresent(DataFormats.Text) ? e.Data.GetData(DataFormats.Text) as string : null;

        /// <summary>
        /// list에서 item을 빼서 target이 있던 자리에 넣는다.
        /// 뒤로 옮길 때는 target 뒤, 앞으로 옮길 때는 target 앞이어야 놓은 자리에 그대로 들어간다.
        /// </summary>
        private static void MoveToPlace<T>(List<T> list, T item, T target, bool sameTab)
        {
            bool forward = sameTab && list.IndexOf(item) < list.IndexOf(target);
            list.Remove(item);
            list.Insert(list.IndexOf(target) + (forward ? 1 : 0), item);
        }

        /// <summary>끌어 온 도구·바로가기를 tabId 탭의 at 타일 자리(없으면 맨 뒤)로 옮긴다.</summary>
        private void DropItem(string key, string tabId, string at)
        {
            if (tabId == CalendarId) return;
            if (key == at) return;
            if (key.StartsWith("tool:"))
            {
                var tool = AllTools().FirstOrDefault(x => "tool:" + x.Id == key);
                if (tool == null) return;
                bool sameTab = TabOf(tool) == tabId;
                if (tool.Tab == tabId) _settings.TabOf.Remove(tool.Id); else _settings.TabOf[tool.Id] = tabId;

                var order = OrderedTools();
                var target = order.FirstOrDefault(x => "tool:" + x.Id == at);
                if (target != null) MoveToPlace(order, tool, target, sameTab);
                else
                {
                    // 그 탭 도구들의 맨 뒤 (내 바로가기는 늘 도구 뒤에 있다)
                    order.Remove(tool);
                    order.Insert(order.FindLastIndex(x => TabOf(x) == tabId) + 1, tool);
                }
                var ids = order.Select(x => x.Id).ToList();
                var known = new HashSet<string>(ids);
                _settings.Order = ids.Concat(_settings.Order.Where(id => !known.Contains(id))).ToList();
            }
            else if (key.StartsWith("sc:") && int.TryParse(key.Substring(3), out int index) && index >= 0 && index < _settings.Shortcuts.Count)
            {
                var list = _settings.Shortcuts;
                var sc = list[index];
                bool sameTab = TabOf(sc) == tabId;
                Shortcut target = null;
                if (at != null && at.StartsWith("sc:") && int.TryParse(at.Substring(3), out int ti) && ti >= 0 && ti < list.Count)
                    target = list[ti];
                else if (at != null)   // 공식 도구 위에 놓으면 바로가기 중 맨 앞
                {
                    target = list.FirstOrDefault(x => x != sc && TabOf(x) == tabId);
                    sameTab = false;
                }
                sc.Tab = tabId;
                if (target != null) MoveToPlace(list, sc, target, sameTab);
                else { list.Remove(sc); list.Add(sc); }
            }
            else return;
            SaveSettings();
        }

        /// <summary>탭 이름표: 끌어서 탭 순서 바꾸기 + 타일을 놓으면 그 탭으로 옮기기</summary>
        private void MakeTabDraggable(Label label, TabDef tab)
        {
            Point down = Point.Empty;
            bool pressed = false;
            label.MouseDown += (s, e) => { pressed = e.Button == MouseButtons.Left; down = e.Location; };
            label.MouseMove += (s, e) =>
            {
                if (!pressed || e.Button != MouseButtons.Left) return;
                var size = SystemInformation.DragSize;
                if (Math.Abs(e.X - down.X) > size.Width || Math.Abs(e.Y - down.Y) > size.Height)
                {
                    pressed = false;
                    label.DoDragDrop("tab:" + tab.Id, DragDropEffects.Move);
                }
            };
            label.AllowDrop = true;
            label.DragOver += (s, e) => e.Effect = DragText(e) is string k && (k.StartsWith("tab:") || tab.Id != CalendarId) ? DragDropEffects.Move : DragDropEffects.None;
            label.DragEnter += (s, e) =>
            {
                // 타일을 끌고 탭 위에 올리면 그 탭 화면을 보여 준다
                string key = DragText(e);
                if (key != null && !key.StartsWith("tab:") && tab.Id != CalendarId) SelectTab(tab.Id);
            };
            label.DragDrop += (s, e) =>
            {
                string key = DragText(e);
                if (key == null) return;
                BeginInvoke(new Action(() =>
                {
                    if (key.StartsWith("tab:"))
                    {
                        var moving = _settings.Tabs.FirstOrDefault(x => "tab:" + x.Id == key);
                        if (moving == null || moving == tab) return;
                        MoveToPlace(_settings.Tabs, moving, tab, sameTab: true);
                        SaveTabs();
                    }
                    else
                    {
                        DropItem(key, tab.Id, null);
                        _status.Text = $"'{tab.Name}' 탭으로 옮겼어요.";
                    }
                }));
            };
        }

        /// <summary>도구 상태에 따라 타일 아래 글씨를 정한다.</summary>
        private void DescribeTile(Tile tile, ToolSpec t)
        {
            tile.Caption = t.Desc ?? "";
            if (t.Kind == "inside") { tile.Status = ""; return; }
            if (t.Kind == "soon") { tile.Status = "준비 중"; tile.Faded = true; return; }
            if (t.Kind == "web")
            {
                bool ready = Store.IsWeb(t.Url);
                tile.Status = ready ? "" : "준비 중";
                tile.Faded = !ready;
                return;
            }
            var installed = Store.GetInstalled(t);
            _releases.Packages.TryGetValue(t.Id, out var pkg);
            if (installed != null)
            {
                if (IsNewer(pkg, installed)) { tile.Status = "업데이트 있음 " + pkg.Tag; tile.Highlight = true; }
                else tile.Status = "";   // 설치돼 있고 최신이면 조용히 (버전은 마우스를 올리면 나온다)
            }
            else if (pkg != null) tile.Status = "설치하기 · " + pkg.Tag;
            else if (_releases.Errors.ContainsKey(t.Id)) { tile.Status = "확인 안 됨"; tile.Faded = true; }
            else tile.Status = _busy ? "확인 중…" : "설치하기";
        }

        private static bool IsNewer(PackageInfo pkg, Installed installed)
        {
            if (pkg == null || installed == null) return false;
            var a = Store.ParseVersion(pkg.Tag);
            var b = Store.ParseVersion(installed.Tag);
            return a != null && b != null && a > b;
        }

        // ════════════════════════════════════════════════════════
        //  오른쪽 클릭 메뉴
        // ════════════════════════════════════════════════════════

        private ContextMenuStrip ToolMenu(ToolSpec t)
        {
            var m = Theme.NewMenu();
            m.Items.Add("사용법", null, (s, e) => HelpDialog.ShowFor(this, t));
            if (t.Kind == "app")
            {
                var installed = Store.GetInstalled(t);
                _releases.Packages.TryGetValue(t.Id, out var pkg);
                if (installed != null) m.Items.Add("실행", null, async (s, e) => await ActivateToolAsync(t));
                if (pkg != null && (installed == null || IsNewer(pkg, installed)))
                    m.Items.Add(installed == null ? "설치" : "업데이트 (" + pkg.Tag + ")", null, async (s, e) => await InstallAsync(t, pkg, runAfter: false));
                if (_releases.Errors.TryGetValue(t.Id, out var err))
                    m.Items.Add("확인 안 된 이유 보기", null, (s, e) => Note(t.Label() + "\n\n" + err));
                if (installed != null) m.Items.Add("설치 폴더 열기", null, (s, e) => OpenTarget(Path.GetDirectoryName(Store.ExeFullPath(t, installed))));
                m.Items.Add("배포 페이지 열기", null, (s, e) => OpenTarget($"https://github.com/{Store.Owner}/{t.Repo}/releases"));
            }
            else if (t.Kind == "web" && Store.IsWeb(t.Url))
            {
                m.Items.Add("열기", null, (s, e) => OpenTarget(t.Url));
                m.Items.Add("주소 복사", null, (s, e) => { try { Clipboard.SetText(t.Url); } catch (Exception) { } });
            }
            m.Items.Add(new ToolStripSeparator());
            AddCustomizeItems(m, t);
            m.Items.Add("이 도구 숨기기", null, (s, e) => { if (!_settings.Hidden.Contains(t.Id)) _settings.Hidden.Add(t.Id); SaveSettings(); });
            return m;
        }

        private ContextMenuStrip EditMenu(ToolSpec t)
        {
            var m = Theme.NewMenu();
            m.Items.Add("◀ 앞으로", null, (s, e) => MoveTool(t, -1));
            m.Items.Add("▶ 뒤로", null, (s, e) => MoveTool(t, +1));
            bool hidden = _settings.Hidden.Contains(t.Id);
            m.Items.Add(hidden ? "다시 표시" : "숨기기", null, (s, e) =>
            {
                if (hidden) _settings.Hidden.Remove(t.Id); else _settings.Hidden.Add(t.Id);
                SaveSettings();
            });
            m.Items.Add(new ToolStripSeparator());
            AddCustomizeItems(m, t);
            return m;
        }

        // ── 내 마음대로 바꾸기 (탭 옮기기·이름 바꾸기) ──
        // 공식 목록(tools.json)은 그대로 두고, 내 설정에만 저장한다.

        /// <summary>"다른 탭으로 옮기기" 하위 메뉴</summary>
        private ToolStripMenuItem MoveToTabMenu(string current, Action<string> move)
        {
            var sub = new ToolStripMenuItem("다른 탭으로 옮기기");
            Theme.StyleMenu((ToolStripDropDownMenu)sub.DropDown);
            foreach (var def in TileTabs.Where(x => x.Id != current))
            {
                var target = def;
                sub.DropDownItems.Add(target.Name, null, (s, e) =>
                {
                    move(target.Id);
                    _status.Text = $"'{target.Name}' 탭으로 옮겼어요.";
                });
            }
            if (sub.DropDownItems.Count == 0) sub.Enabled = false;
            return sub;
        }

        private void AddCustomizeItems(ContextMenuStrip m, ToolSpec t)
        {
            m.Items.Add(MoveToTabMenu(TabOf(t), target =>
            {
                if (target == t.Tab) _settings.TabOf.Remove(t.Id); else _settings.TabOf[t.Id] = target;
                SaveSettings();
            }));
            m.Items.Add("이름 바꾸기", null, (s, e) =>
            {
                string name = Dialogs.Input(this, "새 이름을 적어 주세요.", NameOf(t));
                if (name == null) return;
                if (name == t.Label()) _settings.NameOf.Remove(t.Id); else _settings.NameOf[t.Id] = name;
                SaveSettings();
            });
            if (_settings.TabOf.ContainsKey(t.Id) || _settings.NameOf.ContainsKey(t.Id))
                m.Items.Add("원래대로 되돌리기", null, (s, e) =>
                {
                    _settings.TabOf.Remove(t.Id);
                    _settings.NameOf.Remove(t.Id);
                    SaveSettings();
                });
        }

        private ContextMenuStrip ShortcutMenu(Shortcut sc)
        {
            var m = Theme.NewMenu();
            m.Items.Add("열기", null, (s, e) => OpenTarget(sc.Target));
            m.Items.Add("고치기 (이름·주소·색)", null, (s, e) => EditShortcut(sc));
            m.Items.Add(MoveToTabMenu(TabOf(sc), target => { sc.Tab = target; SaveSettings(); }));
            m.Items.Add("◀ 앞으로", null, (s, e) => MoveShortcut(sc, -1));
            m.Items.Add("▶ 뒤로", null, (s, e) => MoveShortcut(sc, +1));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("삭제", null, (s, e) =>
            {
                if (Confirm($"'{sc.Name}' 버튼을 지울까요?\n(원래 파일·폴더·사이트는 그대로 있어요)"))
                {
                    _settings.Shortcuts.Remove(sc);
                    SaveSettings();
                }
            });
            return m;
        }

        // ════════════════════════════════════════════════════════
        //  도구 실행·설치
        // ════════════════════════════════════════════════════════

        private bool _installing;

        private async Task ActivateToolAsync(ToolSpec t)
        {
            if (t.Id == "timer" && t.Kind == "inside") { ShowTimer(); return; }
            if (t.Id == "pick" && t.Kind == "inside") { ShowPage(PickPage.Pick, t); return; }
            if (t.Id == "photo" && t.Kind == "inside") { ShowPhoto(t); return; }
            if (t.Id == "pass" && t.Kind == "inside") { ShowPass(t); return; }
            if (t.Id == "egg" && t.Kind == "inside") { ShowEgg(t); return; }
            if (t.Id == "class" && t.Kind == "inside") { ShowPeople(); return; }
            if (t.Id == "attendance" && AttendBook.Ready) { WithClass(ShowLink); return; }   // 폰에서 쓰는 앱이라 여기서는 잇기 QR이나 오늘 출결을 띄운다
            if (t.Id == "seat" && t.Kind == "inside") { WithClass(() => { _class.WritePage(); ShowPage(PickPage.Seat, t); }); return; }
            if (t.Kind == "soon") { Note($"'{t.Label()}'은(는) 아직 준비 중이에요."); return; }
            if (t.Kind == "web")
            {
                if (Store.IsWeb(t.Url)) OpenTarget(t.Url);
                else Note($"'{t.Label()}' 주소가 아직 등록되지 않았어요.");
                return;
            }

            var installed = Store.GetInstalled(t);
            _releases.Packages.TryGetValue(t.Id, out var pkg);

            if (installed != null)
            {
                if (IsNewer(pkg, installed))
                {
                    int answer = Dialogs.Ask(this,
                        $"'{NameOf(t)}' 새 버전({pkg.Tag})이 있어요. (지금 버전: {installed.Tag})",
                        "업데이트하고 실행", "지금 버전 실행", "취소");
                    if (answer == 2 || answer == -1) return;
                    if (answer == 0) { await InstallAsync(t, pkg, runAfter: true, ask: false); return; }
                }
                Launch(t, installed);
                return;
            }

            if (pkg != null) { await InstallAsync(t, pkg, runAfter: true); return; }

            if (_releases.Errors.TryGetValue(t.Id, out var err))
                Note($"'{t.Label()}'을(를) 설치할 수 없어요.\n\n{err}");
            else
                Note("아직 최신 버전을 확인하지 못했어요. 위의 [새로 확인]을 눌러 주세요.");
        }

        private async Task InstallAsync(ToolSpec t, PackageInfo pkg, bool runAfter, bool ask = true)
        {
            if (_busy) { Note("다른 작업이 끝난 뒤에 다시 눌러 주세요."); return; }
            if (ask)
            {
                double mb = pkg.Size / 1048576.0;
                if (!Confirm($"'{t.Label()}' {pkg.Tag}을(를) 설치할까요?\n\n" +
                             $"받을 파일: {pkg.AssetName} ({mb:0.#} MB)\n" +
                             $"받는 곳: github.com/{Store.Owner}/{t.Repo}\n\n" +
                             "받은 파일이 GitHub에 올라간 파일과 똑같은지 확인한 뒤 설치합니다.")) return;
            }

            _busy = _installing = true;
            _refreshButton.Enabled = false;
            var progress = new Progress<int>(p => _status.Text = $"{t.Label()} 내려받는 중… {p}%");
            try
            {
                var receipt = await GitHub.InstallAsync(t, pkg, progress);
                _status.Text = $"{t.Label()} {pkg.Tag} 설치를 마쳤습니다.";
                RenderAll();
                if (runAfter) Launch(t, receipt);
            }
            catch (Exception ex)
            {
                _status.Text = $"{t.Label()} 설치를 마치지 못했습니다.";
                Note(Friendly(ex, "설치하지 못했습니다."));
            }
            finally
            {
                _busy = _installing = false;
                _refreshButton.Enabled = true;
                RenderAll();
            }
        }

        private void Launch(ToolSpec t, Installed r)
        {
            string exe = Store.ExeFullPath(t, r);
            if (!File.Exists(exe)) { Note("설치된 파일을 찾지 못했습니다. 다시 설치해 주세요."); return; }
            try
            {
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });
                _status.Text = $"{t.Label()}을(를) 실행했습니다.";
            }
            catch (Exception)
            {
                Note("실행하지 못했습니다. 학교 PC의 실행 제한이 있는지 확인해 주세요.");
            }
        }

        // ════════════════════════════════════════════════════════
        //  새로 확인 (도구 목록 + 최신 버전)
        // ════════════════════════════════════════════════════════

        private async Task RefreshAsync(bool force)
        {
            if (_busy) return;
            _busy = true;
            _refreshButton.Enabled = false;
            var notes = new List<string>();
            int missed = 0;
            try
            {
                // 1) 도구 목록
                _status.Text = "도구 목록을 확인하는 중…";
                var skipped = new List<string>();
                try { _catalog = await GitHub.FetchCatalogAsync(skipped); }
                catch (Exception ex) { missed++; notes.Add(Friendly(ex, "도구 목록을 받지 못해 저장된 목록을 씁니다.")); }
                if (skipped.Count > 0) notes.Add($"도구 목록에서 {skipped.Count}개를 건너뜀 ({string.Join(", ", skipped)})");

                // 2) 최신 버전: 저절로 할 때는 가볍게, [새로 확인]을 누르면 자세히 확인한다
                var apps = _catalog.Tools.Where(t => t.Kind == "app").ToList();
                var checks = apps.Concat(new[] { SelfUpdate.Spec }).ToList(); // 한결 자신도 같이 확인
                bool fresh = Store.IsFresh(_releases);
                var toCheck = force || !fresh
                    ? checks
                    : checks.Where(t => !_releases.Packages.ContainsKey(t.Id) && !_releases.Errors.ContainsKey(t.Id)).ToList();

                if (toCheck.Count > 0)
                {
                    _status.Text = "최신 버전을 확인하는 중…";
                    RenderAll();
                    // 확인하지 못한 도구는 지난번에 알아낸 것을 그대로 쓴다
                    var next = new ReleaseCache();
                    foreach (var t in checks)
                    {
                        if (_releases.Packages.TryGetValue(t.Id, out var p)) next.Packages[t.Id] = p;
                        else if (_releases.Errors.TryGetValue(t.Id, out var e)) next.Errors[t.Id] = e;
                    }
                    using (var gate = new SemaphoreSlim(3))
                    {
                        var jobs = toCheck.Select(async t =>
                        {
                            await gate.WaitAsync();
                            _releases.Packages.TryGetValue(t.Id, out var known);
                            try { return (t.Id, Pkg: force ? await GitHub.CheckAsync(t) : await GitHub.CheckLightAsync(t, known), Err: (string)null); }
                            catch (Exception ex) { return (t.Id, Pkg: (PackageInfo)null, Err: Friendly(ex, "확인하지 못했습니다.")); }
                            finally { gate.Release(); }
                        }).ToList();
                        foreach (var r in await Task.WhenAll(jobs))
                        {
                            if (r.Pkg == null) missed++;
                            if (r.Pkg != null) { next.Packages[r.Id] = r.Pkg; next.Errors.Remove(r.Id); }
                            else if (!next.Packages.ContainsKey(r.Id)) next.Errors[r.Id] = r.Err;
                        }
                    }
                    // 하나라도 못 했으면 확인 시각을 남기지 않아서, 잠시 뒤에 다시 확인한다
                    if (missed == 0) next.CheckedAt = DateTime.UtcNow.ToString("o");
                    _releases = next;
                    try { Store.WriteJson(Store.ReleaseFile, _releases); } catch (Exception) { }
                }

                int updates = Updates().Count;
                string summary = updates > 0 ? $"업데이트할 것이 {updates}개 있어요. 빨간 숫자를 눌러 보세요." : "모든 도구가 최신 상태입니다.";
                int failed = _releases.Errors.Keys.Count(id => id != SelfUpdate.Key);
                if (failed > 0) summary += $" (확인 안 된 도구 {failed}개 · 오른쪽 클릭으로 이유 보기)";
                if (force && missed > 0) notes.Add($"{missed}개는 지금 확인하지 못했어요. 잠시 뒤에 저절로 다시 확인할게요.");
                if (force) _updateLater = false;
                ShowUpdateBar();
                _status.Text = string.Join("  ", new[] { summary }.Concat(notes));
            }
            finally
            {
                _busy = false;
                _refreshButton.Enabled = true;
                RenderAll();
                // 아침에 컴퓨터를 막 켜서 인터넷이 늦게 붙는 일이 많다: 1분 뒤, 5분 뒤에 다시. 잘 됐으면 3시간마다.
                _retry = missed > 0 ? _retry + 1 : 0;
                Again(_retry == 0 ? 180 : _retry == 1 ? 1 : _retry == 2 ? 5 : 60);
            }
        }

        // ════════════════════════════════════════════════════════
        //  업데이트 알림 (빨간 숫자)
        // ════════════════════════════════════════════════════════

        private class UpdateItem { public ToolSpec Tool; public PackageInfo Pkg; public string From; }

        /// <summary>업데이트할 수 있는 것 (숨긴 도구는 빼고, 한결 자신도 넣는다)</summary>
        private List<UpdateItem> Updates()
        {
            var list = new List<UpdateItem>();
            if (_releases.Packages.TryGetValue(SelfUpdate.Key, out var self) && SelfUpdate.IsNewer(self))
                list.Add(new UpdateItem { Tool = SelfUpdate.Spec, Pkg = self, From = "v" + SelfUpdate.CurrentText });
            foreach (var t in OrderedTools().Where(x => x.Kind == "app" && !_settings.Hidden.Contains(x.Id)))
            {
                var have = Store.GetInstalled(t);
                if (have != null && _releases.Packages.TryGetValue(t.Id, out var pkg) && IsNewer(pkg, have))
                    list.Add(new UpdateItem { Tool = t, Pkg = pkg, From = have.Tag });
            }
            return list;
        }

        private string UpdateName(UpdateItem u) => u.Tool.Id == SelfUpdate.Key ? u.Tool.Name : NameOf(u.Tool);

        /// <summary>빨간 숫자를 지금 상태에 맞춘다: 머리줄, 탭 이름, 작업 표시줄 아이콘</summary>
        private void ShowBadges()
        {
            var list = Updates();
            _badge.Count = list.Count;
            _tips.SetToolTip(_badge, $"업데이트할 수 있어요 ({list.Count})\n\n" +
                string.Join("\n", list.Select(u => $"· {UpdateName(u)}   {u.From} → {u.Pkg.Tag}")) + "\n\n누르면 골라서 업데이트해요");
            foreach (Control c in _tabBar.Controls) c.Invalidate();
            TaskbarBadge.Show(this, list.Count);
        }

        private ContextMenuStrip UpdateMenu()
        {
            var m = Theme.NewMenu();
            foreach (var u in Updates())
            {
                var item = u;
                m.Items.Add($"{UpdateName(u)}  {u.From} → {u.Pkg.Tag}  업데이트", null, async (s, e) =>
                {
                    if (item.Tool.Id == SelfUpdate.Key) await UpdateSelfAsync();
                    else await InstallAsync(item.Tool, item.Pkg, runAfter: false, ask: false);
                });
            }
            return m;
        }

        // ════════════════════════════════════════════════════════
        //  한결 자기 업데이트
        // ════════════════════════════════════════════════════════

        private Panel BuildUpdateBar()
        {
            _updateBar.Height = Px(50);
            _updateBar.BackColor = Theme.AccentSoft;
            _updateBar.Padding = new Padding(Px(22), Px(6), Px(18), Px(6));

            _updateText.Dock = DockStyle.Fill;
            _updateText.TextAlign = ContentAlignment.MiddleLeft;
            _updateText.AutoEllipsis = true;
            _updateText.Font = Theme.Body(11);
            _updateText.ForeColor = Theme.Text;

            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
            _updateButton = Theme.FlatButton("지금 업데이트", primary: true);
            _updateButton.Click += async (s, e) => await UpdateSelfAsync();
            var later = Theme.FlatButton("나중에");
            later.Click += (s, e) => { _updateLater = true; ShowUpdateBar(); };
            buttons.Controls.AddRange(new Control[] { _updateButton, later });

            _updateBar.Controls.Add(_updateText);
            _updateBar.Controls.Add(buttons);
            return _updateBar;
        }

        /// <summary>새 버전이 있으면 알림 줄을 보여 주고, 없으면 숨긴다.</summary>
        private void ShowUpdateBar()
        {
            _releases.Packages.TryGetValue(SelfUpdate.Key, out var pkg);
            bool show = !_updateLater && SelfUpdate.IsNewer(pkg);
            if (show) _updateText.Text = $"한결 새 버전이 나왔어요: {pkg.Tag} (지금 버전: v{SelfUpdate.CurrentText})";
            _updateBar.Visible = show;
        }

        private async Task UpdateSelfAsync()
        {
            if (_busy) { Note("다른 작업이 끝난 뒤에 다시 눌러 주세요."); return; }
            if (!_releases.Packages.TryGetValue(SelfUpdate.Key, out var pkg)) return;

            _busy = _installing = true;
            _refreshButton.Enabled = _updateButton.Enabled = false;
            var progress = new Progress<int>(p => _status.Text = $"한결 새 버전 내려받는 중… {p}%");
            string problem = null;
            try
            {
                await SelfUpdate.ApplyAsync(pkg, progress);
            }
            catch (Exception ex)
            {
                problem = Friendly(ex, "업데이트하지 못했습니다.");
            }
            finally
            {
                _busy = _installing = false;
                _refreshButton.Enabled = _updateButton.Enabled = true;
            }

            if (problem == null) { _leaving = true; Close(); return; } // 새 한결이 이어서 켜진다

            _status.Text = "한결 업데이트를 마치지 못했습니다.";
            if (Dialogs.Ask(this, problem + "\n\n배포 페이지에서 직접 받을 수도 있어요.", "확인", "배포 페이지 열기") == 1)
                OpenTarget(SelfUpdate.ReleasePage);
        }

        // ════════════════════════════════════════════════════════
        //  편집 (순서·숨기기)
        // ════════════════════════════════════════════════════════

        private void ToggleEdit()
        {
            _editing = !_editing;
            _editButton.Text = _editing ? "편집 끝내기" : "목록 편집";
            _status.Text = _editing ? "편집 중: 타일을 누르면 순서를 바꾸거나 숨길 수 있어요." : "편집을 마쳤습니다. 바꾼 내용은 자동으로 저장됐어요.";
            RenderAll();
        }

        private void MoveTool(ToolSpec t, int delta)
        {
            var order = OrderedTools();
            var same = order.Where(x => TabOf(x) == TabOf(t)).ToList();
            int i = same.IndexOf(t), j = i + delta;
            if (i < 0 || j < 0 || j >= same.Count) return;
            int a = order.IndexOf(t), b = order.IndexOf(same[j]);
            var tmp = order[a]; order[a] = order[b]; order[b] = tmp;
            // 지금 목록에 없는 도구의 순서 기록도 버리지 않는다
            var known = new HashSet<string>(AllTools().Select(x => x.Id));
            _settings.Order = order.Select(x => x.Id).Concat(_settings.Order.Where(id => !known.Contains(id))).ToList();
            SaveSettings();
        }

        private void MoveShortcut(Shortcut sc, int delta)
        {
            // 같은 탭 안에서 이웃한 바로가기와 자리를 바꾼다
            var list = _settings.Shortcuts;
            var same = list.Where(x => TabOf(x) == TabOf(sc)).ToList();
            int i = same.IndexOf(sc), j = i + delta;
            if (i < 0 || j < 0 || j >= same.Count) return;
            int a = list.IndexOf(sc), b = list.IndexOf(same[j]);
            list[a] = same[j];
            list[b] = sc;
            SaveSettings();
        }

        private void EditShortcut(Shortcut sc)
        {
            using (var d = new ShortcutDialog(sc))
            {
                if (d.ShowDialog(this) != DialogResult.OK || d.Result == null) return;
                int i = _settings.Shortcuts.IndexOf(sc);
                d.Result.Tab = sc.Tab;
                if (i >= 0) _settings.Shortcuts[i] = d.Result;
                SaveSettings();
            }
        }

        private void AddShortcut(string tabId)
        {
            using (var d = new ShortcutDialog())
            {
                if (d.ShowDialog(this) == DialogResult.OK && d.Result != null)
                {
                    d.Result.Tab = tabId;
                    _settings.Shortcuts.Add(d.Result);
                    SaveSettings();
                }
            }
        }

        private bool SaveSettings()
        {
            if (!SaveSettingsQuiet()) return false;
            RenderAll();
            return true;
        }

        /// <summary>저장만 하고 화면은 다시 그리지 않는다.</summary>
        private bool SaveSettingsQuiet()
        {
            try
            {
                Store.SaveSettings(_settings);
                return true;
            }
            catch (Exception)
            {
                Note("내 설정을 저장하지 못했습니다. 저장 공간을 확인해 주세요.");
                return false;
            }
        }

        // ════════════════════════════════════════════════════════
        //  수업 자료 폴더
        // ════════════════════════════════════════════════════════

        private async Task ChooseLessonFolderAsync()
        {
            using (var d = new FolderBrowserDialog
            {
                Description = "추가할 수업 자료 폴더를 골라 주세요. 안에 든 폴더까지 단계별로 보여 줘요.",
                ShowNewFolderButton = false,
                SelectedPath = _settings.LessonItems.LastOrDefault(Directory.Exists) ?? ""
            })
                if (d.ShowDialog(this) == DialogResult.OK) await AddLessonsAsync(new[] { d.SelectedPath });
        }

        private async Task ChooseLessonFilesAsync()
        {
            using (var d = new OpenFileDialog
            {
                Title = "추가할 수업 자료 고르기 (Ctrl을 누른 채 여러 개)",
                Multiselect = true,
                Filter = "수업 자료|" + LessonFiles.Patterns
            })
                if (d.ShowDialog(this) == DialogResult.OK) await AddLessonsAsync(d.FileNames);
        }

        /// <summary>폴더와 파일을 연결 목록에 더한다. 있던 것은 그대로 둔다.</summary>
        private async Task AddLessonsAsync(IEnumerable<string> paths)
        {
            int added = 0, already = 0, cannot = 0;
            foreach (var path in paths)
            {
                if (!Store.IsLocal(path) || !(Directory.Exists(path) || (File.Exists(path) && LessonFiles.KindOf(path) != null))) cannot++;
                else if (LessonTree.Add(_settings.LessonItems, path) | LessonTree.Unhide(_settings.LessonHidden, path)) added++;
                else already++;
            }
            if (added > 0 && SaveSettings()) await ScanLessonsAsync();
            var said = new List<string>();
            if (added > 0) said.Add($"수업 자료 {added}개를 추가했어요.");
            if (already > 0) said.Add($"{already}개는 이미 목록에 있어요.");
            if (cannot > 0) said.Add($"{cannot}개는 추가하지 못했어요. 이 컴퓨터의 폴더나 HTML·PPT·PDF·한글 같은 문서만 넣을 수 있어요.");
            if (cannot > 0) Note(string.Join("\n", said)); else _status.Text = string.Join("  ", said);
        }

        /// <summary>수업 자료를 오른쪽 클릭했을 때. 빼기는 이 화면에서만 안 보이게 하는 것이고 파일은 건드리지 않는다.</summary>
        private ContextMenuStrip LessonMenu(TreeNode node)
        {
            string path = node.Name;
            if (path.Length == 0) return null;
            bool file = node.Tag is string;
            var m = Theme.NewMenu();
            m.Closed += (s, e) => BeginInvoke(new Action(m.Dispose));
            if (file) m.Items.Add("열기", null, (s, e) => OpenTarget(path));
            string folder = file ? Path.GetDirectoryName(path) : path;
            if (Directory.Exists(folder)) m.Items.Add(file ? "들어 있는 폴더 열기" : "폴더 열기", null, (s, e) => OpenTarget(folder));
            m.Items.Add("목록에서 빼기 (파일은 그대로)", null, async (s, e) =>
            {
                int links = _settings.LessonItems.Count(x => LessonTree.Covers(path, x));
                if (links > 1 && !Confirm($"이 안에 연결한 수업 자료 {links}개를 모두 목록에서 뺄까요?\n컴퓨터에 있는 파일은 지워지지 않아요.")) return;
                LessonTree.Remove(_settings.LessonItems, _settings.LessonHidden, path);
                if (SaveSettings()) await ScanLessonsAsync();
            });
            int hidden = file ? 0 : _settings.LessonHidden.Count(x => LessonTree.Covers(path, x));
            if (hidden > 0)
                m.Items.Add($"뺐던 자료 {hidden}개 다시 보이기", null, async (s, e) =>
                {
                    _settings.LessonHidden.RemoveAll(x => LessonTree.Covers(path, x));
                    if (SaveSettings()) await ScanLessonsAsync();
                });
            return m.Items.Count > 0 ? m : null;
        }

        private async Task ScanLessonsAsync()
        {
            _lessonScan?.Cancel();
            var run = new CancellationTokenSource();
            _lessonScan = run;

            var items = _settings.LessonItems.ToList();
            if (items.Count == 0)
            {
                _lessonFiles = new List<string>();
                _lessonMissing = new List<string>();
                ShowLessonKinds();
                ShowLessonTree();
                _lessonInfo.Text = "[폴더 추가]나 [파일 추가]를 누르거나, 폴더와 파일을 아래 빈칸에 끌어다 놓으세요. 여러 개 넣을 수 있어요.";
                return;
            }
            _lessonInfo.Text = "수업 자료를 찾는 중…";
            try
            {
                var missing = new List<string>();
                var files = await Task.Run(() => LessonFiles.FindAll(items, missing, run.Token), run.Token);
                if (run.IsCancellationRequested || IsDisposed) return;
                var hidden = _settings.LessonHidden;
                files.RemoveAll(f => hidden.Any(h => LessonTree.Covers(h, f)));
                _lessonFiles = files.Take(LessonFiles.Limit).ToList();
                _lessonMissing = missing;
                if (_lessonFiles.All(f => LessonFiles.KindOf(f) != _lessonKind)) _lessonKind = null;
                ShowLessonKinds();
                ShowLessonTree();
                _lessonInfo.Text = (files.Count == 0
                        ? "연결한 곳에서 수업 자료(HTML·PPT·PDF·한글 등)를 찾지 못했어요"
                        : $"자료 {_lessonFiles.Count:N0}개{(files.Count > _lessonFiles.Count ? "까지만 보여요" : "")}  ·  한 번 누르면 열려요")
                    + (missing.Count > 0 ? $"  ·  {missing.Count}곳은 지금 찾을 수 없어요" : "") + "  ·  빼려면 폴더나 파일을 오른쪽 클릭";
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (!IsDisposed) _lessonInfo.Text = "수업 자료를 읽지 못했습니다. 폴더 위치나 드라이브 연결을 확인해 주세요.";
            }
        }

        /// <summary>전체 · HTML · PPT … 단추. 두 종류 이상 있을 때만 보인다.</summary>
        private void ShowLessonKinds()
        {
            while (_lessonKinds.Controls.Count > 0) _lessonKinds.Controls[0].Dispose();
            var have = LessonFiles.Kinds.Select(k => (Kind: k, Count: _lessonFiles.Count(f => LessonFiles.KindOf(f) == k))).Where(x => x.Count > 0).ToList();
            _lessonKinds.Visible = have.Count > 1;
            if (have.Count < 2) return;
            void Add(string text, string kind)
            {
                var b = Theme.FlatButton(text, primary: _lessonKind == kind);
                b.Click += (s, e) =>
                {
                    _lessonKind = kind;
                    ShowLessonTree();
                    BeginInvoke(new Action(ShowLessonKinds));   // 누른 단추를 그 자리에서 지우지 않도록 조금 뒤에
                };
                _lessonKinds.Controls.Add(b);
            }
            Add($"전체 {_lessonFiles.Count}", null);
            foreach (var x in have) Add($"{x.Kind} {x.Count}", x.Kind);
        }

        private void ShowLessonTree()
        {
            var files = _lessonFiles.Where(f => _lessonKind == null || LessonFiles.KindOf(f) == _lessonKind).ToList();
            var root = LessonTree.Build(_settings.LessonItems, files, _lessonMissing, showEmpty: _lessonKind == null);

            // 펼치고 접어 둔 모습은 다시 그려도 그대로
            var was = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            void Remember(TreeNodeCollection nodes)
            {
                foreach (TreeNode n in nodes) if (n.Nodes.Count > 0) { was[n.Name] = n.IsExpanded; Remember(n.Nodes); }
            }
            Remember(_lessonTree.Nodes);

            _lessonTree.BeginUpdate();
            _lessonTree.Nodes.Clear();
            AddLessonNodes(_lessonTree.Nodes, root, was, files.Count <= 30);   // 많지 않으면 펼쳐서 바로 보이게
            if (_lessonTree.Nodes.Count > 0) _lessonTree.Nodes[0].EnsureVisible();
            _lessonTree.EndUpdate();
        }

        private static void AddLessonNodes(TreeNodeCollection nodes, LessonNode from, Dictionary<string, bool> was, bool open)
        {
            foreach (var f in from.Folders)
            {
                var n = nodes.Add(f.Path, f.Missing ? f.Name + "   (지금 찾을 수 없어요)" : f.Name);
                n.ToolTipText = f.Path;
                if (f.Missing) n.ForeColor = Theme.SubText;
                AddLessonNodes(n.Nodes, f, was, open);
                if (was.TryGetValue(f.Path, out bool before) ? before : open) n.Expand();
            }
            foreach (var file in from.Files)
                nodes.Add(new TreeNode(LessonFiles.Title(file)) { Name = file, Tag = file, ToolTipText = file });
        }

        // ════════════════════════════════════════════════════════
        //  공통 도우미
        // ════════════════════════════════════════════════════════

        private void OpenTarget(string target)
        {
            bool web = Store.IsWeb(target);
            if (!web && !(Store.IsLocal(target) && (File.Exists(target) || Directory.Exists(target))))
            {
                Note("파일이나 폴더를 찾지 못했습니다. 위치가 바뀌었는지 확인해 주세요.\n\n" + target);
                return;
            }
            try
            {
                var psi = new ProcessStartInfo(target) { UseShellExecute = true };
                if (!web && File.Exists(target)) psi.WorkingDirectory = Path.GetDirectoryName(target);
                Process.Start(psi);
            }
            catch (Exception)
            {
                Note("열지 못했습니다. 이 파일을 열 프로그램이 정해져 있는지 확인해 주세요.");
            }
        }

        // ════════════════════════════════════════════════════════
        //  메모 · 타이머 · 뽑기
        // ════════════════════════════════════════════════════════

        private void ShowMemo()
        {
            if (_memo == null)
            {
                _memo = new MemoForm(_memos, ShowMain, _attend, ShowLink) { Icon = Icon };
                _memo.FormClosed += (s, e) =>
                {
                    _memo = null;
                    if (_leaving || e.CloseReason != CloseReason.UserClosing) return;
                    if (Visible) { _memos.Open = false; _memos.Save(); }
                    else { _leaving = true; Close(); }   // 마지막 창이었으면 한결도 끈다. 메모 창은 다음에 켤 때 다시 뜬다
                };
                _memos.Open = true;
                _memo.Show();
            }
            Front(_memo);
        }

        // ── 급식 ───────────────────────────────────────────────

        /// <summary>[급식]은 학교와 나이스 인증키를 둘 다 넣었을 때만 보인다.</summary>
        private void ShowLunchButton()
        {
            bool ready = _settings.School != null && _settings.School.IsValid() && KeyVault.Has(KeyVault.Neis);
            _lunchButton.Visible = ready;
            if (!ready) _lunch?.Dismiss();
        }

        private void PeekLunch()
        {
            if (_lunch == null)
                _lunch = new LunchForm((from, to) => Neis.MealsAsync(_settings.School, from, to, KeyVault.Get(KeyVault.Neis))) { Icon = Icon };
            _lunch.Peek(_lunchButton.RectangleToScreen(_lunchButton.ClientRectangle));
            _away = 0;
            _lunchWatch.Start();
        }

        /// <summary>잠깐 띄운 급식 창은 마우스가 단추와 창을 모두 벗어나면 닫는다.</summary>
        private void WatchLunch()
        {
            if (_lunch == null || !_lunch.Visible || _lunch.Pinned) { _lunchWatch.Stop(); return; }
            var over = _lunchButton.RectangleToScreen(_lunchButton.ClientRectangle);
            var card = _lunch.Bounds;
            card.Inflate(0, Px(8));   // 단추에서 창으로 건너가는 틈
            if (over.Contains(Cursor.Position) || card.Contains(Cursor.Position)) { _away = 0; return; }
            if (++_away >= 3) { _lunchWatch.Stop(); _lunch.Dismiss(); }
        }

        // ── 우리 반 명렬 ───────────────────────────────────────

        /// <summary>
        /// 명렬이 필요한 담임 도구를 연다. 명렬이 아직 없으면 먼저 넣자고 한 번 물어본다.
        /// 앞으로 명렬을 쓰는 담임 도구를 만들면 여기를 거쳐 연다.
        /// </summary>
        private void WithClass(Action open)
        {
            if (_class.Any || _settings.NoRoster) { open(); return; }
            int a = Dialogs.Ask(this, "먼저 우리 반 명렬을 넣을까요?\n한 번만 넣으면 자리 바꾸기와 출석에서 같이 써요. 전출·전입도 거기서 한 번만 고치면 돼요.", "명렬 넣기", "명렬 없이 열기");
            if (a == 0) ShowClass(open);
            else if (a == 1) { _settings.NoRoster = true; Store.SaveSettings(_settings); open(); }
        }

        private void ShowClass(Action then = null)
        {
            if (_classForm == null)
            {
                _classForm = new ClassForm(_class) { Icon = Icon };
                _classForm.FormClosed += (s, e) => _classForm = null;
                _classForm.Stored += () =>
                {
                    if (_settings.NoRoster) { _settings.NoRoster = false; Store.SaveSettings(_settings); }
                    if (then != null) { then(); return; }
                    if (_linking != null) { Front(_linking); return; }   // 열려 있는 출석 창이 새 QR로 바뀌어 있다
                    if (_attend.Met && _attend.PhoneRev != _class.Rev
                        && Dialogs.Ask(this, "명렬을 저장했어요. 자리 바꾸기에는 바로 들어가요.\n폰 출석 앱도 똑같이 맞추려면 QR을 한 번 찍어 주세요.", "QR 띄우기", "나중에") == 0) ShowLink();
                    else if (!_attend.Met) Note("명렬을 저장했어요. 이제 [자리 바꾸기]와 [출석]을 바로 쓸 수 있어요.");
                };
                _classForm.Show();
            }
            Front(_classForm);
        }

        /// <summary>폰 출결과 잇는 창. 이어지면 메모장에 '오늘 출결' 칸이 생긴다. [출석] 타일과 메모장의 ··· 메뉴에서 연다.</summary>
        private void ShowLink()
        {
            if (_linking == null)
            {
                try { _linking = new LinkDialog(_attend, _class) { Icon = Icon }; }
                catch (Exception) { Note("열쇠를 저장하지 못해서 폰과 이을 수 없어요. 디스크가 꽉 찼는지 봐 주세요."); return; }
                _linking.FormClosed += (s, e) => _linking = null;
                _linking.JustMet += ShowMemo;
                _linking.OpenClass += () => ShowClass();
                _linking.OpenHelp += () => { var t = AllTools().Find(x => x.Id == "attendance"); if (t != null) HelpDialog.ShowFor(this, t); };
                _linking.Show();
            }
            Front(_linking);
        }

        private void ShowTimer()
        {
            if (_timer == null)
            {
                _timer = new TimerForm { Icon = Icon };
                _timer.FormClosed += (s, e) => _timer = null;
                _timer.Show();
            }
            Front(_timer);
        }

        private void ShowPage(string page, ToolSpec t)
        {
            try { PickPage.Open(page); }
            catch (Exception) { Note($"'{NameOf(t)}' 화면을 열지 못했어요. 백신이나 학교 PC의 실행 제한 때문일 수 있어요."); }
        }

        /// <summary>사진관: 이 컴퓨터 안의 작은 사진관을 열고 엣지 창으로 띄운다.</summary>
        private void ShowPhoto(ToolSpec t)
        {
            try { PickPage.OpenApp(PhotoServer.Start()); }
            catch (Exception) { Note($"'{NameOf(t)}'을(를) 열지 못했어요. 백신이나 학교 PC의 실행 제한 때문일 수 있어요."); }
        }

        /// <summary>확인증: 명렬에서 학생을 골라 급식 우선 확인증, 외출증·조퇴증을 바로 인쇄한다.</summary>
        private void ShowPass(ToolSpec t)
        {
            try { PickPage.OpenApp(PhotoServer.StartPass()); }
            catch (Exception) { Note($"'{NameOf(t)}' 화면을 열지 못했어요. 백신이나 학교 PC의 실행 제한 때문일 수 있어요."); }
        }

        /// <summary>알깨기: 학급이 함께 키우는 알 도감</summary>
        private void ShowEgg(ToolSpec t)
        {
            try { PickPage.OpenEgg(); }
            catch (Exception) { Note($"'{NameOf(t)}' 화면을 열지 못했어요. 백신이나 학교 PC의 실행 제한 때문일 수 있어요."); }
        }

        // ── 학생 명단 ──

        private void ShowPeople()
        {
            try { PickPage.OpenApp(PhotoServer.StartPeople()); }
            catch (Exception) { Note("'학생 명단' 화면을 열지 못했어요. 백신이나 학교 PC의 실행 제한 때문일 수 있어요."); }
        }

        /// <summary>학생 명단 화면이 우리 반 명렬을 읽고 채울 수 있게 잇는다. 화면의 부탁은 다른 스레드에서 온다.</summary>
        private void JoinPeople()
        {
            T Here<T>(Func<T> work)
            {
                if (!InvokeRequired) return work();
                try { return (T)Invoke(work); }
                catch (InvalidOperationException) when (IsDisposed || !IsHandleCreated) { throw new ToolboxException("한결이 꺼지는 중이에요."); }
            }
            PassDesk.OurClass = () => Here(() => new KeyValuePair<string, List<object[]>>(_class.Name, _class.Here().Select(s => new object[] { s.No, s.Name }).ToList()));
            PassDesk.OpenOurClass = () => BeginInvoke(new Action(() => ShowClass()));
            PassDesk.FillOurClass = (g, c, room) => Here(() =>
            {
                if (_classForm != null) throw new ToolboxException("열려 있는 '우리 반 명렬' 창을 먼저 닫아 주세요.");
                try { _class.Match($"{g}학년 {c}반", room); }
                catch (IOException) { throw new ToolboxException("저장하지 못했어요. 디스크 공간이나 백신을 확인해 주세요."); }
                if (_settings.NoRoster) { _settings.NoRoster = false; SaveSettingsQuiet(); }
                return true;
            });
        }

        // ── 빠른 학생 검색 ──
        private HotKey _hotKey;
        private FinderForm _finder;

        private void StartFinder()
        {
            _hotKey = new HotKey(() =>
            {
                if (_finder == null || _finder.IsDisposed)
                    _finder = new FinderForm(_settings, SaveSettingsQuiet) { OpenRoster = ShowPeople };
                _finder.Toggle();
            });
            _hotKey.Use(_settings.NameKey);
            _ = Task.Run(() => PassDesk.Freshen());
        }

        // ── 일정 알림 ──
        private AlarmWatch _alarm;
        private AlarmForm _corner, _center;

        private void StartAlarm()
        {
            _alarm = new AlarmWatch(_settings);
            _alarm.ShowMorning = items => Ring(items, true);
            _alarm.ShowItems = items =>
            {
                var big = items.Where(i => i.Big).ToList();
                var small = items.Where(i => !i.Big).ToList();
                if (small.Count > 0) Ring(small, false);
                if (big.Count > 0) Ring(big, false);
            };
            _alarm.Start();
        }

        private void Ring(List<AlarmWatch.Item> items, bool morning)
        {
            bool big = !morning && items[0].Big;
            var f = big ? _center : _corner;
            if (f == null || f.IsDisposed)
            {
                f = new AlarmForm(big) { Later = i => _alarm.Later(i), OpenCalendar = () => { ShowMain(); if (HasTab(CalendarId)) SelectTab(CalendarId); } };
                if (big) _center = f; else _corner = f;
            }
            f.Add(items, morning);
        }

        /// <summary>숨었거나 줄어든 한결 큰 창을 다시 앞으로</summary>
        public void ShowMain() { if (!Visible) Show(); Front(this); }

        private static void Front(Form f)
        {
            if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
            f.BringToFront();
            f.Activate();
        }

        private void ShowSettings()
        {
            bool restart;
            using (var d = new SettingsDialog(_settings, SaveSettingsQuiet, _hotKey))
            {
                d.ShowDialog(this);
                restart = d.RestartWanted;
            }
            // 학교나 인증키가 바뀌었을 수 있다
            ShowLunchButton();
            _lunch?.Forget();
            if (_calendar != null) { var reload = _calendar.ReloadAsync(); }
            _alarm?.Reread();
            if (!restart) return;
            if (_installing) { Note("도구를 내려받는 중이라 지금은 다시 켤 수 없어요.\n글꼴은 다음에 한결을 켤 때 바뀌어요."); return; }
            try { SelfUpdate.Restart(); }
            catch (Exception) { Note("저절로 다시 켜지 못했어요. 한결을 껐다가 켜면 글꼴이 바뀌어요."); return; }
            _leaving = true;
            Close();
        }

        private void ShowHelp()
        {
            Note(
                "■ 사용법\n" +
                "· 타일을 누르면 실행돼요. 처음이면 설치부터 해요.\n" +
                "· 타일을 오른쪽 클릭하고 [사용법]을 누르면 그 도구의 설명서가 나와요. 업데이트·숨기기도 여기에 있어요.\n" +
                "· 타일을 끌어서 순서를 바꾸거나, 탭 이름 위에 놓아서 다른 탭으로 옮길 수 있어요.\n" +
                "· 탭 이름도 끌어서 순서를 바꿀 수 있어요.\n" +
                "· [목록 편집]으로 안 쓰는 도구를 숨길 수 있어요.\n" +
                "· 도구를 오른쪽 클릭하면 다른 탭으로 옮기거나 이름을 바꿀 수 있어요.\n" +
                "· 탭을 오른쪽 클릭하면 탭 이름 바꾸기·순서·삭제, [+ 탭]으로 새 탭 만들기. (모두 내 컴퓨터에만 적용)\n" +
                "· [내 목록]에는 자주 쓰는 사이트·파일·폴더를 직접 추가할 수 있어요.\n" +
                "· 켜면 저절로 새 버전을 확인해요. 업데이트가 있으면 빨간 숫자가 뜨고, 마우스를 올리면 무엇인지 나와요. 누르면 업데이트할 수 있어요.\n" +
                "· [설정]에 우리 학교와 나이스 인증키를 넣으면 [급식] 단추가 보여요. 올리면 잠깐 뜨고, 누르면 따로 띄워 둬요.\n" +
                "· 빠른 학생 검색: 어디서든 단축키(처음에는 Ctrl + Shift + F)를 누르고 이름을 치면 학년·반·번호까지 복사해요.\n" +
                "· [학사일정] 탭에서 학사일정과 구글 캘린더를 같이 보고 일정을 추가해요. 시각이 있는 일정은 시작하기 전에 알려 줘요 ([설정]에서 끌 수 있어요). '바로 저장'으로 연결하면 고치고 지우는 것까지 구글에 바로 반영돼요.\n" +
                "· [설정]에서 윈도우를 켤 때 한결도 같이 켜지게 할 수 있어요.\n" +
                "· [설정]에서 우리 학교·글꼴·아이콘을 고르고 AI API 키를 넣을 수 있어요. 키는 이 컴퓨터에만 암호화해서 저장돼요.\n\n" +
                "■ '알 수 없는 게시자' 경고가 뜨면\n" +
                "개인이 만든 무료 프로그램이라 윈도우가 처음 보는 프로그램으로 알려 주는 거예요.\n" +
                "[추가 정보] → [실행]을 누르면 됩니다. 학교 PC에서 막히면 보안 설정을 바꾸지 말고 정보 담당 선생님께 문의해 주세요.\n\n" +
                "■ 내 자료가 저장되는 곳\n" + Store.Root + "\n\n" +
                "(한결 " + SelfUpdate.CurrentText + " · 글꼴: " + Theme.FontName + ")");
        }

        internal static string Friendly(Exception ex, string fallback)
        {
            switch (ex)
            {
                case ToolboxException t: return t.Message;
                case TaskCanceledException _: return "시간이 너무 오래 걸려 멈췄습니다. 인터넷 연결을 확인해 주세요.";
                case System.Net.Http.HttpRequestException _: return "인터넷에 연결하지 못했습니다.";
                case UnauthorizedAccessException _: return "파일을 저장할 권한이 없습니다.";
                case IOException _: return "파일을 저장하지 못했습니다. 저장 공간을 확인해 주세요.";
                default: return fallback;
            }
        }

        private void Note(string text) => Dialogs.Ask(this, text, "확인");

        private bool Confirm(string text) => Dialogs.Ask(this, text, "확인", "취소") == 0;
    }
}
