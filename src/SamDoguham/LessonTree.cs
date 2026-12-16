using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SamDoguham
{
    /// <summary>"내 수업 자료"에 보이는 한 단계 (폴더). 안에 하위 폴더와 파일이 들어 있다.</summary>
    public class LessonNode
    {
        public string Name;
        public string Path;
        public bool IsItem;     // 사용자가 직접 연결한 것 (오른쪽 클릭으로 뺄 수 있다)
        public bool Missing;    // 지금은 찾을 수 없음 (USB를 뺐거나 이름이 바뀜)
        public readonly List<LessonNode> Folders = new List<LessonNode>();
        public readonly List<string> Files = new List<string>();
    }

    /// <summary>
    /// 연결한 폴더·파일 여러 개를 실제 폴더 구조대로 한 나무로 묶는다.
    /// 예: …\1학년\6단원\3차시 와 …\3학년\1단원 을 연결하면  1학년 › 6단원 › 3차시,  3학년 › 1단원 으로 보인다.
    /// </summary>
    public static class LessonTree
    {
        private static readonly char Sep = System.IO.Path.DirectorySeparatorChar;
        private static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;

        private static string[] Split(string path) => path.TrimEnd(Sep).Split(Sep);
        private static string Join(IEnumerable<string> parts)
        {
            string s = string.Join(Sep.ToString(), parts);
            return s.EndsWith(":") ? s + Sep : s;   // "D:"는 "D:\"로
        }

        /// <summary>path가 folder이거나 그 안에 있는지</summary>
        public static bool Covers(string folder, string path)
        {
            var f = Split(folder);
            var p = Split(path);
            return p.Length >= f.Length && f.SequenceEqual(p.Take(f.Length), Same);
        }

        /// <summary>연결 목록에 넣는다. 이미 연결한 폴더 안의 것은 넣지 않고(false), 새 폴더가 품는 예전 것은 정리한다.</summary>
        public static bool Add(List<string> items, string path)
        {
            if (items.Any(x => Covers(x, path))) return false;
            items.RemoveAll(x => Covers(path, x));
            items.Add(path);
            return true;
        }

        /// <summary>목록에서 뺀다. 연결한 것이면 연결을 끊고, 연결한 폴더 안의 것이면 숨긴 목록에 적는다. 파일은 건드리지 않는다.</summary>
        public static void Remove(List<string> items, List<string> hidden, string path)
        {
            hidden.RemoveAll(h => Covers(path, h));
            if (items.RemoveAll(x => Covers(path, x)) == 0) hidden.Add(path);
        }

        /// <summary>뺐던 것을 다시 추가하면 보이게 한다. 그럴 것이 있었으면 true.</summary>
        public static bool Unhide(List<string> hidden, string path) => hidden.RemoveAll(h => Covers(path, h) || Covers(h, path)) > 0;

        /// <param name="items">연결한 폴더·파일</param>
        /// <param name="files">그 안에서 찾은 파일</param>
        /// <param name="missing">지금 찾을 수 없는 연결</param>
        /// <param name="showEmpty">보여 줄 파일이 없는 폴더도 보일지 (종류를 골라 볼 때는 숨긴다)</param>
        public static LessonNode Build(List<string> items, IEnumerable<string> files, ICollection<string> missing, bool showEmpty)
        {
            var root = new LessonNode();

            // 드라이브마다, 연결한 것들이 함께 들어 있는 가장 안쪽 폴더까지는 이름을 줄인다
            var common = new Dictionary<string, int>(Same);
            foreach (var drive in items.GroupBy(x => Split(x)[0], Same))
            {
                var parents = drive.Select(x => Split(x)).Select(x => x.Take(x.Length - 1).ToArray()).ToList();
                int n = parents.Min(x => x.Length);
                for (int i = 0; i < n; i++)
                    if (parents.Any(x => !Same.Equals(x[i], parents[0][i]))) { n = i; break; }
                common[drive.Key] = n;
            }

            LessonNode Folder(string[] parts, int count)
            {
                var node = root;
                for (int i = common.TryGetValue(parts[0], out int skip) ? skip : 0; i < count; i++)
                {
                    var next = node.Folders.FirstOrDefault(x => Same.Equals(x.Name, parts[i]));
                    if (next == null) node.Folders.Add(next = new LessonNode { Name = parts[i], Path = Join(parts.Take(i + 1)) });
                    node = next;
                }
                return node;
            }

            var seen = new HashSet<string>(Same);
            foreach (var f in files.Where(seen.Add))
            {
                var parts = Split(f);
                Folder(parts, parts.Length - 1).Files.Add(f);
            }
            foreach (var item in items)
            {
                bool lost = missing.Contains(item);
                if (seen.Contains(item)) continue;                                     // 직접 연결한 파일
                if (!lost && LessonFiles.KindOf(item) != null && File.Exists(item)) continue; // 다른 종류를 골라 볼 때 가려진 파일
                bool has = seen.Any(f => Covers(item, f));
                if (!has && !showEmpty) continue;
                var parts = Split(item);
                var node = Folder(parts, parts.Length);
                node.IsItem = true;
                node.Missing = lost;
            }
            Tidy(root);
            return root;
        }

        /// <summary>차례대로 놓고, 갈림길이 없는 바깥 단계는 "1학년 › 6단원"처럼 한 줄로 합친다. 연결한 폴더 안은 실제 단계 그대로 둔다.</summary>
        private static void Tidy(LessonNode node, bool inside = false)
        {
            node.Files.Sort(LessonFiles.Compare);
            node.Folders.Sort((a, b) => LessonFiles.Compare(a.Path, b.Path));
            for (int i = 0; i < node.Folders.Count; i++)
            {
                var f = node.Folders[i];
                while (!inside && !f.IsItem && f.Files.Count == 0 && f.Folders.Count == 1)
                {
                    var only = f.Folders[0];
                    only.Name = f.Name + " › " + only.Name;
                    f = node.Folders[i] = only;
                }
                Tidy(f, inside || f.IsItem);
            }
        }
    }
}
