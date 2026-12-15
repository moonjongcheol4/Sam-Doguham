using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace SamDoguham
{
    /// <summary>
    /// API 키 보관함. 키는 %LOCALAPPDATA%\SamDoguham\keys.json 한 곳에 모아 둔다.
    /// 윈도우 암호화(DPAPI)로 잠가서, 이 컴퓨터의 이 윈도우 사용자만 풀 수 있다.
    /// 파일 모양은 품의 도우미와 같아서(keys_enc, "dpapi:…") 파이썬 프로그램도 그대로 읽을 수 있다.
    ///   { "schemaVersion": 1, "keys_enc": { "gemini": "dpapi:…", "neis": "dpapi:…" } }
    /// </summary>
    public static class KeyVault
    {
        public const string Neis = "neis";
        private const string Prefix = "dpapi:";

        /// <summary>keys.json의 모양 (이름을 바꾸면 다른 프로그램이 못 읽는다)</summary>
        public class KeyFile
        {
            public int schemaVersion { get; set; } = 1;
            public Dictionary<string, string> keys_enc { get; set; } = new Dictionary<string, string>();
        }

        public static readonly string FilePath = Path.Combine(Store.Root, "keys.json");

        /// <summary>품의 도우미가 키를 저장하는 곳 (가져오기용)</summary>
        public static readonly string PumuiFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "품의도우미", "settings.json");

        private static KeyFile Load()
        {
            if (!File.Exists(FilePath)) return new KeyFile();
            string text = File.ReadAllText(FilePath, Encoding.UTF8); // 못 읽으면 예외 → 덮어쓰지 않는다
            try
            {
                var f = Store.Parse<KeyFile>(text);
                if (f != null)
                {
                    f.keys_enc = f.keys_enc ?? new Dictionary<string, string>();
                    return f;
                }
            }
            catch (Exception) { /* 아래에서 백업 */ }
            File.Move(FilePath, FilePath + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            return new KeyFile();
        }

        /// <summary>저장된 키가 있는지 (풀 수 있는지는 따지지 않음)</summary>
        public static bool Has(string id)
        {
            try { return Load().keys_enc.TryGetValue(id, out var v) && !string.IsNullOrEmpty(v); }
            catch (Exception) { return false; }
        }

        /// <summary>키를 꺼낸다. 없거나 풀 수 없으면 빈 글자.</summary>
        public static string Get(string id)
        {
            try { return Load().keys_enc.TryGetValue(id, out var v) ? Unlock(v) : ""; }
            catch (Exception) { return ""; }
        }

        public static void Set(string id, string key)
        {
            var f = Load();
            f.keys_enc[id] = Lock(key);
            Store.WriteJson(FilePath, f);
        }

        public static void Remove(string id)
        {
            var f = Load();
            if (f.keys_enc.Remove(id)) Store.WriteJson(FilePath, f);
        }

        // ── 잠그기·풀기 ────────────────────────────────────────

        internal static string Lock(string key) =>
            Prefix + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser));

        internal static string Unlock(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return "";
            try
            {
                if (saved.StartsWith(Prefix, StringComparison.Ordinal))
                    return Encoding.UTF8.GetString(ProtectedData.Unprotect(
                        Convert.FromBase64String(saved.Substring(Prefix.Length)), null, DataProtectionScope.CurrentUser));
                // 품의 도우미가 암호화에 실패했을 때 쓰던 예전 방식 (가져올 때 다시 잠근다)
                if (saved.StartsWith("b64:", StringComparison.Ordinal))
                    return Encoding.UTF8.GetString(Convert.FromBase64String(saved.Substring(4)));
            }
            catch (Exception) { /* 다른 컴퓨터에서 복사해 온 파일 등 */ }
            return "";
        }

        // ── 품의 도우미에서 가져오기 ────────────────────────────

        /// <summary>품의 도우미에는 있고 샘 도구함에는 없는 AI 키들 (회사 id → 키)</summary>
        public static Dictionary<string, string> FindPumuiKeys()
        {
            var result = new Dictionary<string, string>();
            try
            {
                if (!File.Exists(PumuiFile)) return result;
                var f = Store.Parse<KeyFile>(File.ReadAllText(PumuiFile, Encoding.UTF8));
                foreach (var ai in AiProvider.All)
                {
                    if (f?.keys_enc == null || !f.keys_enc.TryGetValue(ai.Id, out var saved) || Has(ai.Id)) continue;
                    string key = Unlock(saved);
                    if (key.Length > 0) result[ai.Id] = key;
                }
            }
            catch (Exception) { /* 못 읽으면 가져올 것이 없는 것으로 */ }
            return result;
        }

        /// <summary>화면에 보여 줄 때: 끝 네 글자만 남긴다.</summary>
        public static string Mask(string key) =>
            string.IsNullOrEmpty(key) ? "" : "••••••" + (key.Length >= 12 ? key.Substring(key.Length - 4) : "");

        /// <summary>복사할 때 딸려 온 빈칸·따옴표·줄바꿈을 뗀다.</summary>
        public static string Clean(string key) => (key ?? "").Trim().Trim('"', '\'').Trim();

        /// <summary>키로 쓸 수 있는 모양인지 (영어·숫자·기호만, 중간에 빈칸 없음)</summary>
        public static bool LooksLikeKey(string key) =>
            key != null && key.Length >= 16 && key.Length <= 500 && key.All(c => c > 32 && c < 127);
    }
}
