using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

namespace SamDoguham
{
    /// <summary>
    /// 사진관(인생네컷): 이 컴퓨터 안에서만 열리는 작은 사진관.
    /// 화면(tools-html/photo)은 exe 안에 들어 있고, 127.0.0.1에서만 받으므로 인터넷으로 나가지 않는다.
    /// 교실 PC 웹캠으로 찍은 사진은 '사진\한결 사진관\활동 이름' 폴더에 바로 저장한다.
    ///
    /// 다른 웹사이트가 몰래 부르지 못하게
    ///  - 한결을 켤 때마다 새 열쇠(Key)를 만들고, /api/ 는 X-Hangyeol 머리말에 그 열쇠가 있어야 받는다.
    ///    열쇠는 주소의 # 뒤에만 실어 보내므로 요청에 섞여 나가지 않는다.
    ///  - Host 머리말이 127.0.0.1 / localhost 가 아니면 받지 않는다.
    /// </summary>
    public static class PhotoServer
    {
        private const int FirstPort = 47815, PortTries = 10;
        private const int MaxBody = 12 * 1024 * 1024;     // 사진 한 장 · 로고가 든 활동 설정
        private const int MaxHeader = 32 * 1024;

        public static readonly string DataRoot = Path.Combine(Store.Root, "Photo");
        private static readonly string ActivityRoot = Path.Combine(DataRoot, "activities");
        private static readonly string FolderFile = Path.Combine(DataRoot, "folders.json");
        public static string PhotoRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "한결 사진관");

        private static readonly Regex IdRule = new Regex("^[a-z0-9]{6,32}$");
        private static readonly object Gate = new object();
        private static TcpListener _listener;
        private static string _key;
        public static int Port { get; private set; }

        /// <summary>켜져 있지 않으면 켜고, 열 주소를 돌려준다.</summary>
        public static string Start()
        {
            lock (Gate)
            {
                if (_listener == null)
                {
                    var bytes = new byte[24];
                    using (var r = RandomNumberGenerator.Create()) r.GetBytes(bytes);
                    _key = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

                    Exception last = null;
                    for (int p = FirstPort; p < FirstPort + PortTries && _listener == null; p++)
                    {
                        try
                        {
                            var l = new TcpListener(IPAddress.Loopback, p);
                            l.Start();
                            _listener = l;
                            Port = p;
                        }
                        catch (SocketException e) { last = e; }
                    }
                    if (_listener == null) throw new IOException("사진관 문을 열 자리(포트)를 찾지 못했어요.", last);
                    Task.Run(AcceptLoop);
                }
                return $"http://127.0.0.1:{Port}/#k={_key}";
            }
        }

        /// <summary>알깨기 화면의 주소 (서버와 열쇠는 사진관과 같이 쓴다)</summary>
        public static string StartEgg() => Start().Replace("/#k=", "/egg/#k=");

