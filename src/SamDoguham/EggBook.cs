using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace SamDoguham
{
    /// <summary>
    /// 알깨기(학급이 함께 키우는 알 도감)의 기록. 학급마다 파일 하나로 'Egg' 폴더에 저장한다.
    /// 화면(tools-html/egg)은 사진관과 같은 작은 서버(PhotoServer)가 127.0.0.1에서만 보여 준다.
    /// 학생 이름은 다루지 않는다. 저장되는 것은 학급 이름, 키운 동물, 칭찬·주의 횟수, 보상 목록뿐이다.
    /// </summary>
    public static class EggBook
    {
        private const int MaxBody = 256 * 1024;   // 한 학급 기록은 보통 몇 KB
        private const int MaxClasses = 300;       // 지운 학급의 표시까지 합친 수
        private static readonly Regex IdRule = new Regex("^[a-z0-9]{6,32}\\z");

        public static readonly string Root = Path.Combine(Store.Root, "Egg");
        private static readonly string ClassRoot = Path.Combine(Root, "classes");
        private static readonly string SettingsFile = Path.Combine(Root, "settings.json");

        /// <summary>모든 기록: {"classes":{"번호":{…}},"settings":{…} 또는 null}</summary>
        public static string ReadAll()
        {
            var items = new List<string>();
            if (Directory.Exists(ClassRoot))
                foreach (var file in Directory.GetFiles(ClassRoot, "*.json"))
                {
                    string id = Path.GetFileNameWithoutExtension(file);
                    if (!IdRule.IsMatch(id)) continue;
                    string raw = ReadGood(file, id);
                    if (raw != null) items.Add("\"" + id + "\":" + raw);
                }
            return "{\"classes\":{" + string.Join(",", items) + "},\"settings\":" + (ReadGood(SettingsFile, null) ?? "null") + "}";
        }

        /// <summary>저장한다. 잘 되면 null, 안 되면 까닭을 돌려준다.</summary>
        public static string Save(string kind, string id, byte[] body)
        {
            string file, inside = null;
            if (kind == "settings" && id == "main") file = SettingsFile;
            else if (kind == "classes" && id != null && IdRule.IsMatch(id)) { file = Path.Combine(ClassRoot, id + ".json"); inside = id; }
            else return "저장할 곳이 올바르지 않아요.";

            if (body.Length > MaxBody) return "기록이 너무 커요.";
            string raw = Encoding.UTF8.GetString(body);
            if (!IsGood(raw, inside)) return "기록 내용이 올바르지 않아요.";

            Directory.CreateDirectory(Path.GetDirectoryName(file));
            bool there = File.Exists(file);
            if (inside != null && !there && Directory.GetFiles(ClassRoot, "*.json").Length >= MaxClasses) return "학급이 너무 많아요.";

            // 임시 파일에 먼저 쓴 뒤 바꿔치기하고, 바로 전 기록은 .bak으로 남긴다
            string temp = file + ".tmp";
            File.WriteAllText(temp, raw, new UTF8Encoding(false));
            if (there) File.Replace(temp, file, file + ".bak"); else File.Move(temp, file);
            return null;
        }

        /// <summary>파일이 깨졌으면 바로 전 기록(.bak)을 읽는다.</summary>
        private static string ReadGood(string file, string id)
        {
            foreach (var path in new[] { file, file + ".bak" })
                try
                {
                    if (!File.Exists(path)) continue;
                    string raw = File.ReadAllText(path, Encoding.UTF8);
                    if (IsGood(raw, id)) return raw;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            return null;
        }

        private static bool IsGood(string raw, string id)
        {
            try
            {
                return Store.ParseLoose(raw) is Dictionary<string, object> d
                    && (id == null || (d.TryGetValue("id", out var v) && v as string == id));
            }
            catch (Exception) { return false; }
        }
    }
}
