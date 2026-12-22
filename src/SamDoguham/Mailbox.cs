using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace SamDoguham
{
    /// <summary>
    /// 우체통: 폰 출석 앱과 이 컴퓨터를 잇는 작은 저장소(Firebase Realtime Database).
    /// 글은 폰이나 컴퓨터에서 잠가서 넣고, 꺼내면 바로 지운다. 열쇠는 QR로만 건네므로 우체통 주인도 내용을 못 본다.
    /// 잠그는 방식은 출석 앱의 link.js와 꼭 같아야 한다: iv(16) + AES-CBC + HMAC-SHA256(통 이름 + iv + 글)
    /// 우체통 규칙은 mailbox\rules.json에 있다.
    /// </summary>
    public class Mailbox
    {
        /// <summary>우체통 주소. 비어 있으면 '폰 출결과 잇기'가 보이지 않는다.</summary>
        public static string Host = "hangyeol-29f7d-default-rtdb.asia-southeast1.firebasedatabase.app";

        private static readonly HttpClient Http = MakeClient();
        internal static string Scheme = "https://";   // 시험할 때만 바꾼다

        private readonly byte[] _enc, _mac;
        public readonly string ToPc, ToPhone;

        public Mailbox(string secret)
        {
            byte[] k = From64(secret);
            if (k.Length != 32) throw new FormatException("열쇠가 올바르지 않습니다.");
            _enc = Sign(k, Encoding.UTF8.GetBytes("enc"));
            _mac = Sign(k, Encoding.UTF8.GetBytes("mac"));
            ToPc = To64(Sign(k, Encoding.UTF8.GetBytes("to-pc")));
            ToPhone = To64(Sign(k, Encoding.UTF8.GetBytes("to-phone")));
        }

        public static string NewSecret()
        {
            var k = new byte[32];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(k);
            return To64(k);
        }

        /// <summary>폰 카메라로 찍으면 출석 앱이 열리면서 이 컴퓨터와 이어진다. # 뒤는 인터넷으로 보내지지 않고 폰 안에서만 읽힌다.</summary>
        public static string QrText(string secret, string roster = "") => AppUrl + "#HGL1." + secret + "." + Host + (roster.Length > 0 ? "~" + roster : "");
        public const string AppUrl = "https://moonjongcheol4.github.io/attendance/";

        // ── 주고받기 ───────────────────────────────────────────

        public async Task PutAsync(string box, string id, object message)
        {
            using (var body = new StringContent("\"" + Seal(box, Store.ToJson(message)) + "\"", Encoding.UTF8, "application/json"))
            using (var res = await Http.PutAsync(Url(box, id), body).ConfigureAwait(false)) res.EnsureSuccessStatusCode();
        }

        /// <summary>통에 든 글 전부 (이름 → 풀린 글, 풀 수 없으면 null)</summary>
        public async Task<Dictionary<string, string>> ReadAsync(string box)
        {
            string text = await Http.GetStringAsync(Url(box, null)).ConfigureAwait(false);
            var all = text == null || text.Trim() == "null" ? null : Store.ParseLoose(text) as Dictionary<string, object>;   // 빈 통
            return all == null ? new Dictionary<string, string>() : all.ToDictionary(p => p.Key, p => Unseal(box, p.Value as string));
        }

        /// <summary>id가 null이면 통을 비운다.</summary>
        public async Task DeleteAsync(string box, string id)
        {
            using (var res = await Http.DeleteAsync(Url(box, id)).ConfigureAwait(false)) res.EnsureSuccessStatusCode();
        }

        private static string Url(string box, string id) => Scheme + Host + "/box/" + box + (id == null ? "" : "/" + Uri.EscapeDataString(id)) + ".json";

        private static HttpClient MakeClient()
        {
            var http = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("SamDoguham/1.0");
            return http;
        }

        // ── 잠그기·풀기 ────────────────────────────────────────

        internal string Seal(string box, string text)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = _enc;
                aes.GenerateIV();
                byte[] plain = Encoding.UTF8.GetBytes(text), ct;
                using (var t = aes.CreateEncryptor()) ct = t.TransformFinalBlock(plain, 0, plain.Length);
                var body = aes.IV.Concat(ct).ToArray();
                return To64(body.Concat(Sign(_mac, Encoding.UTF8.GetBytes(box).Concat(body).ToArray())).ToArray());
            }
        }

        internal string Unseal(string box, string sealed_)
        {
            try
            {
                byte[] all = From64(sealed_);
                if (all.Length < 64) return null;
                var body = all.Take(all.Length - 32).ToArray();
                byte[] want = Sign(_mac, Encoding.UTF8.GetBytes(box).Concat(body).ToArray());
                int diff = 0;
                for (int i = 0; i < 32; i++) diff |= want[i] ^ all[body.Length + i];
                if (diff != 0) return null;
                using (var aes = Aes.Create())
                {
                    aes.Key = _enc;
                    aes.IV = body.Take(16).ToArray();
                    using (var t = aes.CreateDecryptor()) return Encoding.UTF8.GetString(t.TransformFinalBlock(body, 16, body.Length - 16));
                }
            }
            catch (Exception) { return null; }
        }

        private static byte[] Sign(byte[] key, byte[] data) { using (var h = new HMACSHA256(key)) return h.ComputeHash(data); }
        internal static string To64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        internal static byte[] From64(string s)
        {
            s = (s ?? "").Replace('-', '+').Replace('_', '/');
            return Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '='));
        }
    }
}
