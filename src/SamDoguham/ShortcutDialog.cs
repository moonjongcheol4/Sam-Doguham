using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>"내 목록"에 바로가기를 추가하는 작은 창</summary>
    public class ShortcutDialog : Form
    {
        private readonly TextBox _name = new TextBox { MaxLength = 40, Dock = DockStyle.Top, Font = Theme.Plain(10.5f) };
        private readonly TextBox _target = new TextBox { MaxLength = 2000, Dock = DockStyle.Top, Font = Theme.Plain(10.5f) };
        private readonly ComboBox _color = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top, Font = Theme.Plain(10.5f) };

        private static readonly (string Name, string Value)[] Palette =
        {
            ("초록", "#2F6F5E"), ("청록", "#1F7A80"), ("파랑", "#2B63C4"), ("남색", "#2C3E66"),
            ("보라", "#7A5AA6"), ("빨강", "#C2453B"), ("주황", "#C7702A"), ("갈색", "#8A6A3B"), ("회색", "#5B6770")
        };

        public Shortcut Result { get; private set; }

        /// <summary>새로 추가할 때는 인자 없이, 고칠 때는 기존 바로가기를 넣는다.</summary>
        public ShortcutDialog(Shortcut existing = null)
        {
            Text = existing == null ? "내 목록에 추가" : "바로가기 고치기";
            Font = Theme.Body(10);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Theme.Back;
            ClientSize = new Size(LogicalToDeviceUnits(480), LogicalToDeviceUnits(330));

            _color.Items.AddRange(Palette.Select(p => (object)p.Name).ToArray());
            _color.SelectedIndex = 0;
            if (existing != null)
            {
                _name.Text = existing.Name;
                _target.Text = existing.Target;
                int idx = Array.FindIndex(Palette, p => string.Equals(p.Value, existing.Color, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) _color.SelectedIndex = idx;
            }

            var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(LogicalToDeviceUnits(16)) };
            Controls.Add(body);

            body.Controls.Add(Caption("버튼 이름"));
            body.Controls.Add(_name);
            body.Controls.Add(Caption("웹 주소(https://…) 또는 내 컴퓨터의 파일·폴더"));
            body.Controls.Add(_target);

            var browse = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 6, 0, 0) };
            var file = Theme.FlatButton("파일 고르기");
            file.Click += (_, __) =>
            {
                using (var d = new OpenFileDialog { Title = "바로가기로 만들 파일 고르기", Filter = "모든 파일 (*.*)|*.*" })
                    if (d.ShowDialog(this) == DialogResult.OK) { _target.Text = d.FileName; AutoName(d.FileName); }
            };
            var folder = Theme.FlatButton("폴더 고르기");
            folder.Click += (_, __) =>
            {
                using (var d = new FolderBrowserDialog { Description = "바로가기로 만들 폴더 고르기", ShowNewFolderButton = false })
                    if (d.ShowDialog(this) == DialogResult.OK) { _target.Text = d.SelectedPath; AutoName(d.SelectedPath); }
            };
            browse.Controls.Add(file);
            browse.Controls.Add(folder);
            body.Controls.Add(browse);

            body.Controls.Add(Caption("아이콘 색"));
            body.Controls.Add(_color);

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 14, 0, 0) };
            var cancel = Theme.FlatButton("취소");
            cancel.DialogResult = DialogResult.Cancel;
            var ok = Theme.FlatButton(existing == null ? "추가" : "저장", true);
            ok.Click += (_, __) => Save();
            actions.Controls.Add(cancel);
            actions.Controls.Add(ok);
            body.Controls.Add(actions);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        private static Label Caption(string text) => new SmoothLabel
        {
            Text = text, AutoSize = true, ForeColor = Theme.SubText, Margin = new Padding(0, 10, 0, 4)
        };

        // 이름을 안 적었으면 파일 이름으로 채워 준다
        private void AutoName(string path)
        {
            if (_name.Text.Trim().Length == 0)
                _name.Text = Path.GetFileNameWithoutExtension(path.TrimEnd('\\'));
        }

        private void Save()
        {
            string name = _name.Text.Trim();
            string target = _target.Text.Trim().Trim('"');
            bool ok = Store.IsWeb(target) || (Store.IsLocal(target) && (File.Exists(target) || Directory.Exists(target)));
            if (name.Length == 0 || !ok)
            {
                Dialogs.Ask(this, "버튼 이름을 적고, https:// 주소나 내 컴퓨터에 있는 파일·폴더를 골라 주세요.", "확인");
                return;
            }
            Result = new Shortcut { Name = name, Target = target, Color = Palette[Math.Max(0, _color.SelectedIndex)].Value };
            DialogResult = DialogResult.OK;
        }
    }
}
