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
    /// <summary>
    /// 확인증이 쓰는 전교생 명렬 읽기. 구글 시트(xlsx로 받음)와 엑셀·CSV 파일이 모두 이리로 온다.
    /// 읽을 수 있는 모양은 두 가지다.
    ///  ① 반 칸: "3학년 2반" 제목 아래에 번호·성명·(성별) 칸이 있고, 여러 반이 옆으로 나란히 있는 표
    ///  ② 줄 표: 학년·반·번호·이름 칸이 있는 표. 학년·반 칸이 없으면 표 위 제목, 시트 이름, 파일 이름에서 찾는다.
    /// 전출·면제·정원외 학생은 뺀다. 이 표는 성별 칸을 비우고 옆에 사유를 적어 두기도 한다.
    /// </summary>
    public static class RosterReader
    {
        public class Pupil { public int G, C, N; public string Name; public string Key => G + "-" + C + "-" + N; }

        public class Result
        {
            public List<Pupil> Pupils = new List<Pupil>();
            public int Gone;                                   // 뺀 학생 수
            public List<string> Notes = new List<string>();    // 표에 적힌 합계와 다른 반 등
        }

        private class Sheet { public string Name; public List<string[]> Rows; }

        private const long MaxPart = 60L * 1024 * 1024;
        private static readonly Regex Title = new Regex(@"([1-6])\s*학년\s*(\d{1,2})\s*반");
        private static readonly Regex NameHead = new Regex(@"^(학생)?(이름|성명)$"), NoHead = new Regex(@"^(번호|번|출석번호)$");
        private static readonly Regex Event = new Regex("재입학|편입|복학|전입|전출|면제|유예|정원\\s*외|자퇴|퇴학|제적|취학\\s*의무");
        private static readonly Regex Back = new Regex("^(재입학|편입|복학|전입)$");

        /// <summary>파일 여러 개를 읽어 하나로 합친다. 한 명도 찾지 못한 파일이 있으면 그 이름과 함께 예외.</summary>
        public static Result Read(IEnumerable<KeyValuePair<string, byte[]>> files)
        {
            var all = new Result();
            foreach (var f in files)
            {
                int before = all.Pupils.Count;
                foreach (var s in Open(f.Key, f.Value))
                    if (!Blocks(s, all)) Table(s, f.Key, all);
                if (all.Pupils.Count == before)
                    throw new ToolboxException($"'{f.Key}'에서 학생을 찾지 못했어요. 학년·반·번호·이름이 있는 표인지 확인해 주세요.");
            }
            foreach (var twice in all.Pupils.GroupBy(p => p.Key).Where(g => g.Select(p => p.Name).Distinct().Count() > 1))
                all.Notes.Add($"{twice.First().G}학년 {twice.First().C}반 {twice.First().N}번이 두 명이에요: {string.Join(", ", twice.Select(p => p.Name).Distinct())}");
            all.Pupils = all.Pupils.GroupBy(p => p.Key + "/" + p.Name).Select(g => g.First())
                .OrderBy(p => p.G).ThenBy(p => p.C).ThenBy(p => p.N).Take(5000).ToList();
            return all;
        }

        /// <summary>엑셀·CSV의 칸을 그대로 꺼낸다 (자주 쓰는 명단 만들기용. 누구인지는 화면이 명렬과 견줘 찾는다).</summary>
        public static List<string[][]> Cells(string file, byte[] data) =>
            Open(file, data).Take(20).Select(s => s.Rows.Take(3000).Select(r => r.Take(60).Select(c => c.Length > 60 ? c.Substring(0, 60) : c).ToArray()).ToArray()).ToList();

        // ── ① 반 칸 ───────────────────────────────────────────

        private static bool Blocks(Sheet s, Result all)
        {
            bool any = false;
            for (int r = 0; r < s.Rows.Count; r++)
            {
                var row = s.Rows[r];
                var titles = Enumerable.Range(0, row.Length)
                    .Select(c => new { c, m = Title.Match(row[c]) })
                    .Where(x => x.m.Success && x.m.Length >= row[x.c].Trim().Length - 6).ToList();
                // 제목이 하나뿐이고 아래가 '학년·반' 칸이 있는 줄 표면 ②에 맡긴다
                for (int i = 0; i < titles.Count; i++)
                {
                    int from = titles[i].c, to = i + 1 < titles.Count ? titles[i + 1].c : int.MaxValue;
                    // 제목 칸이 번호 칸보다 오른쪽에 있는 표(가운데 맞춤)도 있어서, 제목이 하나면 왼쪽 끝부터 찾는다
                    if (titles.Count == 1) from = 0;
                    any |= Block(s, r, from, to, int.Parse(titles[i].m.Groups[1].Value), int.Parse(titles[i].m.Groups[2].Value), all);
                }
            }
            return any;
        }

        private static bool Block(Sheet s, int titleRow, int from, int to, int grade, int cls, Result all)
        {
            string At(int r, int c) => c >= 0 && c < s.Rows[r].Length ? s.Rows[r][c].Trim() : "";
            int head = -1, no = -1, name = -1, sex = -1;
            for (int r = titleRow + 1; r <= titleRow + 4 && r < s.Rows.Count && head < 0; r++)
                for (int c = from; c < Math.Min(to, s.Rows[r].Length); c++)
                {
                    string v = Tight(At(r, c));
                    if (no < 0 && NoHead.IsMatch(v)) no = c;
                    else if (no >= 0 && name < 0 && NameHead.IsMatch(v)) { name = c; head = r; }
                    else if (name >= 0 && sex < 0 && v == "성별") sex = c;
                }
            if (head < 0) return false;
            // 한 표에 번호·성명이 두 번 나오면(1~15번, 16~30번) 두 번째 칸도 같은 반이다
            int again = Enumerable.Range(name + 1, Math.Max(0, Math.Min(to, s.Rows[head].Length) - name - 1)).FirstOrDefault(c => NoHead.IsMatch(Tight(At(head, c))));
            bool found = false;
            foreach (int shift in again > 0 ? new[] { 0, again - no } : new[] { 0 })
            {
                int n0 = no + shift, n1 = name + shift, n2 = sex < 0 ? -1 : sex + shift;
                int end = again > 0 && shift == 0 ? again : Math.Min(to, n1 + 8);
                int here = 0, total = -1;
                for (int r = head + 1; r < s.Rows.Count; r++)
                {
                    if (Enumerable.Range(from, Math.Max(0, Math.Min(end, s.Rows[r].Length) - from)).Any(c => Title.IsMatch(At(r, c)))) break;
                    string nm = At(r, n1);
                    if (!TryNo(At(r, n0), out int number) || nm.Length == 0)
                    {
                        if (Regex.IsMatch(Tight(nm), "^(합|합계|계|총계)$"))
                            for (int c = n1 + 1; c < end && total < 0; c++) if (int.TryParse(At(r, c), out int t)) total = t;
                        continue;
                    }
                    string note = string.Join(" ", Enumerable.Range(n1 + 1, Math.Max(0, end - n1 - 1)).Where(c => c != n2).Select(c => At(r, c)));
                    if (Left(note, n2 >= 0 && At(r, n2).Length == 0)) { all.Gone++; found = true; continue; }
                    all.Pupils.Add(new Pupil { G = grade, C = cls, N = number, Name = CleanName(nm) });
                    here++; found = true;
                }
                if (again <= 0 && total >= 0 && total != here) all.Notes.Add($"{grade}학년 {cls}반은 {here}명을 읽었는데 표에는 {total}명이라고 적혀 있어요.");
            }
            return found;
        }

        // ── ② 줄 표 ───────────────────────────────────────────

        private static void Table(Sheet s, string file, Result all)
        {
            int head = s.Rows.FindIndex(r => r.Any(c => NameHead.IsMatch(Tight(c))));
            if (head < 0) return;
            var h = s.Rows[head].Select(Tight).ToArray();
            int name = Array.FindIndex(h, c => NameHead.IsMatch(c)), no = Array.FindIndex(h, c => NoHead.IsMatch(c)),
                g = Array.FindIndex(h, c => c == "학년"), k = Array.FindIndex(h, c => Regex.IsMatch(c, "^(반|학급|학반)$")),
                id = Array.FindIndex(h, c => c == "학번"), gk = Array.FindIndex(h, c => Regex.IsMatch(c, "^학년[·/ ]?반$")),
                state = Array.FindIndex(h, c => Regex.IsMatch(c, "학적|비고|변동|상태"));

            // 표에 학년·반 칸이 없을 때 쓸 값: 표 위 제목 → 시트 이름 → 파일 이름
            int grade0 = 0, class0 = 0;
            foreach (string text in s.Rows.Take(head).Select(r => string.Join(" ", r)).Concat(new[] { s.Name, Path.GetFileNameWithoutExtension(file) }))
            {
                var m = Title.Match(text);
                if (!m.Success) m = Regex.Match(text, @"(?<!\d)([1-6])\s*[-_.]\s*(\d{1,2})(?!\d)");
                if (m.Success && class0 == 0) { grade0 = int.Parse(m.Groups[1].Value); class0 = int.Parse(m.Groups[2].Value); }
                var only = Regex.Match(text, @"([1-6])\s*학년");
                if (only.Success && grade0 == 0) grade0 = int.Parse(only.Groups[1].Value);
                var just = Regex.Match(text, @"(?<!\d)(\d{1,2})\s*반");
                if (just.Success && class0 == 0) class0 = int.Parse(just.Groups[1].Value);
            }

            // 번호·성명이 옆에 한 번 더 있는 표(1~15번, 16~30번)는 두 번째 칸도 읽는다
            var again = Enumerable.Range(name + 1, h.Length - name - 1).Where(c => NameHead.IsMatch(h[c])).ToList();
            void Next() { name = again[0]; again.RemoveAt(0); no = Array.FindLastIndex(h, name, c => NoHead.IsMatch(c)); state = Array.FindIndex(h, name, c => Regex.IsMatch(c, "학적|비고|변동|상태")); id = -1; }
            if (again.Count > 0 && state > again[0]) state = -1;
            while (true) { ReadRows(); if (again.Count == 0 || no < 0) break; Next(); }

            void ReadRows()
            {
                int lastG = 0, lastC = 0;   // 합친 칸은 첫 줄에만 값이 있다
                foreach (var row in s.Rows.Skip(head + 1))
                {
                    string At(int c) => c >= 0 && c < row.Length ? row[c].Trim() : "";
                    string nm = At(name);
                    if (nm.Length == 0 || NameHead.IsMatch(Tight(nm)) || Regex.IsMatch(Tight(nm), "^(합|합계|계|총계|남|여)$")) continue;
                    int G = Num(At(g)), C = Num(At(k)), N = 0;
                    var both = Regex.Match(At(gk), @"([1-6])\D+(\d{1,2})");
                    if (both.Success) { G = int.Parse(both.Groups[1].Value); C = int.Parse(both.Groups[2].Value); }
                    TryNo(At(no), out N);
                    var full = Regex.Match(At(id), @"^([1-6])(\d{1,2})(\d{2})$");   // 학번 2314, 20314
                    if (full.Success)
                    {
                        if (G == 0) G = int.Parse(full.Groups[1].Value);
                        if (C == 0) C = int.Parse(full.Groups[2].Value);
                        if (N == 0) N = int.Parse(full.Groups[3].Value);
                    }
                    if (G == 0) G = g >= 0 && lastG > 0 ? lastG : grade0;
                    if (C == 0) C = k >= 0 && lastC > 0 ? lastC : class0;
                    if (G < 1 || G > 6 || C < 1 || C > 40 || N < 1) continue;
                    lastG = G; lastC = C;
                    if (Left(At(state), false)) { all.Gone++; continue; }
                    all.Pupils.Add(new Pupil { G = G, C = C, N = N, Name = CleanName(nm) });
                }
            }
        }

        // ── 작은 도구 ─────────────────────────────────────────

        /// <summary>학교를 떠난 학생인지. 여러 번 적혀 있으면 마지막 것을 본다 (전입했다가 정원외 등).</summary>
        private static bool Left(string note, bool sexBlank)
        {
            var events = Event.Matches(note ?? "");
            if (events.Count > 0) return !Back.IsMatch(Regex.Replace(events[events.Count - 1].Value, @"\s", "")) || sexBlank;
            return sexBlank && !string.IsNullOrWhiteSpace(note);
        }

        private static string Tight(string v) => Regex.Replace(v ?? "", @"\s+", "");
        private static int Num(string v) => int.TryParse(Regex.Match(v ?? "", @"\d{1,2}").Value, out int n) ? n : 0;
        private static bool TryNo(string v, out int n) => int.TryParse(Regex.Match(v ?? "", @"^(\d{1,2})\s*번?$").Groups[1].Value, out n) && n > 0;
        private static string CleanName(string v) { v = Regex.Replace(v, @"\s+", " ").Trim(); if (Regex.IsMatch(v, "^[가-힣] [가-힣]( [가-힣])?$")) v = v.Replace(" ", ""); return v.Length > 30 ? v.Substring(0, 30) : v; }

        // ── 파일 열기 ─────────────────────────────────────────

        private static List<Sheet> Open(string file, byte[] data)
        {
            if (data.Length > 3 && data[0] == 'P' && data[1] == 'K')
                try { return Xlsx(data); }
                catch (Exception e) when (!(e is ToolboxException)) { throw new ToolboxException($"'{file}'을(를) 읽지 못했어요. 엑셀에서 열어 '다른 이름으로 저장 → Excel 통합 문서(.xlsx)'로 저장한 다음 넣어 주세요."); }
            if (data.Length > 3 && data[0] == 0xD0 && data[1] == 0xCF)
                throw new ToolboxException($"'{file}'은(는) 옛날 엑셀 파일(.xls)이거나 암호가 걸린 파일이에요. 엑셀에서 열어 '다른 이름으로 저장 → Excel 통합 문서(.xlsx)'로 저장한 다음 넣어 주세요.");
            if (Regex.IsMatch(file, @"\.(csv|tsv|txt)$", RegexOptions.IgnoreCase))
                return new List<Sheet> { new Sheet { Name = "", Rows = Csv(Text(data)) } };
            throw new ToolboxException($"'{file}'은(는) 읽을 수 없는 파일이에요. 엑셀 파일(.xlsx)이나 CSV 파일을 넣어 주세요.");
        }

        private static string Text(byte[] data)
        {
            try { return new UTF8Encoding(false, true).GetString(data).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException) { return Encoding.GetEncoding(949).GetString(data); }   // 엑셀이 만든 CSV
        }

        private static List<string[]> Csv(string text)
        {
            char cut = text.IndexOf('\t') >= 0 ? '\t' : ',';
            var rows = new List<string[]>(); var row = new List<string>(); var cell = new StringBuilder(); bool quoted = false;
            void EndCell() { row.Add(cell.ToString()); cell.Clear(); }
            void EndRow() { EndCell(); rows.Add(row.ToArray()); row.Clear(); }
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (quoted) { if (ch != '"') cell.Append(ch); else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else quoted = false; }
                else if (ch == '"' && cell.Length == 0) quoted = true;
                else if (ch == cut) EndCell();
                else if (ch == '\n') EndRow();
                else if (ch != '\r') cell.Append(ch);
            }
            if (cell.Length > 0 || row.Count > 0) EndRow();
            return rows;
        }

        private static List<Sheet> Xlsx(byte[] data)
        {
            using (var z = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
            {
                XDocument Doc(string name)
                {
                    var e = z.Entries.FirstOrDefault(x => x.FullName.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (e == null) return null;
                    if (e.Length > MaxPart) throw new ToolboxException("파일이 너무 커요. 명렬만 들어 있는 파일을 넣어 주세요.");
                    using (var s = e.Open()) return XDocument.Load(s);
                }
                string Words(XElement e) => string.Concat(e.Descendants().Where(x => x.Name.LocalName == "t" && x.Ancestors().All(a => a.Name.LocalName != "rPh")).Select(x => x.Value));
                var shared = Doc("xl/sharedStrings.xml")?.Root.Elements().Where(x => x.Name.LocalName == "si").Select(Words).ToList() ?? new List<string>();
                var links = Doc("xl/_rels/workbook.xml.rels").Root.Elements().ToDictionary(x => (string)x.Attribute("Id"), x => (string)x.Attribute("Target"));
                var result = new List<Sheet>();
                foreach (var tab in Doc("xl/workbook.xml").Descendants().Where(x => x.Name.LocalName == "sheet" && ((string)x.Attribute("state") ?? "visible") == "visible").Take(100))
                {
                    string rid = tab.Attributes().First(a => a.Name.LocalName == "id" && a.Name.NamespaceName.Length > 0).Value, target = links[rid];
                    var doc = Doc(target.StartsWith("/") ? target.Substring(1) : "xl/" + target);
                    if (doc == null) continue;
                    var rows = new List<string[]>();
                    foreach (var row in doc.Descendants().Where(x => x.Name.LocalName == "row").Take(20000))
                    {
                        var cells = new List<string>();
                        foreach (var c in row.Elements().Where(x => x.Name.LocalName == "c"))
                        {
                            string at = Regex.Match((string)c.Attribute("r") ?? "", "^[A-Z]+").Value, t = (string)c.Attribute("t"), v = c.Elements().FirstOrDefault(x => x.Name.LocalName == "v")?.Value ?? "";
                            int col = at.Length == 0 ? cells.Count : at.Aggregate(0, (a, ch) => a * 26 + ch - 'A' + 1) - 1;
                            if (col > 200) continue;
                            if (t == "s") v = int.TryParse(v, out int i) && i >= 0 && i < shared.Count ? shared[i] : "";
                            else if (t == "inlineStr") v = Words(c);
                            else if ((t == null || t == "n") && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) v = d.ToString("0.##########", CultureInfo.InvariantCulture);
                            while (cells.Count <= col) cells.Add("");
                            cells[col] = Regex.Replace(v, @"\s+", " ").Trim();
                        }
                        rows.Add(cells.ToArray());
                    }
                    result.Add(new Sheet { Name = (string)tab.Attribute("name") ?? "", Rows = rows });
                }
                return result;
            }
        }
    }
}
