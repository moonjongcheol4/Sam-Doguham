using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>[폰 리모컨] 창: 처음에는 QR, 이어진 뒤에는 상태를 보여 준다. 닫아도 리모컨은 켜져 있다.</summary>
    public class RemoteForm : Form
    {
        private readonly Remote _remote;
        private readonly SmoothLabel _head = new SmoothLabel { UseCompatibleTextRendering = true }, _say = new SmoothLabel { UseCompatibleTextRendering = true };
        private readonly PictureBox _qr = new PictureBox { SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Color.White };
        private readonly FlowLayoutPanel _row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true };
        private string _shown;      // QR에 그려 둔 열쇠
        private bool _again;        // 폰을 더 이으려고 QR을 다시 열었는지
        private DateTime? _was;

        public RemoteForm(Remote remote)
        {
            _remote = remote;
            Text = "폰 리모컨";
            Font = Theme.Body(10);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) Close(); };
            _head.Font = Theme.Body(14, true);
            _say.Font = Theme.Body(11);
            Controls.AddRange(new Control[] { _head, _say, _qr, _row });
            _was = remote.LastAt;
            Fill();
            remote.Changed += Later;
            Disposed += (s, e) => { remote.Changed -= Later; _qr.Image?.Dispose(); };
        }

        private static int Px(int n) => Theme.Px(n);

        /// <summary>신호는 다른 스레드에서 온다.</summary>
        private void Later() { try { if (IsHandleCreated) BeginInvoke(new Action(Fill)); } catch (InvalidOperationException) { } }

        private void Fill()
        {
            if (IsDisposed) return;
            SuspendLayout();
            while (_row.Controls.Count > 0) _row.Controls[0].Dispose();
            if (_remote.LastAt != _was) { _was = _remote.LastAt; _again = false; }   // 방금 폰이 이어졌다
            bool qr = _remote.On && (!_remote.Met || _again);
            _qr.Visible = qr;
            if (qr && _shown != _remote.Secret)
            {
                var old = _qr.Image;
                _qr.Image = LinkDialog.Picture(Remote.QrText(_remote.Secret), Px(300));
                old?.Dispose();
                _shown = _remote.Secret;
            }

            string link = !_remote.Live ? "인터넷에 잇는 중이에요…"
                : _remote.Instant ? "신호를 바로 받고 있어요."
                : "학교 인터넷 때문에\n2초마다 신호를 확인하고 있어요.";
            if (!_remote.On) { _head.Text = "리모컨이 꺼져 있어요"; _say.Text = "[켜기]를 누르면 폰에서 뽑기를 시작할 수 있어요."; }
            else if (qr)
            {
                _head.Text = "폰으로 QR을 찍으세요";
                _say.Text = "1. 폰 기본 카메라로 찍고\n나온 주소를 누르세요.\n\n2. 폰에서 [뽑기 시작]을\n누르세요.\n\n한 번만 찍으면 돼요.\n\n이 QR은 열쇠와 같아요.\n학생들에게 보이지 마세요.\n\n" + link;
            }
            else
            {
                _head.Text = "리모컨이 켜져 있어요";
                _say.Text = link + "\n\n이 창은 닫아도 돼요.\n한결을 끄면 리모컨도 꺼져요."
                    + (_remote.LastAt == null ? "" : "\n\n마지막 신호: " + _remote.LastAt.Value.ToString("tt h:mm:ss", new CultureInfo("ko-KR")));
            }

            if (!_remote.On) Add("켜기", true, () => Try(_remote.TurnOn));
            Add("닫기", _remote.On, Close);
            if (_remote.On)
            {
                if (qr && _remote.Met) Add("QR 닫기", false, () => { _again = false; Fill(); });
                if (!qr) Add("폰 더 잇기", false, () => { _again = true; Fill(); });
                if (_remote.Met) Add("모두 끊기", false, () =>
                {
                    if (Dialogs.Ask(this, "이어진 폰을 모두 끊을까요?\n다시 쓰려면 새 QR을 찍어야 해요.", "모두 끊기", "취소") == 0) { _again = false; Try(_remote.NewPhone); }
                });
                Add("리모컨 끄기", false, () => { _again = false; _remote.TurnOff(); });
            }
            Arrange(qr);
            ResumeLayout();
        }

        private void Try(Action run)
        {
            try { run(); }
            catch (Exception) { Dialogs.Ask(this, "열쇠를 저장하지 못해서 켤 수 없어요.\n저장 공간이 꽉 찼는지 봐 주세요.", "확인"); }
        }

        private static int Tall(Label l, int room)
        {
            using (var g = l.CreateGraphics())
            {
                g.TextRenderingHint = Theme.TextHint;
                return (int)Math.Ceiling(g.MeasureString(l.Text, l.Font, room - 4).Height + l.Font.GetHeight(g) * .4f);
            }
        }

        private void Arrange(bool qr)
        {
            int gap = Px(22), size = qr ? _qr.Image.Width + Px(6) : 0, room = Px(qr ? 290 : 400), left = qr ? gap + size + gap : gap, width = left + room + gap;
            _head.SetBounds(left, gap, room, Tall(_head, room));
            _say.SetBounds(left, _head.Bottom + Px(8), room, Tall(_say, room));
            int y = _say.Bottom;
            if (qr) { _qr.SetBounds(gap, gap, size, size); y = Math.Max(y, _qr.Bottom); }
            int wide = width - 2 * gap + Px(4);
            _row.MaximumSize = new Size(wide, 0);
            _row.Location = new Point(gap - Px(4), y + Px(12));
            ClientSize = new Size(width, _row.Top + _row.GetPreferredSize(new Size(wide, 0)).Height + Px(18));
        }

        private void Add(string text, bool main, Action run)
        {
            var b = Theme.FlatButton(text, main);
            b.Click += (s, e) => BeginInvoke(run);   // 누른 단추가 다시 그리면서 없어질 수 있다
            _row.Controls.Add(b);
        }
    }
}
