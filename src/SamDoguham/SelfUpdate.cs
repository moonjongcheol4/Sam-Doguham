using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>
    /// 샘 도구함이 자기 자신을 새 버전으로 바꾸는 일 담당.
    ///
    /// 윈도우에서는 켜져 있는 exe를 지우거나 덮어쓸 수 없지만 "이름 바꾸기"는 된다. 그래서
    ///  1) 새 exe를 같은 폴더에 임시 이름(.new)으로 받는다 → 확인값(SHA-256)과 버전 검사
    ///  2) 지금 exe의 이름을 .old-…로 바꾼다
    ///  3) 새 exe를 원래 이름으로 바꾼다 (바탕화면 바로가기가 그대로 통한다)
    ///  4) 새 exe를 켜고 지금 것은 꺼진다. 새 샘 도구함이 화면을 띄운 뒤 .old-… 파일을 지운다
    /// 중간에 실패하면 원래 exe로 되돌린다.
    /// </summary>
    public static class SelfUpdate
    {
        /// <summary>버전 확인 결과를 저장할 때 쓰는 이름. 도구 id는 영어로 시작하므로 겹치지 않는다.</summary>
        public const string Key = "_self";

        /// <summary>업데이트 직후 켜졌다는 표시 (앞의 샘 도구함이 꺼질 때까지 기다린다)</summary>
        public const string RestartFlag = "--updated";

        public const string ReleasePage = "https://github.com/" + Store.Owner + "/Sam-Doguham/releases/latest";

        public static readonly ToolSpec Spec = new ToolSpec
        {
            Id = Key, Name = "샘 도구함", Kind = "app", Repo = "Sam-Doguham", Asset = "SamDoguham.exe"
        };

        public static Version Current => Assembly.GetExecutingAssembly().GetName().Version;
        public static string CurrentText => Current.ToString(3);

        public static bool IsNewer(PackageInfo pkg)
        {
            var v = pkg == null ? null : Store.ParseVersion(pkg.Tag);
            return v != null && v > Current;
        }

        /// <summary>내려받기 → 검사 → 바꿔치기 → 새 버전 켜기. 끝나면 부른 쪽에서 창을 닫는다.</summary>
        public static async Task ApplyAsync(PackageInfo pkg, IProgress<int> progress)
        {
            string exe = Application.ExecutablePath;
            string fresh = exe + ".new";
            try
            {
                CheckWritable(Path.GetDirectoryName(exe));
                Store.TryDelete(fresh);
                await GitHub.DownloadVerifiedAsync(pkg, fresh, progress);
                CheckVersion(fresh, Current, pkg.Tag);
                await Task.Run(() => SwapAndStart(exe, fresh, Start));
            }
            finally
            {
                Store.TryDelete(fresh);
            }
        }

        /// <summary>exe가 있는 폴더에 파일을 쓸 수 있는지 미리 본다.</summary>
        private static void CheckWritable(string folder)
        {
            string probe = Path.Combine(folder, "samdoguham-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            }
            catch (Exception)
            {
                throw new ToolboxException("샘 도구함이 있는 폴더에 파일을 저장할 권한이 없어요.\nSamDoguham.exe를 바탕화면이나 문서 폴더로 옮긴 뒤 다시 해 주세요.\n\n지금 위치: " + folder);
            }
        }

        /// <summary>
        /// 받은 exe 안에 적힌 버전이 정말 더 높은지 본다.
        /// 배포할 때 버전 숫자를 안 올린 exe를 올렸다면, 업데이트해도 "새 버전 있음"이 끝없이 뜨기 때문이다.
        /// </summary>
        internal static void CheckVersion(string file, Version current, string tag)
        {
            var inside = Store.ParseVersion(FileVersionInfo.GetVersionInfo(file).FileVersion);
            if (inside == null || inside <= current)
                throw new ToolboxException($"배포된 파일({tag}) 안의 버전이 지금 버전보다 높지 않아 업데이트를 멈췄어요.\n지금 샘 도구함은 그대로예요. 만든 선생님께 알려 주세요.");
        }

        /// <summary>이름을 바꿔치기하고 새 exe를 켠다. 실패하면 원래 exe로 되돌린다.</summary>
        internal static void SwapAndStart(string exe, string fresh, Action<string> start)
        {
            string old = exe + ".old-" + DateTime.Now.ToString("yyyyMMddHHmmss");
            MoveWithRetry(exe, old);
            try
            {
                MoveWithRetry(fresh, exe);
                start(exe);
            }
            catch (Exception)
            {
                if (File.Exists(exe)) MoveWithRetry(exe, fresh);
                MoveWithRetry(old, exe);
                throw new ToolboxException("새 버전으로 바꾸지 못해서 원래 버전으로 되돌렸어요.\n백신이나 학교 PC의 실행 제한 때문일 수 있어요.");
            }
        }

        /// <summary>글꼴을 바꾼 뒤처럼, 지금 샘 도구함을 그대로 다시 켠다. 부른 쪽에서 창을 닫는다.</summary>
        public static void Restart() => Start(Application.ExecutablePath);

        private static void Start(string exe)
        {
            using (Process.Start(new ProcessStartInfo(exe, RestartFlag)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(exe)
            })) { }
        }

        /// <summary>백신이 새 파일을 검사하느라 잠깐 잡고 있을 수 있어 몇 번 다시 해 본다.</summary>
        private static void MoveWithRetry(string from, string to)
        {
            for (int i = 1; ; i++)
            {
                try { File.Move(from, to); return; }
                catch (IOException) when (i < 10) { Thread.Sleep(300); }
                catch (UnauthorizedAccessException) when (i < 10) { Thread.Sleep(300); }
            }
        }

        /// <summary>업데이트 뒤에 남은 옛 exe를 지운다. 아직 꺼지는 중이면 잠깐 기다렸다 다시 한다.</summary>
        public static Task CleanUpAsync() => Task.Run(() => CleanUp(Application.ExecutablePath));

        internal static void CleanUp(string exe)
        {
            try
            {
                for (int i = 0; i < 10; i++)
                {
                    var left = Directory.GetFiles(Path.GetDirectoryName(exe), Path.GetFileName(exe) + ".old-*");
                    if (left.Length == 0) return;
                    foreach (string f in left) Store.TryDelete(f);
                    Thread.Sleep(500);
                }
            }
            catch (Exception) { /* 못 지우면 다음에 켤 때 다시 지운다 */ }
        }
    }
}
