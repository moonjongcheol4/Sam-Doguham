using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 도구 사용법 창. 설명서는 GitHub 저장소의 help\도구id.md 이다.
    /// 먼저 저장해 둔 것(없으면 exe 안에 넣어 둔 것)을 보여 주고, 뒤에서 새 설명서를 받아 바뀌었으면 다시 그린다.
    /// 그래서 설명을 고칠 때 한결 새 버전을 낼 필요가 없고, 인터넷이 끊겨도 볼 수 있다.
    ///
    /// 설명서에 쓸 수 있는 줄:  # 제목   ## 소제목   1. 순서   - 목록   > 주의   [단추 이름](https://주소)   그냥 글
    /// </summary>
    public class HelpDialog : Form
    {
        private static readonly Dictionary<string, HelpDialog> Open = new Dictionary<string, HelpDialog>(); // 같은 설명서를 두 번 열지 않게
        private readonly Panel _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        private readonly HelpPage _page;
        private readonly ToolSpec _tool;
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
            Text = tool.Label() + " 사용법";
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
            _page = new HelpPage(GoTo);

            string id = PageOf(tool.Id), text = Saved(id);
            Render(text ?? "# " + tool.Label() + "\n설명서를 불러오는 중이에요…");
            _scroll.Controls.Add(_page);
            Controls.Add(_scroll);   // 다 만든 다음에 붙여야 한 번에 나타난다
            Shown += async (s, e) =>
            {
                string fresh = null;
                bool offline = false;
                try { fresh = await GitHub.FetchHelpAsync(id); }
                catch (Exception) { offline = true; }
                if (IsDisposed) return;
                if (fresh != null)
                {
                    try { Directory.CreateDirectory(Folder); File.WriteAllText(CachePath(id), fresh, new UTF8Encoding(false)); } catch (Exception) { }
                    Render(fresh);
                }
                else if (text == null)
                    Render("# " + tool.Label() + "\n" + (offline
                        ? "설명서를 받지 못했어요. 인터넷 연결을 확인하고 다시 열어 주세요."
                        : "이 도구의 설명서는 아직 준비 중이에요."));
            };
        }

        private int Px(int n) => LogicalToDeviceUnits(n);

        // ── 설명서 찾기 ─────────────────────────────────────────

        private static readonly string Folder = Path.Combine(Store.Root, "Help");
        /// <summary>출석은 1.2.0에서 쓰는 방법이 통째로 바뀌었다. 예전 한결이 보는 attendance.md와 섞이지 않게 파일을 나눈다.</summary>
        private static string PageOf(string id) => id == "attendance" ? "attendance-2" : id;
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

        /// <summary>내용이 정말 달라졌을 때만 다시 그린다. 줄바꿈 방식(윈도우·GitHub)만 다른 것은 같은 글로 본다.</summary>
        private void Render(string text)
        {
            text = text.Replace("\r\n", "\n").Trim();
            // 맨 위 제목은 한결에 보이는 이름으로 (설명서 파일의 제목은 예전 이름일 수 있다)
            int line = text.IndexOf('\n');
            if (text.StartsWith("# ") && line > 0) text = "# " + _tool.Label() + "\n" + _tool.Desc + text.Substring(line);
            if (text == _shown) return;
            _shown = text;
            _page.SetPage(text);
        }

        private void GoTo(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { Dialogs.Ask(this, "인터넷 창을 열지 못했어요. 주소를 직접 열어 주세요.\n\n" + url, "확인"); }
        }
    }
}
