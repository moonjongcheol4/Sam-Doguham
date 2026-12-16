using System;
using System.Net;
using System.Threading;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>프로그램 시작점</summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // 한결은 한 번만 켜지게 한다
            using (var guard = new Mutex(true, @"Local\SamDoguham", out bool first))
            {
                // 업데이트 직후라면 앞의 한결이 꺼질 때까지 잠깐 기다린다
                if (!first && Array.IndexOf(args, SelfUpdate.RestartFlag) >= 0) first = WaitForPrevious(guard);
                if (!first && WakeUp()) return;   // 숨어 있던 한결을 앞으로 불러낸다
                if (!first)
                {
                    MessageBox.Show("한결이 이미 열려 있어요. 작업 표시줄을 확인해 주세요.", "한결");
                    return;
                }

                // GitHub는 TLS 1.2 이상만 받는다
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                Application.EnableVisualStyles();
                // true: 글자를 그림 그리기 방식(GDI+)으로 그려서, exe 안에 넣은 글꼴이 모든 글자에 보이게 한다
                Application.SetCompatibleTextRenderingDefault(true);
                Theme.LoadFonts();
                var main = new MainForm();
                Listen(main);
                Application.Run(main);
            }
        }

        private const string WakeName = @"Local\SamDoguham.Show";
        private static EventWaitHandle _wake;

        /// <summary>한결을 또 켜면, 켜져 있는 한결의 큰 창을 보여 준다 (메모만 남기고 닫아 둔 때).</summary>
        private static void Listen(MainForm main)
        {
            try
            {
                _wake = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName);
                ThreadPool.RegisterWaitForSingleObject(_wake, (s, late) =>
                {
                    try { main.BeginInvoke(new Action(main.ShowMain)); } catch (InvalidOperationException) { }
                }, null, Timeout.Infinite, false);
            }
            catch (Exception) { }
        }

        private static bool WakeUp()
        {
            try { using (var e = EventWaitHandle.OpenExisting(WakeName)) return e.Set(); }
            catch (Exception) { return false; }
        }

        private static bool WaitForPrevious(Mutex guard)
        {
            try { return guard.WaitOne(TimeSpan.FromSeconds(20)); }
            catch (AbandonedMutexException) { return true; } // 앞의 것이 꺼지면서 넘겨준 것
        }
    }
}
