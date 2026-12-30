using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 설정 창: 같이 켜기 · 우리 학교 · 글꼴 · 아이콘 · AI API 키 · 나이스 인증키
    /// 누르는 즉시 저장되므로 따로 [저장] 버튼이 없다. 학교는 settings.json, 키는 keys.json에 저장된다.
    /// </summary>
    public class SettingsDialog : Form
    {
        private readonly UserSettings _settings;
        private readonly HotKey _hotKey;
        private readonly Func<bool> _save;   // 내 설정 저장 (실패하면 안내 창을 띄우고 false)

        private readonly Label _schoolName = new SmoothLabel { AutoSize = true, Font = Theme.Title(14), Margin = new Padding(0) };
        private readonly Label _schoolInfo = new SmoothLabel { AutoSize = true, ForeColor = Theme.SubText, Margin = new Padding(0, 2, 0, 0) };
        private Button _clearSchool;

        private readonly TextBox _aiKey = KeyBox();
        private readonly ComboBox _aiPick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Plain(10) };
        private readonly TableLayoutPanel _aiRows = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, ColumnCount = 4, Margin = new Padding(0, 4, 0, 0) };
        private readonly Dictionary<string, string> _aiState = new Dictionary<string, string>(); // 회사 id → 확인 결과

        private readonly TextBox _neisKey = KeyBox();
        private readonly Label _neisState = new SmoothLabel { AutoSize = true, ForeColor = Theme.SubText, Margin = new Padding(0, 6, 0, 0) };
        private Button _clearNeis;
        private readonly List<Control> _lockWhileBusy = new List<Control>();
        private bool _busy;

        /// <summary>글꼴을 바꿔서 한결을 다시 켜야 하면 true</summary>
        public bool RestartWanted { get; private set; }

        public SettingsDialog(UserSettings settings, Func<bool> save, HotKey hotKey = null)
        {
            _hotKey = hotKey;
            _settings = settings;
            _save = save;

            Text = "설정";
            Font = Theme.Body(10);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Back;
            // 작은 화면(노트북)에서도 [닫기]가 보이도록 화면 높이에 맞춘다
            int room = Screen.FromPoint(Cursor.Position).WorkingArea.Height - Px(60);
            ClientSize = new Size(Px(640), Math.Min(Px(1010), room));

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = Px(54), FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
                Padding = new Padding(0, Px(8), Px(16), 0)
            };
            var close = Theme.FlatButton("닫기", primary: true);
            close.DialogResult = DialogResult.Cancel;
            bottom.Controls.Add(close);
            CancelButton = close;

            var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(Px(18), Px(14), Px(18), 0) };
            // Dock=Top은 나중에 넣은 것이 위로 간다
            body.Controls.Add(BuildNeis());
            body.Controls.Add(BuildAi());
            body.Controls.Add(BuildIcons());
            body.Controls.Add(BuildFont());
            body.Controls.Add(BuildFinder());
            body.Controls.Add(BuildAlarm());
            body.Controls.Add(BuildSchool());
            body.Controls.Add(BuildStartup());
            Controls.Add(body);
            Controls.Add(bottom);

            ShowSchool();
            ShowAiRows();
            ShowNeis();
            FormClosing += (s, e) => { if (_busy) e.Cancel = true; }; // 확인은 길어야 15초
            ActiveControl = close;
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        private static TextBox KeyBox() => new TextBox { MaxLength = 600, Font = Theme.Plain(10.5f), UseSystemPasswordChar = true };

        // ════════════════════════════════════════════════════════
        //  윈도우와 함께 켜기
        // ════════════════════════════════════════════════════════

        private Control BuildStartup()
        {
            var card = Card("윈도우를 켤 때 같이 켜기", "아침에 컴퓨터를 켜면 한결이 저절로 열려요. 이 컴퓨터에만 적용돼요.", out var inside);
            var toggle = Theme.FlatButton("");
            var state = new SmoothLabel { AutoSize = true, Font = Theme.Body(10.5f, true), Margin = new Padding(Px(8), Px(8), 0, 0) };
            void Look()
            {
                bool on = Startup.IsOn;
                toggle.Text = on ? "끄기" : "켜기";
                state.Text = on ? "켜져 있어요" : "꺼져 있어요";
                state.ForeColor = on ? Theme.Accent : Theme.SubText;
            }
            toggle.Click += (s, e) =>
            {
                try { Startup.Set(!Startup.IsOn); }
                catch (Exception) { Note("바꾸지 못했어요. 이 컴퓨터에서 시작 프로그램 등록이 막혀 있을 수 있어요."); }
                Look();
            };
            Look();
            inside.Controls.Add(Row(toggle, state));
            return card;
        }

        // ════════════════════════════════════════════════════════
        //  일정 알림
        // ════════════════════════════════════════════════════════

        private Control BuildAlarm()
        {
            var card = Card("일정 알림", "학사일정과 구글 캘린더 일정을 화면 오른쪽 아래에 알려 줘요.\n제목 앞에 !를 붙인 일정은 가운데에 크게 떠요. 이 컴퓨터에만 적용돼요.", out var inside);
            var minutes = new[] { 5, 10, 30, 60 };
            var before = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Plain(10), Width = Px(130), Margin = new Padding(Px(8), Px(3), 0, 0), AccessibleName = "몇 분 전에 알릴지" };
            before.Items.AddRange(minutes.Select(m => (object)(m == 60 ? "1시간 전" : m + "분 전")).ToArray());
            before.SelectedIndex = Math.Max(0, Array.IndexOf(minutes, _settings.AlarmBefore));
            var toggle = Theme.FlatButton("");
            var state = new SmoothLabel { AutoSize = true, Font = Theme.Body(10.5f, true), Margin = new Padding(Px(8), Px(8), 0, 0) };
            CheckBox Box(string text, bool on, Action<bool> set)
            {
                var b = new CheckBox { Text = text, AutoSize = true, Checked = on, Margin = new Padding(0, Px(6), 0, 0) };
                b.CheckedChanged += (s, e) => { set(b.Checked); _save(); };
                return b;
            }
            var time = new SmoothLabel { Text = "시각이 있는 일정은", AutoSize = true, Margin = new Padding(0, Px(8), 0, 0) };
            var rows = new Control[]
            {
                Row(time, before),
                Box("한결을 처음 켰을 때 오늘 일정 모아 보기", _settings.AlarmMorning, v => _settings.AlarmMorning = v),
                Box("TV에 같은 화면을 비추거나 전체 화면일 때는 모아 두기", _settings.AlarmQuiet, v => _settings.AlarmQuiet = v),
            };
            before.SelectedIndexChanged += (s, e) => { _settings.AlarmBefore = minutes[before.SelectedIndex]; _save(); };
            void Look()
            {
                bool on = _settings.AlarmOn;
                toggle.Text = on ? "끄기" : "켜기";
                state.Text = on ? "켜져 있어요" : "꺼져 있어요";
                state.ForeColor = on ? Theme.Accent : Theme.SubText;
                foreach (var r in rows) r.Enabled = on;
            }
            toggle.Click += (s, e) => { _settings.AlarmOn = !_settings.AlarmOn; if (!_save()) _settings.AlarmOn = !_settings.AlarmOn; Look(); };
            Look();
            inside.Controls.Add(Row(toggle, state));
            foreach (var r in rows) inside.Controls.Add(r);
            return card;
        }

        // ════════════════════════════════════════════════════════
        //  빠른 학생 검색
        // ════════════════════════════════════════════════════════

        private Control BuildFinder()
        {
            var card = Card("빠른 학생 검색", "어떤 프로그램을 쓰고 있든 단축키를 누르면 학생을 찾아서 복사할 수 있어요.\n[학생 명단]에 넣은 전교생, 우리 반, 동아리 명단에서 찾아요.", out var inside);
            var pick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Plain(10), Width = Px(190), Margin = new Padding(Px(8), Px(3), 0, 0), AccessibleName = "빠른 학생 검색 단축키" };
            pick.Items.AddRange(HotKey.Names);
            pick.SelectedIndex = Math.Max(0, Math.Min(HotKey.Names.Length - 1, _settings.NameKey));
            var state = new SmoothLabel { AutoSize = true, Font = Theme.Body(10.5f, true), Margin = new Padding(Px(8), Px(8), 0, 0) };
            void Look()
            {
                bool off = _settings.NameKey == HotKey.Names.Length - 1, works = _hotKey != null && _hotKey.Works;
                state.Text = off ? "" : works ? "쓸 수 있어요" : "다른 프로그램이 쓰는 단축키예요";
                state.ForeColor = works ? Theme.Accent : Theme.Notice;
            }
            pick.SelectedIndexChanged += (s, e) => { _settings.NameKey = pick.SelectedIndex; _save(); _hotKey?.Use(_settings.NameKey); Look(); };
            Look();
            inside.Controls.Add(Row(new SmoothLabel { Text = "단축키", AutoSize = true, Margin = new Padding(0, Px(8), 0, 0) }, pick, state));
            return card;
        }

        // ════════════════════════════════════════════════════════
        //  ① 우리 학교
        // ════════════════════════════════════════════════════════

        private Control BuildSchool()
        {
            var card = Card("우리 학교", "급식·학사일정을 보여 줄 때 쓸 학교예요.", out var inside);
            inside.Controls.Add(_schoolName);
            inside.Controls.Add(_schoolInfo);
            var find = Theme.FlatButton("학교 찾기", primary: true);
            find.Click += (s, e) => FindSchool();
            _clearSchool = Theme.FlatButton("지우기");
            _clearSchool.Click += (s, e) => SetSchool(null);
            inside.Controls.Add(Row(find, _clearSchool));
            return card;
        }

        private void FindSchool()
        {
            using (var d = new SchoolDialog())
                if (d.ShowDialog(this) == DialogResult.OK && d.Result != null) SetSchool(d.Result);
        }

        private void SetSchool(School s)
        {
            var before = _settings.School;
            _settings.School = s;
            if (!_save()) _settings.School = before;
            ShowSchool();
        }

        private void ShowSchool()
        {
            var s = _settings.School;
            _schoolName.Text = s == null ? "아직 고르지 않았어요" : s.Name;
            _schoolName.ForeColor = s == null ? Theme.SubText : Theme.Accent;
            _schoolInfo.Text = s == null ? "[학교 찾기]를 눌러 주세요. 전국 학교를 찾을 수 있어요." : (s.Address.Length > 0 ? s.Address : s.Region);
            _clearSchool.Visible = s != null;
        }

        // ════════════════════════════════════════════════════════
        //  ② 글꼴
        // ════════════════════════════════════════════════════════

        private Control BuildFont()
        {
            var card = Card("글꼴", "누르면 한결이 다시 켜지면서 바뀌어요.", out var inside);
            var tiles = AppFont.All.Select(f =>
            {
                var tile = new FontTile(f, f == Theme.Current);
                tile.Click += (s, e) => ChooseFont(f);
                return (Control)tile;
            }).ToArray();
            var row = Row(tiles);
            row.Margin = new Padding(0);
            inside.Controls.Add(row);
            return card;
        }

        private void ChooseFont(AppFont font)
        {
            if (_busy || font == Theme.Current) return;
            if (!font.Usable) { Note($"'{font.Name}'은(는) 이 컴퓨터에서 쓸 수 없어요. 다른 글꼴을 골라 주세요."); return; }
            if (Dialogs.Ask(this, $"글꼴을 '{font.Name}'(으)로 바꿀까요?\n한결이 잠깐 꺼졌다가 다시 켜져요.", "바꾸기", "취소") != 0) return;
            try { font.Choose(); }
            catch (Exception) { Note("글꼴을 저장하지 못했어요. 저장 공간이나 폴더 권한을 확인해 주세요.\n\n" + Store.Root); return; }
            RestartWanted = true;
            Close();
        }

        // ════════════════════════════════════════════════════════
        //  ③ 아이콘
        // ════════════════════════════════════════════════════════

        private Control BuildIcons()
        {
            var card = Card("아이콘", "누르면 바로 바뀌어요. 바탕화면에 있는 파일의 아이콘은 그대로예요.", out var inside);
            var tiles = IconSet.All.Select(x => (Control)new IconSetTile(x)).ToArray();
            for (int i = 0; i < tiles.Length; i++)
            {
                var set = IconSet.All[i];
                tiles[i].Click += (s, e) =>
                {
                    if (set == IconSet.Current) return;
                    try { set.Choose(); }
                    catch (Exception) { Note("아이콘을 저장하지 못했어요. 저장 공간이나 폴더 권한을 확인해 주세요.\n\n" + Store.Root); }
                    foreach (var t in tiles) t.Invalidate();
                };
            }
            var row = Row(tiles);
            row.Margin = new Padding(0);
            inside.Controls.Add(row);
            return card;
        }

        // ════════════════════════════════════════════════════════
        //  ④ AI API 키
        // ════════════════════════════════════════════════════════

        private Control BuildAi()
        {
            var card = Card("AI API 키", "키를 붙여넣고 [저장]을 누르면 어느 회사 키인지 알아서 찾아요. 이 컴퓨터에만 암호화해서 저장돼요.", out var inside);

            _aiKey.Width = Px(270);
            _aiKey.Margin = new Padding(0, Px(3), Px(6), 0);
            _aiPick.Width = Px(170);
            _aiPick.Margin = new Padding(0, Px(3), Px(2), 0);
            _aiPick.Items.Add("회사: 자동으로 찾기");
            _aiPick.Items.AddRange(AiProvider.All.Select(a => (object)a.Name).ToArray());
            _aiPick.SelectedIndex = 0;
            var save = Theme.FlatButton("저장", primary: true);
            save.Click += async (s, e) => await SaveAiAsync();
            EnterMeans(_aiKey, save);
            inside.Controls.Add(Row(_aiKey, _aiPick, save));
            _lockWhileBusy.Add(save);

            inside.Controls.Add(_aiRows);

            var pages = Theme.NewMenu();
            foreach (var ai in AiProvider.All)
            {
                string url = ai.KeyPage;
                pages.Items.Add(ai.Name, null, (s, e) => Open(url));
            }
            var get = Theme.FlatButton("키 받는 곳 보기");
            get.Click += (s, e) => pages.Show(get, new Point(0, get.Height));
            Disposed += (s, e) => pages.Dispose();

            var found = KeyVault.FindPumuiKeys();
            var import = Theme.FlatButton("품의 도우미 키 가져오기");
            import.Visible = found.Count > 0;
            import.Click += async (s, e) => { import.Visible = false; await ImportAsync(KeyVault.FindPumuiKeys()); };
            _lockWhileBusy.Add(import);
            inside.Controls.Add(Row(get, import));
            return card;
        }

        private async Task SaveAiAsync()
        {
            string key = KeyVault.Clean(_aiKey.Text);
            if (key.Length == 0) { Note("API 키를 붙여넣어 주세요."); return; }
            if (!KeyVault.LooksLikeKey(key)) { Note("API 키 모양이 아니에요. 키만 다시 복사해서 붙여넣어 주세요."); return; }

            var detected = AiProvider.Detect(key);
            var ai = _aiPick.SelectedIndex > 0 ? AiProvider.All[_aiPick.SelectedIndex - 1] : detected;
            if (ai == null) { Note("어느 회사 키인지 알 수 없어요. 옆 칸에서 회사를 직접 골라 주세요.\n(Mistral 키는 정해진 모양이 없어서 직접 골라야 해요)"); return; }
            if (detected != null && detected != ai &&
                Dialogs.Ask(this, $"이 키는 {detected.Name} 키처럼 보여요.\n그래도 {ai.Name} 키로 저장할까요?", "취소", "그대로 저장") != 1) return;
            if (KeyVault.Has(ai.Id) &&
                Dialogs.Ask(this, $"{ai.Name} 키가 이미 있어요. 새 키로 바꿀까요?", "바꾸기", "취소") != 0) return;

            if (!TryStore(() => KeyVault.Set(ai.Id, key))) return;
            _aiKey.Clear();
            _aiPick.SelectedIndex = 0;
            await CheckAiAsync(ai);
        }

        private async Task ImportAsync(Dictionary<string, string> keys)
        {
            foreach (var p in keys)
            {
                if (!TryStore(() => KeyVault.Set(p.Key, p.Value))) return;
                await CheckAiAsync(AiProvider.Find(p.Key));
            }
        }

        private async Task CheckAiAsync(AiProvider ai)
        {
            string key = KeyVault.Get(ai.Id);
            if (key.Length == 0) { ShowAiRows(); return; }
            _aiState[ai.Id] = "확인 중…";
            ShowAiRows();
            await BusyAsync(async () =>
            {
                try { await ai.CheckAsync(key); _aiState[ai.Id] = "연결됨"; }
                catch (Exception ex)
                {
                    _aiState[ai.Id] = "확인 안 됨";
                    Note(ai.Name + " 키를 저장했지만 연결이 확인되지 않았어요.\n\n" + MainForm.Friendly(ex, "확인하지 못했어요."));
                }
            });
            ShowAiRows();
        }

        /// <summary>저장된 키 목록을 다시 그린다.</summary>
        private void ShowAiRows()
        {
            _aiRows.SuspendLayout();
            while (_aiRows.Controls.Count > 0) _aiRows.Controls[0].Dispose();
            _aiRows.RowStyles.Clear();
            int row = 0;
            foreach (var each in AiProvider.All.Where(a => KeyVault.Has(a.Id)))
            {
                var ai = each;
                string key = KeyVault.Get(ai.Id);
                _aiState.TryGetValue(ai.Id, out string state);
                if (key.Length == 0) state = "풀 수 없는 키예요. 다시 넣어 주세요";

                var check = Theme.FlatButton("연결 확인");
                check.Enabled = key.Length > 0 && !_busy;
                check.Click += async (s, e) => { await Task.Yield(); if (!_busy) await CheckAiAsync(ai); }; // 누른 버튼이 다시 그려지므로 한 박자 뒤에
                var remove = Theme.FlatButton("지우기");
                remove.Click += (s, e) =>
                {
                    if (_busy || Dialogs.Ask(this, $"{ai.Name} 키를 이 컴퓨터에서 지울까요?", "지우기", "취소") != 0) return;
                    if (TryStore(() => KeyVault.Remove(ai.Id))) { _aiState.Remove(ai.Id); BeginInvoke(new Action(ShowAiRows)); }
                };
                _aiRows.Controls.Add(Cell(ai.Name, Theme.Text, 170), 0, row);
                _aiRows.Controls.Add(Cell(KeyVault.Mask(key) + (state == null ? "" : "  " + state),
                    state == "연결됨" ? Theme.Accent : state == null || state == "확인 중…" ? Theme.SubText : Theme.Notice, 200), 1, row);
                _aiRows.Controls.Add(check, 2, row);
                _aiRows.Controls.Add(remove, 3, row);
                check.Margin = remove.Margin = new Padding(Px(4), Px(2), 0, Px(2));
                row++;
            }
            if (row == 0)
            {
                var none = new SmoothLabel { Text = "아직 넣은 키가 없어요.", AutoSize = true, ForeColor = Theme.SubText, Margin = new Padding(0, Px(6), 0, Px(4)) };
                _aiRows.Controls.Add(none, 0, 0);
                _aiRows.SetColumnSpan(none, 4);
            }
            _aiRows.ResumeLayout();
        }

        private Label Cell(string text, Color color, int width) => new SmoothLabel
        {
            Text = text, AutoSize = false, AutoEllipsis = true, Width = Px(width), Height = Px(32),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = color, Margin = new Padding(0, Px(2), 0, Px(2))
        };

        // ════════════════════════════════════════════════════════
        //  ⑤ 나이스 인증키
        // ════════════════════════════════════════════════════════

        private Control BuildNeis()
        {
            var card = Card("나이스 인증키", "다음 버전의 학사일정 달력에 필요해요. 무료지만, 약관상 같이 쓸 수 없어서 각자 받아야 해요.", out var inside);
            _neisKey.Width = Px(270);
            _neisKey.Margin = new Padding(0, Px(3), Px(2), 0);
            var save = Theme.FlatButton("저장", primary: true);
            save.Click += async (s, e) => await SaveNeisAsync();
            EnterMeans(_neisKey, save);
            var get = Theme.FlatButton("인증키 받는 곳");
            get.Click += (s, e) => Open(Neis.KeyPage);
            _clearNeis = Theme.FlatButton("지우기");
            _clearNeis.Click += (s, e) =>
            {
                if (_busy || Dialogs.Ask(this, "나이스 인증키를 이 컴퓨터에서 지울까요?", "지우기", "취소") != 0) return;
                if (TryStore(() => KeyVault.Remove(KeyVault.Neis))) ShowNeis();
            };
            inside.Controls.Add(Row(_neisKey, save, get, _clearNeis));
            inside.Controls.Add(_neisState);
            _lockWhileBusy.Add(save);
            return card;
        }

        private async Task SaveNeisAsync()
        {
            string key = KeyVault.Clean(_neisKey.Text);
            if (key.Length == 0) { Note("나이스 인증키를 붙여넣어 주세요."); return; }
            if (!KeyVault.LooksLikeKey(key) || !key.All(char.IsLetterOrDigit))
            {
                Note("나이스 인증키 모양이 아니에요. 인증키는 영어와 숫자로만 되어 있어요.\n키만 다시 복사해서 붙여넣어 주세요.");
                return;
            }
            _neisState.Text = "나이스에 확인하는 중…";
            string problem = null;
            await BusyAsync(async () =>
            {
                try { await Neis.CheckKeyAsync(key); }
                catch (Exception ex) { problem = MainForm.Friendly(ex, "확인하지 못했어요."); }
            });
            // 틀린 키를 저장하면 학교 찾기까지 안 되므로, 통하는 키만 저장한다
            if (problem != null) { ShowNeis(); Note("인증키를 저장하지 않았어요.\n\n" + problem); return; }
            if (TryStore(() => KeyVault.Set(KeyVault.Neis, key))) _neisKey.Clear();
            ShowNeis();
        }

        private void ShowNeis()
        {
            bool has = KeyVault.Has(KeyVault.Neis);
            string key = KeyVault.Get(KeyVault.Neis);
            _clearNeis.Visible = has;
            _neisState.Text = !has ? "아직 인증키가 없어요. 학교 찾기는 5곳까지만 보여요."
                : key.Length > 0 ? "저장된 인증키: " + KeyVault.Mask(key) : "저장된 인증키를 풀 수 없어요. 다시 넣어 주세요.";
            _neisState.ForeColor = has && key.Length > 0 ? Theme.Accent : Theme.SubText;
        }

        // ════════════════════════════════════════════════════════
        //  공통 도우미
        // ════════════════════════════════════════════════════════

        /// <summary>제목·설명이 있는 흰 카드 하나</summary>
        private Control Card(string title, string desc, out TableLayoutPanel inside)
        {
            int width = Px(562);
            var gap = new Panel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, 0, 0, Px(12)) };
            inside = new TableLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                BackColor = Theme.Surface, Padding = new Padding(Px(18), Px(12), Px(14), Px(12))
            };
            inside.Paint += (s, e) =>
            {
                var c = (Control)s;
                using (var p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, c.Width - 1, c.Height - 1);
            };
            inside.Controls.Add(new SmoothLabel { Text = title, AutoSize = true, Font = Theme.Title(13), Margin = new Padding(0) });
            inside.Controls.Add(new SmoothLabel
            {
                Text = desc, AutoSize = true, MaximumSize = new Size(width, 0), ForeColor = Theme.SubText,
                Font = Theme.Body(9.5f), Margin = new Padding(0, Px(2), 0, Px(8))
            });
            gap.Controls.Add(inside);
            return gap;
        }

        private FlowLayoutPanel Row(params Control[] items)
        {
            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, Px(6), 0, 0) };
            row.Controls.AddRange(items);
            if (items[0] is Button) items[0].Margin = new Padding(0); // 왼쪽 줄 맞추기
            return row;
        }

        private static void EnterMeans(TextBox box, Button button) => box.KeyDown += (s, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            button.PerformClick();
        };

        /// <summary>인터넷 확인이 끝날 때까지 저장 버튼을 잠근다.</summary>
        private async Task BusyAsync(Func<Task> work)
        {
            _busy = true;
            foreach (var c in _lockWhileBusy) c.Enabled = false;
            try { await work(); }
            finally
            {
                _busy = false;
                foreach (var c in _lockWhileBusy) c.Enabled = true;
            }
        }

        private bool TryStore(Action work)
        {
            try { work(); return true; }
            catch (Exception) { Note("키를 저장하지 못했어요. 저장 공간이나 폴더 권한을 확인해 주세요.\n\n" + KeyVault.FilePath); return false; }
        }

        private void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { Note("인터넷 창을 열지 못했어요. 주소를 직접 열어 주세요.\n\n" + url); }
        }

        private void Note(string text) => Dialogs.Ask(this, text, "확인");
    }
}
