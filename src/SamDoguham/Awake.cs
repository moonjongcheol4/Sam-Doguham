using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 설정·도움말·안내 창(ShowDialog)이 뜨면 윈도우 폼은 한결의 다른 창을 모두 잠근다.
    /// 늘 떠 있는 창(급식·메모장·타이머)은 그때도 옮기고 닫을 수 있어야 하므로, 잠기면 바로 다시 푼다.
    /// 큰 창은 그대로 잠겨 있다.
    /// </summary>
    internal static class Awake
    {
        private const int WM_ENABLE = 0x000A;

        [DllImport("user32.dll")] private static extern bool EnableWindow(IntPtr window, bool enable);

        /// <summary>창의 WndProc에서 base.WndProc 다음에 부른다.</summary>
        public static void Keep(Form f, ref Message m)
        {
            if (m.Msg != WM_ENABLE || m.WParam != IntPtr.Zero || !f.IsHandleCreated || f.Disposing || f.IsDisposed) return;
            // 잠그는 일이 다 끝난 다음에 푼다
            f.BeginInvoke(new Action(() => { if (f.IsHandleCreated && !f.IsDisposed) EnableWindow(f.Handle, true); }));
        }
    }
}
