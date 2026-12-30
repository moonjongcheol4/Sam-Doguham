using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace SamDoguham
{
    /// <summary>우리 반 학생 하나</summary>
    public class Student
    {
        public string Id { get; set; }              // 번호나 이름을 고쳐도 같은 학생인지 알아보는 표시
        public int No { get; set; }
        public string Name { get; set; } = "";
        public string[] Phones { get; set; } = { "", "", "" };   // 학생, 보호자1, 보호자2
        public string State { get; set; } = "";     // 비어 있으면 재학. 전출·면제·유예는 줄을 남겨 두되 도구에는 안 나온다
        public bool Here => string.IsNullOrEmpty(State);
        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, 8);
    }

    /// <summary>
    /// 우리 반 명렬. 담임 도구가 쓰는 명렬은 여기 하나뿐이다.
    /// 새 담임 도구를 만들 때도 명렬을 따로 받지 말고 Here()와 Changed를 쓴다.
    /// 안에 연락처가 있으므로 파일을 윈도우 암호로 잠근다 (KeyVault와 같은 방식).
    /// </summary>
    public class ClassBook
    {
        public class Saved
        {
            public string Name { get; set; } = "";
            public long Rev { get; set; }           // 고칠 때마다 바뀐다. 폰 명렬이 같은 것인지 견줄 때 쓴다
            public List<Student> Students { get; set; } = new List<Student>();
        }

        public static readonly string FilePath = Path.Combine(Store.Root, "class.dat");
        /// <summary>자리 바꾸기 같은 화면(html)이 읽는 번호와 이름. 연락처는 없다.</summary>
        public static readonly string PageFile = Path.Combine(Store.Root, "class.js");

        private Saved _data = new Saved();
        public event Action Changed;

        public string Name => _data.Name;
        public long Rev => _data.Rev;
        public IReadOnlyList<Student> All => _data.Students;
        public List<Student> Here() => _data.Students.Where(s => s.Here).ToList();
        public bool Any => _data.Students.Any(s => s.Here);

        public static ClassBook Load()
        {
            var b = new ClassBook();
            try
            {
                if (File.Exists(FilePath))
                {
                    string text = KeyVault.Unlock(File.ReadAllText(FilePath, Encoding.UTF8));
                    var d = text.Length > 0 ? Store.Parse<Saved>(text) : null;
                    if (d != null) b._data = Clean(d);
                    else File.Copy(FilePath, FilePath + ".backup", true);   // 다른 컴퓨터에서 온 파일 등. 지우지 않고 남겨 둔다
                }
            }
            catch (Exception) { }
            return b;
        }

        private static Saved Clean(Saved d)
        {
            d.Name = d.Name ?? "";
            d.Students = (d.Students ?? new List<Student>()).Where(s => s != null && !string.IsNullOrWhiteSpace(s.Name)).ToList();
            foreach (var s in d.Students)
            {
                s.Id = string.IsNullOrEmpty(s.Id) ? Student.NewId() : s.Id;
                s.State = s.State ?? "";
                s.Phones = Enumerable.Range(0, 3).Select(i => s.Phones != null && i < s.Phones.Length ? s.Phones[i] ?? "" : "").ToArray();
            }
            return d;
        }

        /// <summary>명렬을 바꾼다. 저장하지 못하면 예외가 난다.</summary>
        public void Set(string name, IEnumerable<Student> students)
        {
            var d = Clean(new Saved { Name = (name ?? "").Trim(), Rev = Math.Max(_data.Rev + 1, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), Students = students.OrderBy(s => s.No).ToList() });
            Directory.CreateDirectory(Store.Root);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, KeyVault.Lock(Store.ToJson(d)), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null); else File.Move(temp, FilePath);
            _data = d;
            WritePage();
            Changed?.Invoke();
        }

        /// <summary>
        /// 전교생 명단의 우리 반과 똑같이 맞춘다. 있던 학생은 연락처와 표시(Id)를 그대로 두고 번호만 고친다.
        /// 명단에 없는 학생은 지우지 않고 학적을 '전출'로 바꾼다 (돌아오거나 잘못 바뀌었을 때 되돌릴 수 있게).
        /// </summary>
        public void Match(string name, List<RosterReader.Pupil> room)
        {
            // 같은 반인지: 반 이름이 같거나, 지금 학생의 절반 이상이 그 반에 있을 때. 아니면(예시 명렬, 다른 반) 통째로 바꾼다
            int here = _data.Students.Count(s => s.Here), both = _data.Students.Count(s => s.Here && room.Any(p => p.Name == s.Name));
            bool sameClass = both > 0 && Regex.Replace(Name, @"\s", "") == Regex.Replace(name, @"\s", "") || here > 0 && both * 2 >= here;
            var rest = sameClass ? _data.Students.Select(s => new Student { Id = s.Id, No = s.No, Name = s.Name, Phones = s.Phones, State = s.State }).ToList() : new List<Student>();
            var list = new List<Student>();
            foreach (var p in room)
            {
                var old = rest.FirstOrDefault(s => s.Name == p.Name && s.No == p.N) ?? rest.FirstOrDefault(s => s.Name == p.Name);
                if (old != null) { rest.Remove(old); old.No = p.N; old.State = ""; list.Add(old); }
                else list.Add(new Student { Id = Student.NewId(), No = p.N, Name = p.Name });
            }
            foreach (var s in rest) { if (s.Here) s.State = "전출"; list.Add(s); }
            Set(name, list);
        }

        public void Clear()
        {
            foreach (var f in new[] { FilePath, FilePath + ".backup" }) if (File.Exists(f)) File.Delete(f);
            _data = new Saved();
            WritePage();
            Changed?.Invoke();
        }

        /// <summary>html 화면이 읽을 파일을 쓴다. 화면은 앞으로 나올 때마다 다시 읽는다.</summary>
        public void WritePage()
        {
            try
            {
                Directory.CreateDirectory(Store.Root);
                string text = "HGCLASS(" + (Any ? Store.ToJson(new { rev = Rev, cls = Name, stu = Here().Select(s => new object[] { s.No, s.Name, s.Id }) }) : "null") + ")";
                if (!File.Exists(PageFile) || File.ReadAllText(PageFile, Encoding.UTF8) != text) File.WriteAllText(PageFile, text, new UTF8Encoding(false));
            }
            catch (Exception) { }
        }

        /// <summary>출석 앱이 읽는 명렬 글 (common.js의 packF·encode와 같은 모양)</summary>
        public string PhoneText()
        {
            string json = Store.ToJson(new
            {
                v = 1, t = "F", c = Name.Length > 0 ? Name : "우리 반", u = 0, G = 3, k = Rev, r = new string[0],
                s = Here().Select(s => new object[] { s.No, s.Name, s.Phones[0], s.Phones[1], s.Phones[2], 0, 0 })
            });
            using (var m = new MemoryStream())
            {
                using (var z = new DeflateStream(m, CompressionLevel.Optimal, true)) { var b = Encoding.UTF8.GetBytes(json); z.Write(b, 0, b.Length); }
                return "ATT1z" + Convert.ToBase64String(m.ToArray()).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            }
        }

        // ── 붙여넣은 표 읽기 ────────────────────────────────────

        public static readonly string[] States = { "재학", "전출", "면제", "유예", "기타" };

        /// <summary>엑셀·한글 표에서 복사한 글을 읽는다. 학년·반 칸이 섞여 있어도 번호와 이름, 연락처를 찾는다.</summary>
        public static List<Student> Read(string text, out string className)
        {
            var rows = (text ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0)
                .Select(l => (l.Contains('\t') ? l.Split('\t') : l.Contains(',') ? l.Split(',') : Regex.Split(l.Trim(), @"\s+")).Select(x => x.Trim().Trim('"').Trim()).ToArray()).ToList();
            bool table = (text ?? "").IndexOfAny(new[] { '\t', ',' }) >= 0;
            var title = Regex.Match(text ?? "", @"(\d)\s*학년\s*(\d{1,2})\s*반");
            className = title.Success ? title.Groups[1].Value + "학년 " + title.Groups[2].Value + "반" : "";

            int head = rows.FindIndex(r => r.Any(IsName));
            int no = -1, name = -1, state = -1; var ph = new[] { -1, -1, -1 };
            if (head >= 0)
            {
                var r = rows[head];
                name = Array.FindIndex(r, IsName);
                no = Array.FindIndex(r, c => Regex.IsMatch(c, @"^(번호|번|출석\s*번호|학번)$"));
                ph[0] = Array.FindIndex(r, c => Regex.IsMatch(c, @"학생.*(연락|전화|휴대|폰|번호)|본인") && !Regex.IsMatch(c, "보호|학부모"));
                ph[1] = Array.FindIndex(r, c => Regex.IsMatch(c, @"(보호자|학부모|부모|모|부).*(1|연락|전화|휴대)"));
                ph[2] = Array.FindIndex(r, ph[1] + 1, c => ph[1] >= 0 && Regex.IsMatch(c, @"(보호자|학부모|부모|모|부).*(2|연락|전화|휴대)"));
                if (ph[0] < 0) ph[0] = Array.FindIndex(r, c => Regex.IsMatch(c, @"^(연락처|전화번호|휴대전화|휴대폰)$"));
                state = Array.FindIndex(r, c => Regex.IsMatch(c, "학적|비고|변동"));
                rows = rows.Skip(head + 1).Where(x => !x.Any(IsName)).ToList();
            }

            var list = new List<Student>(); var used = new HashSet<int>(); int next = 1;
            foreach (var c in rows)
            {
                string At(int i) => i >= 0 && i < c.Length ? c[i] : "";
                int k = name >= 0 && table ? (At(name).Length > 0 ? name : -1) : Array.FindIndex(c, x => x.Length > 0 && !Regex.IsMatch(x, @"^[\d\s.)번+-]+$"));
                string nm = k >= 0 ? c[k] : ""; int n = 0;
                if (k < 0)
                {
                    var only = c.Where(x => x.Length > 0).ToList();   // 번호만 적은 줄
                    if (only.Count != 1 || !int.TryParse(Regex.Match(only[0], @"^\d{1,3}").Value, out n)) continue;
                    nm = n + "번";
                }
                else
                {
                    var m = Regex.Match(nm, @"^(\d{1,3})\s*[.)번]?\s*(\D.*)$");
                    if (m.Success) { n = int.Parse(m.Groups[1].Value); nm = m.Groups[2].Value; }
                    else if (no >= 0 && table) int.TryParse(Regex.Match(At(no), @"\d+$").Value, out n);
                    else int.TryParse(Regex.Match(c.Take(k).LastOrDefault(x => x.Length > 0) ?? "", @"\d+").Value, out n);
                }
                if (n > 999) n %= 100;   // 학번(10307)이면 끝 두 자리
                if (n < 1) n = next;
                while (!used.Add(n)) n++;
                next = n + 1;
                var s = new Student { Id = Student.NewId(), No = n, Name = nm.Length > 20 ? nm.Substring(0, 20) : nm };
                if (head >= 0 && table) for (int i = 0; i < 3; i++) s.Phones[i] = Phone(At(ph[i]));
                else if (table) for (int i = 0; i < 3 && k >= 0; i++) s.Phones[i] = LikePhone(At(k + 1 + i));
                else { var p = c.Skip(k + 1).Select(LikePhone).Where(x => x.Length > 0).Take(3).ToArray(); p.CopyTo(s.Phones, 0); }
                s.State = States.Skip(1).FirstOrDefault(x => At(state).Contains(x)) ?? "";
                list.Add(s);
            }
            return list.Take(200).ToList();
        }

        private static bool IsName(string c) => Regex.IsMatch(c, @"^(학생\s*)?(이름|성명|성 명|이 름)$");

        private static string LikePhone(string v) { string d = Phone(v); return d.Length >= 9 ? d : ""; }

        /// <summary>엑셀에서 앞의 0이 사라진 번호와 +82 번호를 바로잡고 숫자만 남긴다.</summary>
        public static string Phone(string v)
        {
            v = (v ?? "").Trim();
            string d = Regex.Replace(v, @"\D", "");
            if (Regex.IsMatch(v, @"^\+\s*82")) d = "0" + d.Substring(2).TrimStart('0');
            if (d.Length > 0 && d[0] != '0' && (d.Length == 9 || d.Length == 10)) d = "0" + d;
            return d.Length > 15 ? d.Substring(0, 15) : d;
        }

        public static bool GoodPhone(string d) => d.Length == 0 || (d.StartsWith("01") ? Regex.IsMatch(d, @"^01[016789]\d{7,8}$") : Regex.IsMatch(d, @"^0\d{8,10}$"));

        public static string ShowPhone(string d) =>
            d.Length == 11 ? d.Substring(0, 3) + "-" + d.Substring(3, 4) + "-" + d.Substring(7) :
            d.Length == 10 && !d.StartsWith("02") ? d.Substring(0, 3) + "-" + d.Substring(3, 3) + "-" + d.Substring(6) : d;

        /// <summary>새로 읽은 명렬에서 예전부터 있던 학생을 찾아 같은 표시를 물려준다 (자리와 조건이 이어지게).</summary>
        public static void Match(List<Student> fresh, IEnumerable<Student> before)
        {
            var old = before.ToList();
            foreach (var pass in new Func<Student, Student, bool>[] { (a, b) => a.No == b.No && a.Name == b.Name, (a, b) => a.Name == b.Name && old.Count(x => x.Name == a.Name) == 1 })
                foreach (var s in fresh.Where(x => old.All(o => o.Id != x.Id) || !old.Any()))
                {
                    var o = old.FirstOrDefault(x => pass(s, x) && fresh.All(f => f.Id != x.Id));
                    if (o == null) continue;
                    s.Id = o.Id;
                    if (s.Here) s.State = o.State;   // 예전 엑셀을 다시 넣어도 전출·면제는 풀리지 않는다
                }
        }

        /// <summary>엑셀 파일(.xlsx)의 첫 시트를 탭으로 나눈 글로 바꾼다. 엑셀에서 열어 둔 파일도 읽는다.</summary>
        public static string ReadXlsx(string path)
        {
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var z = new ZipArchive(f, ZipArchiveMode.Read))
            {
                XDocument Doc(string name) { var e = z.Entries.FirstOrDefault(x => x.FullName.Equals(name, StringComparison.OrdinalIgnoreCase)); if (e == null) return null; using (var s = e.Open()) return XDocument.Load(s); }
                string Words(XElement e) => string.Concat(e.Descendants().Where(x => x.Name.LocalName == "t" && x.Ancestors().All(a => a.Name.LocalName != "rPh")).Select(x => x.Value));
                var shared = Doc("xl/sharedStrings.xml")?.Root.Elements().Where(x => x.Name.LocalName == "si").Select(Words).ToList() ?? new List<string>();
                var first = Doc("xl/workbook.xml").Descendants().First(x => x.Name.LocalName == "sheet" && (string)x.Attribute("state") != "hidden");
                string rid = first.Attributes().First(a => a.Name.LocalName == "id" && a.Name.NamespaceName.Length > 0).Value;
                string target = Doc("xl/_rels/workbook.xml.rels").Root.Elements().First(x => (string)x.Attribute("Id") == rid).Attribute("Target").Value;
                var sheet = Doc(target.StartsWith("/") ? target.Substring(1) : "xl/" + target);
                var text = new StringBuilder();
                foreach (var row in sheet.Descendants().Where(x => x.Name.LocalName == "row"))
                {
                    var cells = new List<string>();
                    foreach (var c in row.Elements().Where(x => x.Name.LocalName == "c"))
                    {
                        string r = Regex.Match((string)c.Attribute("r") ?? "", "^[A-Z]+").Value, t = (string)c.Attribute("t"), v = c.Elements().FirstOrDefault(x => x.Name.LocalName == "v")?.Value ?? "";
                        int col = r.Length == 0 ? cells.Count : r.Aggregate(0, (a, ch) => a * 26 + ch - 'A' + 1) - 1;
                        if (col > 100) continue;
                        if (t == "s") v = int.TryParse(v, out int i) && i < shared.Count ? shared[i] : "";
                        else if (t == "inlineStr") v = Words(c);
                        else if (t == null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) v = d.ToString("0.##########", CultureInfo.InvariantCulture);
                        while (cells.Count <= col) cells.Add("");
                        cells[col] = Regex.Replace(v, @"\s+", " ");
                    }
                    if (cells.Any(x => x.Trim().Length > 0)) text.Append(string.Join("\t", cells)).Append("\t\n");
                }
                return text.ToString();
            }
        }
    }
}
