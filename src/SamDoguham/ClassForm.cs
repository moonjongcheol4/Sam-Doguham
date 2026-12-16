using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>우리 반 명렬을 넣고 고치는 창. 저장하면 담임 도구 모두에 반영된다.</summary>
    public class ClassForm : Form
    {
        private readonly ClassBook _book;
        private readonly TextBox _name = new TextBox { MaxLength = 20, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "반 이름" };
        private readonly Sheet _grid = new Sheet();
        private readonly SmoothLabel _note = new SmoothLabel { AutoSize = false, UseCompatibleTextRendering = true }, _count = new SmoothLabel { AutoSize = true };
        private bool _dirty, _filling;

        /// <summary>저장한 뒤에 부른다.</summary>
        public event Action Stored;

        /// <summary>Ctrl+V를 칸 편집 중에도 표 붙여넣기로 받는다.</summary>
        private class Sheet : DataGridView
        {
            public Func<bool> Paste;
            protected override bool ProcessCmdKey(ref Message m, Keys k) => k == (Keys.Control | Keys.V) && Paste != null && Paste() || base.ProcessCmdKey(ref m, k);
        }

        public ClassForm(ClassBook book)
        {
            _book = book;
            Text = "우리 반 명렬";
            Font = Theme.Body(10.5f);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            StartPosition = FormStartPosition.CenterScreen;
            var room = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(Px(800), room.Width - Px(60)), Math.Min(Px(680), room.Height - Px(80)));
            MinimumSize = new Size(Math.Min(Px(640), room.Width), Math.Min(Px(420), room.Height));

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(Px(18), Px(14), Px(18), Px(8)) };
            var label = new SmoothLabel { Text = "반 이름", AutoSize = true, Margin = new Padding(0, Px(7), Px(8), 0) };
            _name.Font = Theme.Typing(11.5f); _name.Width = Px(140); _name.Margin = new Padding(0, Px(3), Px(12), 0);
            top.Controls.AddRange(new Control[] { label, _name });
            Put(top, "엑셀 파일 열기", false, OpenFile);
            Put(top, "복사한 명렬 붙여넣기", false, () => { if (!PasteTable(true)) Dialogs.Ask(this, "엑셀이나 한글 표에서 번호와 이름을 드래그해서 복사한 다음 눌러 주세요.", "확인"); });
            Put(top, "번호만 넣기", false, NumbersOnly);

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(Px(14), Px(8), Px(18), Px(14)) };
            Put(bottom, "저장", true, () => Keep());
            Put(bottom, "명렬 모두 지우기", false, Wipe);
            _count.Margin = new Padding(Px(14), Px(8), 0, 0);
            bottom.Controls.Add(_count);

            _note.Dock = DockStyle.Bottom;
            _note.Padding = new Padding(Px(18), Px(8), Px(18), 0);
            _note.Text = "담임 도구는 모두 이 명렬을 써요. 저장하면 자리 바꾸기는 바로 바뀌고, 폰 출석 앱은 [출석]의 QR을 한 번 찍으면 바뀌어요.\n"
                + "전출이나 면제는 줄을 지우지 말고 학적만 바꾸세요. 모든 도구에서 빠지고, 재학으로 되돌리면 다시 나와요. 전입생은 맨 아래 빈 줄에 쓰세요.";

            var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Px(18), 0, Px(18), 0) };
            BuildGrid();
            middle.Controls.Add(_grid);
            Controls.AddRange(new Control[] { middle, _note, bottom, top });
            Resize += (s, e) => FitNote();
            Fill(_book.Name, _book.All);
            _dirty = false;
            FitNote();
            _name.TextChanged += (s, e) => _dirty = true;
            FormClosing += (s, e) =>
            {
                _grid.EndEdit();
                if (!_dirty || e.CloseReason != CloseReason.UserClosing) return;
                int a = Dialogs.Ask(this, "고친 내용을 저장할까요?", "저장", "저장 안 함", "취소");
                e.Cancel = a == 0 ? !Save() : a != 1;
            };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        private void FitNote()
        {
            using (var g = CreateGraphics())
            {
                g.TextRenderingHint = Theme.TextHint;
                _note.Height = (int)Math.Ceiling(g.MeasureString(_note.Text, _note.Font, Math.Max(100, ClientSize.Width - Px(36) - 6)).Height + _note.Font.GetHeight(g) * .4f) + Px(8);
            }
        }

        private void Put(FlowLayoutPanel row, string text, bool main, Action run)
        {
            var b = Theme.FlatButton(text, main);
            b.Margin = new Padding(Px(4), 0, 0, Px(4));
            b.Click += (s, e) => run();
            row.Controls.Add(b);
        }

        private void BuildGrid()
        {
            var font = Theme.Typing(11);
            _grid.Dock = DockStyle.Fill;
            _grid.Font = font;
            _grid.BackgroundColor = Theme.Surface;
            _grid.BorderStyle = BorderStyle.FixedSingle;
            _grid.GridColor = Theme.Border;
            _grid.RowHeadersWidth = Px(26);
            _grid.RowTemplate.Height = Math.Max(Px(28), font.Height + Px(8));
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersHeight = _grid.RowTemplate.Height + Px(4);
            _grid.EnableHeadersVisualStyles = false;
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.AccentSoft;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Text;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.AllowUserToResizeRows = false;
            _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            foreach (var (title, weight) in new[] { ("번호", 48), ("이름", 92), ("학생 연락처", 124), ("보호자1", 124), ("보호자2", 124) })
                _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable, MaxInputLength = 20 });
            var state = new DataGridViewComboBoxColumn { HeaderText = "학적", FillWeight = 74, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton, SortMode = DataGridViewColumnSortMode.NotSortable };
            state.Items.AddRange(ClassBook.States.Cast<object>().ToArray());
            state.DefaultCellStyle.NullValue = "";
            _grid.Columns.Add(state);
            _grid.Paste = () => PasteTable(false);
            _grid.DataError += (s, e) => e.ThrowException = false;
            _grid.CellClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 5) { _grid.BeginEdit(true); if (_grid.EditingControl is ComboBox c) c.DroppedDown = true; } };
            _grid.CurrentCellDirtyStateChanged += (s, e) => { if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewComboBoxCell) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _grid.CellValueChanged += (s, e) =>
            {
                if (_filling || e.RowIndex < 0) return;
                _dirty = true;
                var cell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if (e.ColumnIndex >= 2 && e.ColumnIndex <= 4) { _filling = true; cell.Value = ClassBook.ShowPhone(ClassBook.Phone(cell.Value as string)); _filling = false; }
                Paint(_grid.Rows[e.RowIndex]); Count();
            };
            _grid.RowsRemoved += (s, e) => { if (!_filling) { _dirty = true; Count(); } };
        }

        private static string Word(DataGridViewRow r, int i) => (r.Cells[i].Value as string ?? r.Cells[i].Value?.ToString() ?? "").Trim();

        /// <summary>빠진 학생은 흐리게, 이상한 연락처는 빨갛게.</summary>
        private void Paint(DataGridViewRow r)
        {
            string st = Word(r, 5);
            bool away = st.Length > 0 && st != ClassBook.States[0];
            for (int i = 0; i < 5; i++)
                r.Cells[i].Style.ForeColor = i >= 2 && !ClassBook.GoodPhone(ClassBook.Phone(Word(r, i))) ? Color.Firebrick : away ? Color.DarkGray : Theme.Text;
        }

        private void Fill(string name, IEnumerable<Student> list)
        {
            _filling = true;
            _name.Text = name;
            _grid.Rows.Clear();
            foreach (var s in list)
            {
                int i = _grid.Rows.Add(s.No.ToString(), s.Name, ClassBook.ShowPhone(s.Phones[0]), ClassBook.ShowPhone(s.Phones[1]), ClassBook.ShowPhone(s.Phones[2]), s.Here ? ClassBook.States[0] : s.State);
                _grid.Rows[i].Tag = s.Id;
                Paint(_grid.Rows[i]);
            }
            _filling = false;
            Count();
        }

        private List<Student> Current()
        {
            var list = new List<Student>(); int next = 1;
            foreach (DataGridViewRow r in _grid.Rows)
            {
                if (r.IsNewRow || Enumerable.Range(0, 5).All(i => Word(r, i).Length == 0)) continue;
                int.TryParse(Word(r, 0).TrimEnd('번', '.'), out int no);
                if (no < 1) no = next;
                next = no + 1;
                string st = Word(r, 5);
                list.Add(new Student { Id = r.Tag as string ?? (string)(r.Tag = Student.NewId()), No = no, Name = Word(r, 1), Phones = new[] { 2, 3, 4 }.Select(i => ClassBook.Phone(Word(r, i))).ToArray(), State = st == ClassBook.States[0] ? "" : st });
            }
            return list;
        }

        private void Count()
        {
            var l = Current();
            int away = l.Count(s => !s.Here), bad = l.Sum(s => s.Phones.Count(p => !ClassBook.GoodPhone(p)));
            _count.Text = $"재학 {l.Count - away}명" + (away > 0 ? $" · 빠진 학생 {away}명" : "") + (bad > 0 ? $" · 확인할 연락처 {bad}칸 (빨간 글씨)" : "");
        }

        // ── 넣기 ───────────────────────────────────────────────

        /// <summary>여러 줄을 복사했으면 표 전체로 읽는다. 한 칸만 복사했으면 보통 붙여넣기에 맡긴다.</summary>
        private bool PasteTable(bool asked)
        {
            string text;
            try { text = Clipboard.GetText(); } catch (Exception) { return false; }
            if (text.Trim().Length == 0 || (!asked && text.Trim().IndexOfAny(new[] { '\n', '\t' }) < 0)) return false;
            return Take(text);
        }

        internal bool Take(string text)
        {
            var list = ClassBook.Read(text, out string cls);
            if (list.Count == 0) return false;
            _grid.EndEdit();
            var now = Current();
            if (now.Count > 0)
            {
                if (Dialogs.Ask(this, $"지금 있는 {now.Count}명을 새로 읽은 {list.Count}명으로 바꿀까요?\n같은 이름의 학생은 자리와 조건이 그대로 이어져요.", "바꾸기", "취소") != 0) return true;
                ClassBook.Match(list, now);
                list.AddRange(now.Where(s => !s.Here && list.All(x => x.Id != s.Id)));   // 전출·면제한 학생의 줄은 남긴다
            }
            Fill(_name.Text.Trim().Length > 0 ? _name.Text : cls, list.OrderBy(s => s.No));
            _dirty = true;
            return true;
        }

        private void OpenFile()
        {
            using (var d = new OpenFileDialog { Title = "명렬 엑셀 파일 고르기", Filter = "엑셀 파일 (*.xlsx;*.xlsm;*.csv)|*.xlsx;*.xlsm;*.csv" })
                if (d.ShowDialog(this) == DialogResult.OK) LoadFile(d.FileName);
        }

        internal void LoadFile(string path)
        {
            try
            {
                string text = path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? ReadCsv(path) : ClassBook.ReadXlsx(path);
                if (!Take(text)) Dialogs.Ask(this, "이 파일의 첫 시트에서 이름을 찾지 못했어요. 엑셀에서 번호와 이름을 복사해서 붙여넣어 주세요.", "확인");
            }
            catch (Exception) { Dialogs.Ask(this, "이 파일은 읽지 못했어요. 암호가 걸려 있거나 예전 형식(.xls)일 수 있어요.\n엑셀에서 번호와 이름을 복사해서 [복사한 명렬 붙여넣기]를 눌러 주세요.", "확인"); }
        }

        private static string ReadCsv(string path)
        {
            var b = File.ReadAllBytes(path);
            try { return new System.Text.UTF8Encoding(false, true).GetString(b).TrimStart('﻿'); }
            catch (Exception) { return System.Text.Encoding.GetEncoding(949).GetString(b); }
        }

        private void NumbersOnly()
        {
            string n = Dialogs.Input(this, "몇 번까지 있나요? 이름 없이 번호만 넣어요.", "30");
            if (int.TryParse((n ?? "").Trim().TrimEnd('번'), out int last) && last > 0 && last <= 60) Take(string.Join("\n", Enumerable.Range(1, last)));
        }

        // ── 저장·지우기 ────────────────────────────────────────

        private void Keep() { if (Save()) { Close(); Stored?.Invoke(); } }

        internal bool Save()
        {
            _grid.EndEdit();
            var l = Current();
            string wrong = l.Count == 0 ? "명렬이 비어 있어요. 엑셀 파일을 열거나 번호와 이름을 붙여넣어 주세요." : null;
            var none = l.FirstOrDefault(s => s.Name.Length == 0);
            if (none != null) wrong = none.No + "번의 이름이 비어 있어요.";
            var twice = l.Where(s => s.Here).GroupBy(s => s.No).FirstOrDefault(g => g.Count() > 1);
            if (wrong == null && twice != null) wrong = $"{twice.Key}번이 두 명이에요 ({string.Join(", ", twice.Select(s => s.Name))}). 번호를 고쳐 주세요.";
            if (wrong != null) { Dialogs.Ask(this, wrong, "확인"); return false; }
            try { _book.Set(_name.Text, l); }
            catch (Exception) { Dialogs.Ask(this, "저장하지 못했어요. 디스크가 꽉 찼는지 봐 주세요.", "확인"); return false; }
            _dirty = false;
            return true;
        }

        private void Wipe()
        {
            if (Dialogs.Ask(this, "이 컴퓨터에 있는 우리 반 명렬을 모두 지울까요?\n자리 바꾸기의 이름과 조건도 다음에 열 때 지워져요. 폰에 있는 명렬은 폰의 설정에서 지워 주세요.", "취소", "모두 지우기") != 1) return;
            try { _book.Clear(); } catch (Exception) { Dialogs.Ask(this, "지우지 못했어요. 잠시 뒤에 다시 해 주세요.", "확인"); return; }
            Fill("", new Student[0]);
            _dirty = false;
        }
    }
}
