using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace SamDoguham
{
    /// <summary>AI 회사 하나. id는 품의 도우미와 똑같이 맞춘다 (키를 같이 쓰기 위해).</summary>
    public class AiProvider
    {
        public string Id, Name, KeyPage, CheckUrl;

        public static readonly AiProvider[] All =
        {
            new AiProvider { Id = "gemini", Name = "구글 Gemini (무료)", KeyPage = "https://aistudio.google.com/apikey",
                CheckUrl = "https://generativelanguage.googleapis.com/v1beta/models?pageSize=1" },
            new AiProvider { Id = "groq", Name = "Groq (무료)", KeyPage = "https://console.groq.com/keys",
                CheckUrl = "https://api.groq.com/openai/v1/models" },
            new AiProvider { Id = "mistral", Name = "Mistral (무료)", KeyPage = "https://console.mistral.ai/api-keys",
                CheckUrl = "https://api.mistral.ai/v1/models" },
            // OpenRouter의 모델 목록은 키가 틀려도 보여 주므로, 키 정보 주소로 확인한다
            new AiProvider { Id = "openrouter", Name = "OpenRouter (무료 모델)", KeyPage = "https://openrouter.ai/keys",
                CheckUrl = "https://openrouter.ai/api/v1/key" },
            new AiProvider { Id = "anthropic", Name = "Claude (유료)", KeyPage = "https://console.anthropic.com/settings/keys",
                CheckUrl = "https://api.anthropic.com/v1/models?limit=1" },
            new AiProvider { Id = "openai", Name = "ChatGPT (유료)", KeyPage = "https://platform.openai.com/api-keys",
                CheckUrl = "https://api.openai.com/v1/models" }
        };

        public static AiProvider Find(string id) => All.FirstOrDefault(x => x.Id == id);

        /// <summary>키 모양을 보고 회사를 알아낸다. 모르면 null (Mistral 키는 정해진 모양이 없다).</summary>
        public static AiProvider Detect(string key)
        {
            bool Is(string head) => key.StartsWith(head, StringComparison.Ordinal);
            if (Is("AIza") || Is("AQ.")) return Find("gemini");
            if (Is("gsk_")) return Find("groq");
            if (Is("sk-ant-")) return Find("anthropic");
            if (Is("sk-or-")) return Find("openrouter");
            if (Is("sk-")) return Find("openai");
            return null;
        }

        // 다른 주소로 넘어가면서 키가 새 나가지 않도록 자동 이동을 끈다
        private static readonly HttpClient Http =
            new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>
        /// 키가 통하는지 그 회사에 물어본다. 모델 목록 등만 읽으므로 사용량(요금)은 들지 않는다.
        /// 통하면 그냥 끝나고, 아니면 이유를 담은 예외를 낸다.
        /// </summary>
        public async Task CheckAsync(string key)
        {
            using (var req = new HttpRequestMessage(HttpMethod.Get, CheckUrl))
            {
                if (Id == "gemini") req.Headers.TryAddWithoutValidation("x-goog-api-key", key);
                else if (Id == "anthropic")
                {
                    req.Headers.TryAddWithoutValidation("x-api-key", key);
                    req.Headers.TryAddWithoutValidation("anthropic-version", "2023-06-01");
                }
                else req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
                req.Headers.TryAddWithoutValidation("User-Agent", "SamDoguham/1.0");

                using (var res = await Http.SendAsync(req))
                    Judge(res.StatusCode, res.IsSuccessStatusCode ? "" : await res.Content.ReadAsStringAsync());
            }
        }

        internal static void Judge(HttpStatusCode status, string body)
        {
            int code = (int)status;
            if (code >= 200 && code < 300) return;
            if (code == 429) return; // 키는 맞는데 잠깐 많이 쓴 상태
            bool badKey = body.IndexOf("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase) >= 0
                       || body.IndexOf("API key not valid", StringComparison.OrdinalIgnoreCase) >= 0;
            if (code == 401 || badKey) throw new ToolboxException("키가 올바르지 않아요. 빠진 글자가 없는지, 회사를 맞게 골랐는지 확인해 주세요.");
            if (code == 403) throw new ToolboxException("접속을 거절당했어요. 키에 권한이 없거나, 학교 인터넷에서 막혔을 수 있어요.");
            if (code >= 500) throw new ToolboxException("AI 회사 서버가 지금 바빠요. 잠시 뒤 다시 확인해 주세요.");
            throw new ToolboxException("확인하지 못했어요. (오류 번호 " + code + ")");
        }
    }
}
