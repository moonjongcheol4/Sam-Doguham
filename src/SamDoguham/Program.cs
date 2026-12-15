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
        private static void Main()
        {
            // 샘 도구함은 한 번만 켜지게 한다
            using (var guard = new Mutex(true, @"Local\SamDoguham", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("샘 도구함이 이미 열려 있어요. 작업 표시줄을 확인해 주세요.", "샘 도구함");
                    return;
                }

                // GitHub는 TLS 1.2 이상만 받는다
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                Application.EnableVisualStyles();
                // true: 글자를 그림 그리기 방식(GDI+)으로 그려서, exe 안에 넣은 주아체가 모든 글자에 보이게 한다
                Application.SetCompatibleTextRenderingDefault(true);
                Theme.LoadFonts();
                Application.Run(new MainForm());
            }
        }
    }
}
