using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 도구 사용법 창. 설명서는 GitHub 저장소의 help\도구id.md 이다.
    /// 먼저 저장해 둔 것(없으면 exe 안에 넣어 둔 것)을 보여 주고, 뒤에서 새 설명서를 받아 바뀌었으면 다시 그린다.
    /// 그래서 설명을 고칠 때 샘 도구함 새 버전을 낼 필요가 없고, 인터넷이 끊겨도 볼 수 있다.
    ///
    /// 설명서에 쓸 수 있는 줄:  # 제목   ## 소제목   1. 순서   - 목록   > 주의   [단추 이름](https://주소)   그냥 글
    /// </summary>
    public class HelpDialog : Form
    {
        private static readonly Dictionary<string, HelpDialog> Open = new Dictionary<string, HelpDialog>(); // 같은 설명서를 두 번 열지 않게
        private readonly ToolSpec _tool;
        private readonly Panel _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        private TableLayoutPanel _page;
        private string _shown;

        /// <summary>사용법 창을 연다. 이미 열려 있으면 앞으로 가져온다.</summary>
        public static void ShowFor(Form near, ToolSpec tool)
        {
            if (!Open.TryGetValue(tool.Id, out var d))
            {
                d = new HelpDialog(tool);
                Open[tool.Id] = d;
                d.FormClosed += (s, e) => Open.Remove(tool.Id);
                var area = Screen.FromControl(near).WorkingArea;
                d.Location = new Point(
                    Math.Max(area.Left, Math.Min(near.Left + d.Px(60), area.Right - d.Width)),
                    Math.Max(area.Top, Math.Min(near.Top + d.Px(30), area.Bottom - d.Height)));
                d.Show();
            }
            if (d.WindowState == FormWindowState.Minimized) d.WindowState = FormWindowState.Normal;
            d.Activate();
        }

        private HelpDialog(ToolSpec tool)
        {
            _tool = tool;
            Text = tool.Name + " 사용법";
            Font = Theme.Body(10.5f);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            StartPosition = FormStartPosition.Manual;
            MaximizeBox = false;
            int room = Screen.FromPoint(Cursor.Position).WorkingArea.Height - Px(80);
            ClientSize = new Size(Px(600), Math.Min(Px(720), room));
            MinimumSize = new Size(Width, Px(320));
            MaximumSize = new Size(Width, 10000);   // 높이만 바꿀 수 있다 (너비가 바뀌면 줄을 다시 나눠야 해서)
            try { Icon = IconSet.Current.WindowIcon(tool.Id) ?? IconSet.Current.WindowIcon() ?? Icon; } catch (Exception) { }
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            Controls.Add(_scroll);

            string text = Saved(tool.Id);
            Render(text ?? "# " + tool.Name + "\n설명서를 불러오는 중이에요…");
            Shown += async (s, e) =>
            {
                string fresh = null;
                bool offline = false;
                try { fresh = await GitHub.FetchHelpAsync(tool.Id); }
                catch (Exception) { offline = true; }
                if (IsDisposed) return;
                if (fresh != null)
                {
                    try { Directory.CreateDirectory(Folder); File.WriteAllText(CachePath(tool.Id), fresh, new UTF8Encoding(false)); } catch (Exception) { }
                    if (fresh != _shown) Render(fresh);
                }
                else if (text == null)
                    Render("# " + tool.Name + "\n" + (offline
                        ? "설명서를 받지 못했어요. 인터넷 연결을 확인하고 다시 열어 주세요."
                        : "이 도구의 설명서는 아직 준비 중이에요."));
            };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        // ── 설명서 찾기 ─────────────────────────────────────────

        private static readonly string Folder = Path.Combine(Store.Root, "Help");
        private static string CachePath(string id) => Path.Combine(Folder, id + ".md");

        /// <summary>마지막으로 받은 설명서 → exe 안의 설명서 → 없으면 null</summary>
        private static string Saved(string id)
        {
            try
            {
                if (File.Exists(CachePath(id)))
                {
                    string text = File.ReadAllText(CachePath(id), Encoding.UTF8);
                    if (text.Trim().Length > 0) return text;
                }
            }
            catch (Exception) { }
            using (var s = typeof(HelpDialog).Assembly.GetManifestResourceStream("SamDoguham.Help." + id + ".md"))
            {
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
            }
        }

        // ── 그리기 ─────────────────────────────────────────────

        private static readonly Regex LinkLine = new Regex(@"^\[([^\]]+)\]\((https://[^\s)]+)\)$");
        private static readonly Regex StepLine = new Regex(@"^(\d{1,2})\.\s+(.+)$");

        private void Render(string text)
        {
            _shown = text;
            var page = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 2, Location = new Point(0, 0),
                Padding = new Padding(Px(28), Px(20), Px(10), Px(24)), BackColor = Theme.Surface
            };
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(26)));
            int full = Px(530), row = 0;
            page.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, full - Px(26)));

            void Whole(Control c) { page.Controls.Add(c, 0, row); page.SetColumnSpan(c, 2); row++; }
            SmoothLabel Say(string t, Font f, Color color, int width, int top, int bottom) => new SmoothLabel
            {
                Text = t, Font = f, ForeColor = color, AutoSize = true, MaximumSize = new Size(width, 0), UseMnemonic = false,
                Margin = new Padding(0, Px(top), 0, Px(bottom))
            };

            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim().Replace("**", "");
                if (line.Length == 0) continue;
                var link = LinkLine.Match(line);
                var step = StepLine.Match(line);
                if (line.StartsWith("## ")) Whole(Say(line.Substring(3), Theme.Title(13.5f), Theme.Accent, full, 18, 4));
                else if (line.StartsWith("# ")) Whole(Say(line.Substring(2), Theme.Title(19), Theme.Text, full, 0, 2));
                else if (link.Success)
                {
                    string url = link.Groups[2].Value;
                    var b = Theme.FlatButton(link.Groups[1].Value);
                    b.Margin = new Padding(0, Px(4), 0, Px(4));
                    b.Click += (s, e) => GoTo(url);
                    Whole(b);
                }
                else if (line.StartsWith("> "))
                {
                    var tip = Say(line.Substring(2), Theme.Body(10.5f), Theme.Notice, full, 8, 4);
                    tip.BackColor = Theme.NoticeSoft;
                    tip.Padding = new Padding(Px(12), Px(8), Px(12), Px(8));
                    Whole(tip);
                }
                else if (step.Success || line.StartsWith("- "))
                {
                    page.Controls.Add(Say(step.Success ? step.Groups[1].Value + "." : "•", Theme.Body(10.5f, true), Theme.Accent, Px(40), 3, 3), 0, row);
                    page.Controls.Add(Say(step.Success ? step.Groups[2].Value : line.Substring(2), Theme.Body(10.5f), Theme.Text, full - Px(26), 3, 3), 1, row);
                    row++;
                }
                else Whole(Say(line, Theme.Body(10.5f), Theme.SubText, full, 2, 4));
            }

            _scroll.SuspendLayout();
            var old = _page;
            _page = page;
            _scroll.Controls.Add(page);
            if (old != null) { _scroll.Controls.Remove(old); old.Dispose(); }
            _scroll.ResumeLayout();
        }

        private void GoTo(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { Dialogs.Ask(this, "인터넷 창을 열지 못했어요. 주소를 직접 열어 주세요.\n\n" + url, "확인"); }
        }
    }
}
