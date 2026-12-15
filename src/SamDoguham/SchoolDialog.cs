using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>나이스에서 학교를 찾아 고르는 창</summary>
    public class SchoolDialog : Form
    {
        private readonly TextBox _name = new TextBox { MaxLength = 40, Font = Theme.Plain(11) };
        private readonly ComboBox _region = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Plain(10.5f) };
        private readonly ListView _list = new ListView
        {
            View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle, Dock = DockStyle.Fill
        };
        private readonly Label _info = new SmoothLabel { AutoSize = false, Dock = DockStyle.Fill, ForeColor = Theme.SubText, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Button _search;
        private bool _busy;

        public School Result { get; private set; }

        public SchoolDialog()
        {
            Text = "학교 찾기";
            Font = Theme.Body(10);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Back;
            ClientSize = new Size(Px(620), Px(440));

            _region.Width = Px(86);
            _region.Margin = new Padding(0, Px(3), Px(8), 0);
            _region.Items.AddRange(Neis.Regions.Select(r => (object)r.Name).ToArray());
            _region.SelectedIndex = 0;
            _name.Width = Px(330);
            _name.Margin = new Padding(0, Px(3), Px(6), 0);
            _search = Theme.FlatButton("찾기", primary: true);
            _search.Click += async (s, e) => await SearchAsync();

            var top = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            top.Controls.AddRange(new Control[] { _region, _name, _search });

            _list.Font = Theme.Plain(10);
            _list.Columns.Add("학교", Px(200));
            _list.Columns.Add("종류", Px(90));
            _list.Columns.Add("주소", Px(272));
            _list.DoubleClick += (s, e) => Pick();

            var ok = Theme.FlatButton("이 학교로 정하기", primary: true);
            ok.Click += (s, e) => Pick();
            var cancel = Theme.FlatButton("취소");
            cancel.DialogResult = DialogResult.Cancel;
            var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Margin = new Padding(0) };
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(ok);

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(Px(18), Px(16), Px(18), Px(12)) };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(44)));
            body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(46)));
            body.RowStyles.Add(new RowStyle(SizeType.Absolute, Px(42)));
            body.Controls.Add(top, 0, 0);
            body.Controls.Add(_list, 0, 1);
            body.Controls.Add(_info, 0, 2);
            body.Controls.Add(bottom, 0, 3);
            Controls.Add(body);

            _info.Text = "학교 이름을 적고 [찾기]를 눌러 주세요. 이름 일부만 적어도 돼요. (예: 거원중)";
            AcceptButton = _search;
            CancelButton = cancel;
            Shown += (s, e) => _name.Focus();
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        private async Task SearchAsync()
        {
            if (_busy) return;
            string name = _name.Text.Trim();
            if (name.Length < 2) { _info.Text = "학교 이름을 두 글자 이상 적어 주세요."; return; }

            _busy = true;
            _search.Enabled = false;
            _list.Items.Clear();
            _info.Text = "나이스에서 찾는 중…";
            try
            {
                string key = KeyVault.Get(KeyVault.Neis);
                var page = await Neis.FindSchoolsAsync(name, Neis.Regions[Math.Max(0, _region.SelectedIndex)].Code, key);
                if (IsDisposed) return;
                Show(page, key.Length > 0);
            }
            catch (Exception ex)
            {
                if (!IsDisposed) _info.Text = MainForm.Friendly(ex, "학교를 찾지 못했어요. 잠시 뒤 다시 해 주세요.").Replace("\n", " ");
            }
            finally
            {
                _busy = false;
                if (!IsDisposed) _search.Enabled = true;
            }
        }

        internal void Show(Neis.SchoolPage page, bool hasKey)
        {
            foreach (var s in page.Schools)
                _list.Items.Add(new ListViewItem(new[] { s.Name, s.Kind, s.Address }) { Tag = s });

            int got = page.Schools.Count;
            if (got == 0) _info.Text = "맞는 학교가 없어요. 이름을 줄여서 적거나(예: 거원중) 지역을 '전국'으로 바꿔 보세요.";
            else if (page.Total > got)
                _info.Text = $"{page.Total}곳 중 {got}곳만 보여요. 지역을 고르거나 이름을 더 길게 적어 주세요."
                    + (hasKey ? "" : " (나이스 인증키를 넣으면 100곳까지 보여요)");
            else _info.Text = $"{got}곳을 찾았어요. 학교를 누르고 [이 학교로 정하기]를 눌러 주세요.";
            if (got == 1) _list.Items[0].Selected = true;
        }

        private void Pick()
        {
            if (_list.SelectedItems.Count == 0) { _info.Text = "먼저 학교를 찾아서 목록에서 눌러 주세요."; return; }
            Result = (School)_list.SelectedItems[0].Tag;
            DialogResult = DialogResult.OK;
        }
    }
}