        private static async Task AcceptLoop()
        {
            while (true)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                catch (ObjectDisposedException) { return; }
                catch (SocketException) { continue; }
                _ = Task.Run(() => Serve(client));
            }
        }

        // ════════════════════════════════════════════════════════
        //  HTTP 한 번 주고받기 (한 연결에 요청 하나, 응답 뒤 닫는다)
        // ════════════════════════════════════════════════════════

        private class Request
        {
            public string Method, Path;
            public Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public byte[] Body = new byte[0];
        }

        private class Reply
        {
            public int Status = 200;
            public string Type = "application/json; charset=utf-8";
            public byte[] Body = new byte[0];
            public static Reply Json(string json, int status = 200) => new Reply { Status = status, Body = Encoding.UTF8.GetBytes(json) };
            public static Reply Error(int status, string message) => Json(Store.ToJson(new { error = message }), status);
        }

        private static void Serve(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 15000;
                    client.SendTimeout = 15000;
                    var stream = client.GetStream();
                    var req = Read(stream);
                    if (req == null) return;
                    Reply reply;
                    try { reply = Route(req); }
                    catch (Exception e) { reply = Reply.Error(500, e.Message); }
                    Write(stream, reply);
                }
                catch (Exception) { /* 끊긴 연결은 그냥 버린다 */ }
            }
        }

        private static Request Read(NetworkStream stream)
        {
            // 머리말은 빈 줄(\r\n\r\n)에서 끝난다
            var head = new MemoryStream();
            uint last4 = 0;
            while (last4 != 0x0D0A0D0A)
            {
                int b = stream.ReadByte();
                if (b < 0) return null;
                head.WriteByte((byte)b);
                if (head.Length > MaxHeader) return null;
                last4 = (last4 << 8) | (uint)b;
            }
            var lines = Encoding.ASCII.GetString(head.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None);
            var first = lines[0].Split(' ');
            if (first.Length < 2) return null;
            var req = new Request { Method = first[0].ToUpperInvariant(), Path = first[1] };
            foreach (var line in lines.Skip(1))
            {
                int colon = line.IndexOf(':');
                if (colon > 0) req.Headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }
            if (req.Headers.TryGetValue("Content-Length", out var lenText) && int.TryParse(lenText, out int len) && len > 0)
            {
                if (len > MaxBody) throw new IOException("too large");
                req.Body = new byte[len];
                int got = 0;
                while (got < len)
                {
                    int n = stream.Read(req.Body, got, len - got);
                    if (n <= 0) return null;
                    got += n;
                }
            }
            return req;
        }

        private static void Write(NetworkStream stream, Reply r)
        {
            string reason = r.Status == 200 ? "OK" : r.Status == 404 ? "Not Found" : r.Status == 403 ? "Forbidden" : r.Status == 400 ? "Bad Request" : "Error";
            var head = new StringBuilder()
                .Append($"HTTP/1.1 {r.Status} {reason}\r\n")
                .Append($"Content-Type: {r.Type}\r\n")
                .Append($"Content-Length: {r.Body.Length}\r\n")
                .Append("Cache-Control: no-store\r\n")
                .Append("X-Content-Type-Options: nosniff\r\n")
                .Append("Referrer-Policy: no-referrer\r\n")
                .Append("Connection: close\r\n\r\n");
            var bytes = Encoding.ASCII.GetBytes(head.ToString());
            stream.Write(bytes, 0, bytes.Length);
            if (r.Body.Length > 0) stream.Write(r.Body, 0, r.Body.Length);
            stream.Flush();
        }

        // ════════════════════════════════════════════════════════
        //  길 안내
        // ════════════════════════════════════════════════════════

        private static Reply Route(Request req)
        {
            // 다른 이름으로 들어온 요청(DNS 바꿔치기)은 받지 않는다
            req.Headers.TryGetValue("Host", out var host);
            if (host != $"127.0.0.1:{Port}" && host != $"localhost:{Port}") return Reply.Error(403, "forbidden");

            string path = req.Path;
            int q = path.IndexOfAny(new[] { '?', '#' });
            if (q >= 0) path = path.Substring(0, q);
            path = Uri.UnescapeDataString(path);

            if (!path.StartsWith("/api/")) return req.Method == "GET" ? Static(path) : Reply.Error(405, "method");

            req.Headers.TryGetValue("X-Hangyeol", out var key);
            if (string.IsNullOrEmpty(key) || !SameText(key, _key)) return Reply.Error(403, "열쇠가 맞지 않아요. 한결에서 다시 열어 주세요.");

            var parts = path.Substring(5).Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            lock (Gate)
            {
                if (parts.Length >= 1 && parts[0] == "egg")   // 알깨기 기록
                {
                    if (parts.Length == 1 && req.Method == "GET") return Reply.Json(EggBook.ReadAll());
                    if (parts.Length == 3 && req.Method == "PUT")
                    {
                        string wrong = EggBook.Save(parts[1], parts[2], req.Body);
                        return wrong == null ? Reply.Json("{\"ok\":true}") : Reply.Error(400, wrong);
                    }
                    return Reply.Error(404, "not found");
                }
                if (parts.Length == 1 && parts[0] == "info" && req.Method == "GET") return Info();
                if (parts.Length >= 1 && parts[0] == "activities")
                {
                    if (parts.Length == 1 && req.Method == "GET") return ListActivities();
                    if (parts.Length < 2 || !IdRule.IsMatch(parts[1])) return Reply.Error(400, "활동 번호가 올바르지 않아요.");
                    string id = parts[1];
                    if (parts.Length == 2 && req.Method == "PUT") return SaveActivity(id, req.Body);
                    if (parts.Length == 2 && req.Method == "DELETE") return DeleteActivity(id);
                    if (parts.Length == 3 && parts[2] == "open" && req.Method == "POST") return OpenFolder(id);
                    if (parts.Length == 3 && parts[2] == "photos" && req.Method == "GET") return ListPhotos(id);
                    if (parts.Length == 3 && parts[2] == "photos" && req.Method == "POST") return SavePhoto(id, req.Body);
                    if (parts.Length == 4 && parts[2] == "photos" && req.Method == "GET") return GetPhoto(id, parts[3]);
                    if (parts.Length == 4 && parts[2] == "photos" && req.Method == "DELETE") return DeletePhoto(id, parts[3]);
                }
            }
            return Reply.Error(404, "not found");
        }

        /// <summary>열쇠 비교 (글자 수만큼 늘 같은 시간이 걸리게)</summary>
        private static bool SameText(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // ── 화면 파일 (exe 안의 tools-html/photo) ─────────────────

        private static readonly Dictionary<string, string> Types = new Dictionary<string, string>
        {
            [".html"] = "text/html; charset=utf-8", [".js"] = "text/javascript; charset=utf-8",
            [".css"] = "text/css; charset=utf-8", [".ttf"] = "font/ttf", [".svg"] = "image/svg+xml", [".png"] = "image/png"
        };

        /// <summary>개발할 때만: 이 환경변수가 있으면 exe 안이 아니라 그 폴더의 화면 파일을 보여 준다 (다시 빌드하지 않고 고쳐 보기)</summary>
        private static readonly string DevFolder = Environment.GetEnvironmentVariable("HANGYEOL_PHOTO_DEV") is string d && Directory.Exists(d) ? d : null;

        private static Reply Static(string path)
        {
            // 알깨기 화면은 /egg/ 아래에 있다
            string set = "photo";
            if (path.StartsWith("/egg/")) { set = "egg"; path = path.Substring(4); }
            if (path == "/") path = "/index.html";
            string name = path.TrimStart('/');
            if (name.Contains("/") || name.Contains("\\") || name.Contains("..")) return Reply.Error(404, "not found");
            string ext = Path.GetExtension(name).ToLowerInvariant();
            if (!Types.TryGetValue(ext, out var type)) return Reply.Error(404, "not found");

            byte[] body;
            if (ext == ".ttf")
            {
                // 글꼴은 한결에 들어 있는 것을 그대로 쓴다 (인터넷 없이도 나오게)
                if (!AppFont.All.Any(f => f.Regular == name || f.Bold == name)) return Reply.Error(404, "not found");
                body = AppFont.Read(name);
            }
            else if (DevFolder != null && set == "photo")
            {
                string file = Path.Combine(DevFolder, name);
                if (!File.Exists(file)) return Reply.Error(404, "not found");
                body = File.ReadAllBytes(file);
            }
            else
            {
                using (var s = typeof(PhotoServer).Assembly.GetManifestResourceStream("SamDoguham." + set + "." + name))
                {
                    if (s == null) return Reply.Error(404, "not found");
                    using (var ms = new MemoryStream()) { s.CopyTo(ms); body = ms.ToArray(); }
                }
            }
            return new Reply { Type = type, Body = body };
        }

        // ── 활동 ──────────────────────────────────────────────

        private static Reply Info()
        {
            var settings = Store.LoadSettings(out _);
            return Reply.Json(Store.ToJson(new
            {
                school = settings?.School?.IsValid() == true ? settings.School.Name : null,
                folder = PhotoRoot
            }));
        }

        private static string ActivityFile(string id) => Path.Combine(ActivityRoot, id + ".json");

        private static Reply ListActivities()
        {
            var items = new List<string>();
            if (Directory.Exists(ActivityRoot))
                foreach (var file in Directory.GetFiles(ActivityRoot, "*.json"))
                {
                    string id = Path.GetFileNameWithoutExtension(file);
                    if (!IdRule.IsMatch(id)) continue;
                    string raw;
                    try { raw = File.ReadAllText(file, Encoding.UTF8); if (!(Store.ParseLoose(raw) is Dictionary<string, object>)) continue; }
                    catch (Exception) { continue; }
                    items.Add("{\"count\":" + Photos(id).Count + ",\"data\":" + raw + "}");
                }
            return Reply.Json("[" + string.Join(",", items) + "]");
        }

        private static Reply SaveActivity(string id, byte[] body)
        {
            string raw = Encoding.UTF8.GetString(body);
            Dictionary<string, object> data;
            try { data = Store.ParseLoose(raw) as Dictionary<string, object>; }
            catch (Exception) { data = null; }
            if (data == null || !(data.TryGetValue("id", out var inside) && inside as string == id)) return Reply.Error(400, "활동 내용이 올바르지 않아요.");

            Directory.CreateDirectory(ActivityRoot);
            string file = ActivityFile(id), temp = file + ".tmp";
            File.WriteAllText(temp, raw, new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file);
            return Reply.Json("{\"ok\":true}");
        }

        /// <summary>활동 설정만 지운다. 찍은 사진 폴더는 남겨 둔다 (사진을 실수로 잃지 않게).</summary>
        private static Reply DeleteActivity(string id)
        {
            string file = ActivityFile(id);
            if (File.Exists(file)) File.Delete(file);
            return Reply.Json("{\"ok\":true}");
        }

        private static string ActivityName(string id)
        {
            try
            {
                if (Store.ParseLoose(File.ReadAllText(ActivityFile(id), Encoding.UTF8)) is Dictionary<string, object> d && d.TryGetValue("name", out var n) && n is string s)
                    return s;
            }
            catch (Exception) { }
            return null;
        }

        // ── 사진 폴더 ─────────────────────────────────────────

        private static Dictionary<string, string> ReadFolders()
        {
            try { if (File.Exists(FolderFile)) return Store.Parse<Dictionary<string, string>>(File.ReadAllText(FolderFile, Encoding.UTF8)) ?? new Dictionary<string, string>(); }
            catch (Exception) { }
            return new Dictionary<string, string>();
        }

        /// <summary>활동의 사진 폴더. 처음 정한 이름을 계속 쓴다 (활동 이름을 고쳐도 폴더는 그대로).</summary>
        private static string Folder(string id, bool create)
        {
            var folders = ReadFolders();
            if (folders.TryGetValue(id, out var known) && !string.IsNullOrEmpty(known))
            {
                string full = Path.Combine(PhotoRoot, known);
                if (create) Directory.CreateDirectory(full);
                return full;
            }
            if (!create) return null;

            string baseName = Clean(ActivityName(id)) ?? "우리 반 사진";
            string name = baseName;
            for (int n = 2; folders.Values.Contains(name, StringComparer.OrdinalIgnoreCase) || Directory.Exists(Path.Combine(PhotoRoot, name)); n++)
                name = $"{baseName} ({n})";
            folders[id] = name;
            Store.WriteJson(FolderFile, folders);
            string made = Path.Combine(PhotoRoot, name);
            Directory.CreateDirectory(made);
            return made;
        }

        private static string Clean(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            var bad = Path.GetInvalidFileNameChars();
            string s = new string(name.Select(c => bad.Contains(c) ? ' ' : c).ToArray());
            s = Regex.Replace(s, @"\s+", " ").Trim().TrimEnd('.');
            if (s.Length > 60) s = s.Substring(0, 60).Trim();
            return s.Length == 0 ? null : s;
        }

        private static List<FileInfo> Photos(string id)
        {
            string folder = Folder(id, false);
            if (folder == null || !Directory.Exists(folder)) return new List<FileInfo>();
            return new DirectoryInfo(folder).GetFiles("*.jpg").OrderByDescending(f => f.LastWriteTimeUtc).ToList();
        }

        private static string PhotoPath(string id, string name)
        {
            if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name || !name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) return null;
            string folder = Folder(id, false);
            if (folder == null) return null;
            string full = Path.Combine(folder, name);
            return File.Exists(full) ? full : null;
        }

        private static Reply ListPhotos(string id)
        {
            var list = Photos(id).Select(f => new
            {
                name = f.Name,
                size = f.Length,
                time = f.LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
            });
            return Reply.Json(Store.ToJson(list.ToList()));
        }

        private static Reply SavePhoto(string id, byte[] body)
        {
            if (!File.Exists(ActivityFile(id))) return Reply.Error(404, "활동을 찾지 못했어요.");
            if (body.Length < 1024 || body[0] != 0xFF || body[1] != 0xD8 || body[2] != 0xFF) return Reply.Error(400, "올바른 사진이 아니에요.");

            string folder = Folder(id, true);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss", CultureInfo.InvariantCulture);
            string name = stamp + ".jpg";
            for (int n = 2; File.Exists(Path.Combine(folder, name)); n++) name = $"{stamp} ({n}).jpg";
            File.WriteAllBytes(Path.Combine(folder, name), body);
            return Reply.Json(Store.ToJson(new { name }));
        }

        private static Reply GetPhoto(string id, string name)
        {
            string full = PhotoPath(id, name);
            if (full == null) return Reply.Error(404, "사진을 찾지 못했어요.");
            return new Reply { Type = "image/jpeg", Body = File.ReadAllBytes(full) };
        }

        /// <summary>지운 사진은 휴지통으로 보낸다 (되살릴 수 있게).</summary>
        private static Reply DeletePhoto(string id, string name)
        {
            string full = PhotoPath(id, name);
            if (full == null) return Reply.Error(404, "사진을 찾지 못했어요.");
            FileSystem.DeleteFile(full, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            return Reply.Json("{\"ok\":true}");
        }

        private static Reply OpenFolder(string id)
        {
            string folder = File.Exists(ActivityFile(id)) ? Folder(id, true) : null;
            if (folder == null) return Reply.Error(404, "활동을 찾지 못했어요.");
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true })?.Dispose();
            return Reply.Json("{\"ok\":true}");
        }
    }
}
