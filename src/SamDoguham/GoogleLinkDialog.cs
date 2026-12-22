using System;
using System.Drawing;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>바로 연동 처음 설정: 코드 복사 → 앱스 스크립트에 붙여 배포 → 주소 붙여넣기.</summary>
    public class GoogleLinkDialog : Form
    {
        internal readonly TextBox Address = new TextBox { MaxLength = 400 };
        private readonly SmoothLabel _say = new SmoothLabel { AutoSize = false, ForeColor = Theme.Notice };
        private readonly Button _join = Theme.FlatButton("③ 연결하기", true);
        private bool _busy;

        public GoogleLinkDialog(Action<string> open)
        {
            Text = "구글 캘린더 바로 연동";
            Font = Theme.Body(10);
            BackColor = Theme.Back;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(Theme.Px(480), Theme.Px(506));

            void Put(Control c, int x, int y, int w, int h)
            {
                c.SetBounds(Theme.Px(x), Theme.Px(y), Theme.Px(w), Theme.Px(h));
                Controls.Add(c);
            }
            Put(new SmoothLabel
            {
                Text = "처음 한 번만 하면 돼요. 개인 지메일을 추천해요.\n\n" +
                       "① [코드 복사]를 누르고 [새 스크립트 열기]를 눌러요.\n" +
                       "② 원래 있던 글자를 모두 지우고 붙여 넣은 뒤 저장해요.\n" +
                       "③ 오른쪽 위 [배포] → [새 배포] → 톱니바퀴에서 [웹 앱]\n" +
                       "④ 다음 사용자 인증 정보로 실행: [나]\n     액세스 권한이 있는 사용자: [모든 사용자] → [배포]\n" +
                       "⑤ [액세스 승인] → 내 계정 → [고급] →\n     [(프로젝트 이름)(으)로 이동] → [허용]\n" +
                       "⑥ '웹 앱 URL'을 복사해서 아래에 붙여 넣어요.\n\n" +
                       "다른 컴퓨터에서 이미 만들었다면 ①~⑤는 건너뛰고\n[연결 코드]만 아래에 붙여 넣어요."
            }, 18, 14, 444, 280);
            var copy = Theme.FlatButton("① 코드 복사");
            var go = Theme.FlatButton("② 새 스크립트 열기");
            copy.Click += (s, e) =>
            {
                try { Clipboard.SetText(GoogleLink.Script()); _say.Text = "복사했어요. 스크립트 화면에 붙여 넣어 주세요."; }
                catch (Exception) { _say.Text = "복사하지 못했어요. 다시 눌러 주세요."; }
            };
            go.Click += (s, e) => open("https://script.google.com/home/projects/create");
            Put(copy, 18, 298, 140, 36);
            Put(go, 168, 298, 190, 36);
            Address.Font = Theme.Plain(10);
            Put(new SmoothLabel { Text = "URL·코드" }, 18, 350, 100, 24);
            Put(Address, 120, 348, 342, 28);
            Put(_say, 18, 382, 444, 72);
            var cancel = Theme.FlatButton("취소");
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            Put(_join, 252, 456, 120, 38);
            Put(cancel, 382, 456, 80, 38);
            _join.Click += async (s, e) =>
            {
                string url = Address.Text.Trim();
                GoogleLink.Split(url, out var address, out _);
                if (!GoogleLink.IsAddress(address)) { _say.Text = "https://script.google.com/ 으로 시작해 /exec 로 끝나야 해요."; return; }
                _busy = true;
                _join.Enabled = false;
                _say.Text = "확인하는 중…";
                try
                {
                    await GoogleLink.ConnectAsync(url);
                    _busy = false;
                    if (!IsDisposed) DialogResult = DialogResult.OK;
                }
                catch (Exception ex)
                {
                    _busy = false;
                    if (IsDisposed) return;
                    Say(MainForm.Friendly(ex, "연결하지 못했어요."));
                    _join.Enabled = true;
                }
            };
        }

        /// <summary>긴 안내를 어절 단위로 끊어 보여 준다.</summary>
        internal void Say(string text)
        {
            using (var g = _say.CreateGraphics()) _say.Text = string.Join("\n", WordWrap.Lines(g, text, _say.Font, _say.Width - Theme.Px(8)));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_busy) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }
}
