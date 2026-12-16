using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SamDoguham
{
    /// <summary>메모 하나</summary>
    public class Memo
    {
        public string Text { get; set; } = "";
        public string At { get; set; } = "";     // 적은 시각 "2026-12-16 15:34"
        public bool Done { get; set; }

        private const string Shape = "yyyy-MM-dd HH:mm";
        public static string Stamp(DateTime t) => t.ToString(Shape, CultureInfo.InvariantCulture);

        /// <summary>"오늘 오후 3:34", "어제 오후 3:34", "12월 3일 오후 3:34"</summary>
        public string When(DateTime now)
        {
            if (!DateTime.TryParseExact(At, Shape, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return "";
            int days = (now.Date - t.Date).Days;
            string half = t.Hour < 12 ? "오전" : "오후", clock = $"{half} {(t.Hour + 11) % 12 + 1}:{t.Minute:00}";
            string day = days == 0 ? "오늘" : days == 1 ? "어제" : t.Year == now.Year ? $"{t.Month}월 {t.Day}일" : $"{t.Year}년 {t.Month}월 {t.Day}일";
            return day + " " + clock;
        }
    }

    /// <summary>메모와 메모 창의 모습. 내 컴퓨터의 memos.json에만 저장된다.</summary>
    public class MemoBook
    {
        public List<Memo> Memos { get; set; } = new List<Memo>();   // 새 메모가 앞
        public string Draft { get; set; } = "";                     // 아직 엔터를 안 친 글
        public bool Open { get; set; }                              // 다음에 켤 때 메모 창도 띄울지
        public bool OnTop { get; set; } = true;
        public int Clear { get; set; } = 100;                       // 진하기(%)
        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }                                  // 0이면 처음 (오른쪽 위에 기본 크기로)
        public int H { get; set; }
        public bool Folded { get; set; }                            // 막대 모양으로 접어 두었는지

        public const int MinClear = 30;
        public static readonly string FilePath = Path.Combine(Store.Root, "memos.json");

        /// <summary>읽는다. 깨져 있으면 원래 파일을 옆에 남겨 두고 빈 메모장으로 연다.</summary>
        public static MemoBook Load()
        {
            if (!File.Exists(FilePath)) return new MemoBook();
            try
            {
                var b = Store.Parse<MemoBook>(File.ReadAllText(FilePath, Encoding.UTF8)) ?? new MemoBook();
                b.Memos = (b.Memos ?? new List<Memo>()).Where(m => !string.IsNullOrWhiteSpace(m?.Text)).ToList();
                b.Draft = b.Draft ?? "";
                b.Clear = Math.Max(MinClear, Math.Min(100, b.Clear));
                return b;
            }
            catch (Exception)
            {
                try { File.Copy(FilePath, FilePath + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); } catch (Exception) { }
                return new MemoBook();
            }
        }

        public bool Save()
        {
            try { Store.WriteJson(FilePath, this); return true; }
            catch (Exception) { return false; }
        }

        /// <summary>화면에 보일 순서: 할 일 먼저, 다 한 것은 아래로</summary>
        public IEnumerable<Memo> InOrder() => Memos.Where(m => !m.Done).Concat(Memos.Where(m => m.Done));
    }
}
