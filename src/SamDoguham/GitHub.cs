using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SamDoguham
{
    /// <summary>
    /// 인터넷(GitHub)과 주고받는 일 담당.
    ///  1) 도구 목록(tools.json) 받기
    ///  2) 각 도구의 최신 배포판 확인
    ///  3) 배포 파일 내려받기 → 확인값(SHA-256) 검사 → 설치
    /// </summary>
    public static class GitHub
    {
        private const long MaxBytes = 600L * 1024 * 1024;

        private static readonly HttpClient Http = MakeClient(TimeSpan.FromSeconds(15));
        private static readonly HttpClient Download = MakeClient(TimeSpan.FromMinutes(15));
        private static readonly HttpClient Peek = MakeClient(TimeSpan.FromSeconds(15), follow: false);

        private static HttpClient MakeClient(TimeSpan timeout, bool follow = true)
        {
            var http = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = follow,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseCookies = false
            }) { Timeout = timeout };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SamDoguham/1.0");
            return http;
        }

        // ── 1) 도구 목록 ───────────────────────────────────────

        public static async Task<Catalog> FetchCatalogAsync(List<string> skipped)
        {
            using (var res = await Http.GetAsync(Store.CatalogUrl + "?t=" + DateTime.UtcNow.Ticks))
            {
                Ensure(res, "온라인 도구 목록을 찾지 못했습니다.");
                string text = await res.Content.ReadAsStringAsync();
                Catalog catalog;
                try { catalog = Store.ReadCatalog(text, out var bad); skipped.AddRange(bad); }
                catch (ToolboxException) { throw; }
                catch (Exception) { throw new ToolboxException("온라인 도구 목록의 형식을 읽을 수 없습니다. (쉼표·따옴표를 확인해 주세요)"); }
                if (catalog.Tools.Count == 0) throw new ToolboxException("온라인 도구 목록이 비어 있습니다.");
                try { Store.WriteJson(Store.CatalogFile, catalog); } catch (Exception) { }
                return catalog;
            }
        }

        /// <summary>도구 사용법(help\도구id.md)을 받는다. 아직 설명서가 없는 도구면 null.</summary>
        public static async Task<string> FetchHelpAsync(string toolId)
        {
            using (var res = await Http.GetAsync(Store.HelpUrl + toolId + ".md?t=" + DateTime.UtcNow.Ticks))
            {
                if (res.StatusCode == HttpStatusCode.NotFound) return null;
                Ensure(res, "설명서를 찾지 못했습니다.");
                byte[] data = await res.Content.ReadAsByteArrayAsync();
                if (data.Length == 0 || data.Length > 200 * 1024) return null;
                return Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
            }
        }

        // ── 2) 최신 배포판 확인 ─────────────────────────────────

        /// <summary>
        /// 켤 때마다 하는 가벼운 확인. 최신 배포 페이지가 어느 버전으로 이어지는지만 보고, 아는 버전이면 거기서 끝낸다.
        /// 자세한 확인(API)은 한 인터넷 주소에서 한 시간에 60번까지만 되는데, 학교는 여러 선생님이 주소 하나를 같이 쓰기 때문이다.
        /// </summary>
        public static async Task<PackageInfo> CheckLightAsync(ToolSpec t, PackageInfo known)
        {
            if (known != null)
            {
                using (var ask = new HttpRequestMessage(HttpMethod.Head, $"https://github.com/{Store.Owner}/{t.Repo}/releases/latest"))
                using (var res = await Peek.SendAsync(ask))
                {
                    string to = res.Headers.Location?.ToString() ?? "";
                    int i = to.LastIndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                    if (i >= 0 && Uri.UnescapeDataString(to.Substring(i + 14)) == known.Tag) return known;
                }
            }
            return await CheckAsync(t);
        }

        /// <summary>최신 배포판을 확인한다. 성공하면 PackageInfo, 실패하면 예외(이유 메시지).</summary>
        public static async Task<PackageInfo> CheckAsync(ToolSpec t)
        {
            string api = $"https://api.github.com/repos/{Store.Owner}/{t.Repo}/releases/latest";
            using (var req = new HttpRequestMessage(HttpMethod.Get, api))
            {
                req.Headers.Accept.ParseAdd("application/vnd.github+json");
                using (var res = await Http.SendAsync(req))
                {
                    if (res.StatusCode == HttpStatusCode.NotFound)
                        throw new ToolboxException("공개된 배포판이 없습니다. (저장소가 비공개이거나 아직 Releases가 없어요)");
                    Ensure(res, "배포판을 찾지 못했습니다.");

                    var root = Store.ParseLoose(await res.Content.ReadAsStringAsync()) as IDictionary<string, object>;
                    if (root == null) throw new ToolboxException("배포판 정보를 읽을 수 없습니다.");

                    string tag = Str(root, "tag_name");
                    if (Store.ParseVersion(tag) == null) throw new ToolboxException("버전 이름을 읽을 수 없습니다. (v1.2.3 형식을 권장해요)");

                    string ext = t.IsZip() ? ".zip" : ".exe";
                    var assets = (root.TryGetValue("assets", out var a) ? a as IEnumerable : null)?
                        .OfType<IDictionary<string, object>>()
                        .Where(x => Str(x, "state") == "uploaded")
                        .Where(x => string.IsNullOrEmpty(t.Asset)
                            ? Str(x, "name").EndsWith(ext, StringComparison.OrdinalIgnoreCase)
                            : string.Equals(Str(x, "name"), t.Asset, StringComparison.OrdinalIgnoreCase))
                        .ToList() ?? new List<IDictionary<string, object>>();

                    if (assets.Count == 0) throw new ToolboxException($"배포판에 {ext} 파일이 없습니다.");
                    if (assets.Count > 1) throw new ToolboxException($"배포판에 {ext} 파일이 여러 개입니다. tools.json에 asset으로 파일 이름을 지정해 주세요.");

                    var asset = assets[0];
                    string digest = Str(asset, "digest");
                    if (!Regex.IsMatch(digest, "^sha256:[0-9a-fA-F]{64}$"))
                        throw new ToolboxException("파일 확인값(SHA-256)이 없어 자동 설치할 수 없습니다.");

                    long size = Convert.ToInt64(asset.TryGetValue("size", out var sz) ? sz : 0L);
                    string url = Str(asset, "browser_download_url");
                    if (size <= 0 || size > MaxBytes || !IsOfficialStart(url, t.Repo))
                        throw new ToolboxException("배포 파일 주소나 크기가 올바르지 않습니다.");

                    return new PackageInfo
                    {
                        Tag = tag,
                        AssetName = Str(asset, "name"),
                        Url = url,
                        Size = size,
                        Sha256 = digest.Substring(7).ToLowerInvariant()
                    };
                }
            }
        }

        private static string Str(IDictionary<string, object> d, string key) =>
            d.TryGetValue(key, out var v) && v != null ? Convert.ToString(v) : "";

        /// <summary>내 저장소의 Releases 다운로드 주소인지 확인</summary>
        private static bool IsOfficialStart(string url, string repo)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var u)) return false;
            string prefix = $"/{Store.Owner}/{repo}/releases/download/";
            return u.Scheme == Uri.UriSchemeHttps && u.Host == "github.com" &&
                   u.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>내려받기 중에 다른 곳으로 이동했다면 GitHub 공식 서버인지 확인</summary>
        private static bool IsOfficialHost(Uri u) =>
            u.Scheme == Uri.UriSchemeHttps &&
            (u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

        private static void Ensure(HttpResponseMessage res, string notFound)
        {
            if (res.IsSuccessStatusCode) return;
            if (res.StatusCode == HttpStatusCode.NotFound) throw new ToolboxException(notFound);
            if ((int)res.StatusCode == 403 || (int)res.StatusCode == 429)
                throw new ToolboxException("GitHub 확인 횟수 한도에 걸렸습니다. 한 시간쯤 뒤에 다시 확인해 주세요.");
            throw new ToolboxException("GitHub 서버에서 응답을 받지 못했습니다. 잠시 뒤 다시 시도해 주세요.");
        }

        // ── 3) 설치 ────────────────────────────────────────────

        /// <summary>
        /// 내려받기 → 확인값 검사 → 버전 폴더에 저장(zip이면 풀기) → 설치 기록 → 옛 버전 정리.
        /// 확인값이 다르면 아무것도 바꾸지 않고 멈춘다.
        /// </summary>
        public static async Task<Installed> InstallAsync(ToolSpec t, PackageInfo p, IProgress<int> progress)
        {
            string toolDir = Store.ToolFolder(t);
            string versionDir = Path.Combine(toolDir, Store.SafeName(p.Tag));
            Directory.CreateDirectory(toolDir);
            string temp = Path.Combine(toolDir, "download-" + Guid.NewGuid().ToString("N") + ".part");

            try
            {
                await DownloadVerifiedAsync(p, temp, progress);

                // 같은 버전을 다시 설치하는 경우 기존 폴더를 비운다
                if (Directory.Exists(versionDir)) Directory.Delete(versionDir, true);
                Directory.CreateDirectory(versionDir);

                string exeFull;
                if (t.IsZip())
                {
                    // zip 풀기는 시간이 걸릴 수 있어 화면이 멈추지 않게 따로 돌린다
                    exeFull = await Task.Run(() => { ExtractZipSafely(temp, versionDir); return FindExe(t, versionDir); });
                }
                else
                {
                    exeFull = Path.Combine(versionDir, Store.SafeName(p.AssetName));
                    File.Move(temp, exeFull);
                }

                var receipt = new Installed
                {
                    Repo = t.Repo,
                    Tag = p.Tag,
                    ExePath = exeFull.Substring(toolDir.Length).TrimStart('\\', '/'),
                    InstalledAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm")
                };
                Store.SaveInstalled(t, receipt);
                CleanOldVersions(toolDir, versionDir);
                return receipt;
            }
            finally
            {
                Store.TryDelete(temp);
            }
        }

        internal static async Task DownloadVerifiedAsync(PackageInfo p, string target, IProgress<int> progress)
        {
            using (var res = await Download.GetAsync(p.Url, HttpCompletionOption.ResponseHeadersRead))
            {
                if (res.RequestMessage?.RequestUri == null || !IsOfficialHost(res.RequestMessage.RequestUri))
                    throw new ToolboxException("GitHub 공식 서버가 아닌 곳으로 이동해서 내려받기를 멈췄습니다.");
                Ensure(res, "배포 파일을 찾을 수 없습니다.");

                using (var sha = SHA256.Create())
                using (var input = await res.Content.ReadAsStreamAsync())
                using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                {
                    var buffer = new byte[81920];
                    long total = 0;
                    int lastPercent = -1;
                    while (true)
                    {
                        int n = await input.ReadAsync(buffer, 0, buffer.Length);
                        if (n <= 0) break;
                        total += n;
                        if (total > p.Size) throw new ToolboxException("받은 파일이 배포 정보보다 큽니다.");
                        sha.TransformBlock(buffer, 0, n, null, 0);
                        await output.WriteAsync(buffer, 0, n);
                        int percent = (int)(total * 100 / p.Size);
                        if (percent != lastPercent) { lastPercent = percent; progress?.Report(percent); }
                    }
                    sha.TransformFinalBlock(new byte[0], 0, 0);
                    string hex = BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant();
                    if (total != p.Size || hex != p.Sha256)
                        throw new ToolboxException("받은 파일의 확인값이 배포 정보와 다릅니다. 설치하지 않았습니다.");
                }
            }
        }

        /// <summary>zip을 풀되, 폴더 밖으로 빠져나가는 이상한 경로가 있으면 멈춘다.</summary>
        private static void ExtractZipSafely(string zipPath, string dest)
        {
            string root = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Read, Encoding.UTF8))
            {
                foreach (var entry in zip.Entries)
                {
                    string full = Path.GetFullPath(Path.Combine(root, entry.FullName.Replace('/', '\\')));
                    if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        throw new ToolboxException("zip 파일 안에 잘못된 경로가 있어 설치를 멈췄습니다.");
                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(full);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(full));
                    entry.ExtractToFile(full, true);
                }
            }
        }

        /// <summary>zip을 푼 폴더에서 실행 파일을 찾는다.</summary>
        private static string FindExe(ToolSpec t, string dir)
        {
            if (!string.IsNullOrEmpty(t.Exe))
            {
                string path = Path.Combine(dir, t.Exe);
                if (File.Exists(path)) return path;
                throw new ToolboxException($"zip 안에서 {t.Exe} 파일을 찾지 못했습니다.");
            }
            // 위쪽 폴더부터 찾는다 (zip 안에 폴더가 하나 더 있는 경우까지)
            for (int depth = 0; depth <= 2; depth++)
            {
                var found = ExesAtDepth(dir, depth).ToList();
                if (found.Count == 1) return found[0];
                if (found.Count > 1)
                    throw new ToolboxException("zip 안에 실행 파일이 여러 개입니다. tools.json에 exe로 실행 파일을 지정해 주세요.");
            }
            throw new ToolboxException("zip 안에서 실행 파일(.exe)을 찾지 못했습니다.");
        }

        private static IEnumerable<string> ExesAtDepth(string dir, int depth)
        {
            if (depth == 0) return Directory.GetFiles(dir, "*.exe");
            return Directory.GetDirectories(dir).SelectMany(d => ExesAtDepth(d, depth - 1));
        }

        /// <summary>새 버전 설치가 끝나면 옛 버전 폴더를 지운다 (사용 중이면 그냥 둠).</summary>
        private static void CleanOldVersions(string toolDir, string keep)
        {
            foreach (string d in Directory.GetDirectories(toolDir))
            {
                if (string.Equals(d.TrimEnd('\\'), keep.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) continue;
                try { Directory.Delete(d, true); } catch (Exception) { }
            }
            foreach (string f in Directory.GetFiles(toolDir, "*.part"))
                Store.TryDelete(f);
        }
    }
}
