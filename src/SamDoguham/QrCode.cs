using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace SamDoguham
{
    /// <summary>QR 만들기 (영어·숫자 글). 짧은 글은 오류 복원 M(버전 1~10), 명렬이 든 긴 글은 L(버전 1~40). 폰 출석 앱으로 보내는 QR에만 쓴다.</summary>
    public static class QrCode
    {
        // 블록마다 오류 복원 글자 수와 블록 수
        private static readonly int[] EccM = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 }, BlocksM = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };
        private static readonly int[] EccL = { 0, 7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30 };
        private static readonly int[] BlocksL = { 0, 1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25 };

        /// <summary>true가 검은 칸. 가장자리 여백은 들어 있지 않다.</summary>
        public static bool[,] Make(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            int Fit(int max, bool l) => Enumerable.Range(1, max).FirstOrDefault(v => DataWords(v, l) * 8 >= 4 + (v < 10 ? 8 : 16) + data.Length * 8);
            int ver = Fit(10, false); bool low = ver == 0;
            if (low) ver = Fit(40, true);
            if (ver == 0) throw new ArgumentException("QR에 넣기엔 글이 너무 깁니다.");
            int size = ver * 4 + 17;

            // 글 → 비트
            var bits = new List<bool>();
            void Put(int v, int n) { for (int i = n - 1; i >= 0; i--) bits.Add((v >> i & 1) == 1); }
            Put(4, 4); Put(data.Length, ver < 10 ? 8 : 16);
            foreach (byte b in data) Put(b, 8);
            int cap = DataWords(ver, low) * 8;
            Put(0, Math.Min(4, cap - bits.Count));
            Put(0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < cap; pad ^= 0xEC ^ 0x11) Put(pad, 8);
            var words = Enumerable.Range(0, bits.Count / 8).Select(i => (byte)Enumerable.Range(0, 8).Aggregate(0, (a, j) => a << 1 | (bits[i * 8 + j] ? 1 : 0))).ToArray();

            // 블록으로 나눠 오류 복원 글자를 붙이고 섞는다
            int nb = (low ? BlocksL : BlocksM)[ver], ecc = (low ? EccL : EccM)[ver], total = RawWords(ver), small = nb - total % nb, len = total / nb, at = 0;
            var gen = Divisor(ecc);
            var parts = new List<byte[]>(); var eccs = new List<byte[]>();
            for (int i = 0; i < nb; i++)
            {
                var part = words.Skip(at).Take(len - ecc + (i < small ? 0 : 1)).ToArray();
                at += part.Length; parts.Add(part); eccs.Add(Remainder(part, gen));
            }
            var all = new List<byte>();
            for (int i = 0; i <= len - ecc; i++) foreach (var p in parts) if (i < p.Length) all.Add(p[i]);
            for (int i = 0; i < ecc; i++) foreach (var e in eccs) all.Add(e[i]);

            // 무늬
            var m = new bool[size, size]; var fix = new bool[size, size];   // [y, x]
            void Set(int x, int y, bool on) { m[y, x] = on; fix[y, x] = true; }
            for (int i = 0; i < size; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
            foreach (var (cx, cy) in new[] { (3, 3), (size - 4, 3), (3, size - 4) })
                for (int dy = -4; dy <= 4; dy++) for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy, d = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    if (x >= 0 && x < size && y >= 0 && y < size) Set(x, y, d != 2 && d != 4);
                }
            var align = AlignAt(ver, size);
            for (int i = 0; i < align.Length; i++) for (int j = 0; j < align.Length; j++)
                if (!(i == 0 && j == 0 || i == 0 && j == align.Length - 1 || i == align.Length - 1 && j == 0))
                    for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) Set(align[i] + dx, align[j] + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            Format(0, low, size, Set);
            if (ver >= 7)
            {
                int rem = ver;
                for (int i = 0; i < 12; i++) rem = rem << 1 ^ (rem >> 11) * 0x1F25;
                int v = ver << 12 | rem;
                for (int i = 0; i < 18; i++) { bool on = (v >> i & 1) == 1; int a = size - 11 + i % 3, b = i / 3; Set(a, b, on); Set(b, a, on); }
            }

            // 글 채우기 (지그재그)
            int k = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int v = 0; v < size; v++) for (int j = 0; j < 2; j++)
                {
                    int x = right - j, y = (right + 1 & 2) == 0 ? size - 1 - v : v;
                    if (!fix[y, x] && k < all.Count * 8) { m[y, x] = (all[k >> 3] >> 7 - (k & 7) & 1) == 1; k++; }
                }
            }

            // 여덟 가지 가림 중 가장 읽기 쉬운 것
            bool[,] best = null; int least = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                var t = (bool[,])m.Clone();
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (!fix[y, x] && Masked(mask, x, y)) t[y, x] = !t[y, x];
                Format(mask, low, size, (x, y, on) => t[y, x] = on);
                int p = Penalty(t, size);
                if (p < least) { least = p; best = t; }
            }
            return best;
        }

        private static int RawWords(int v)
        {
            int r = (16 * v + 128) * v + 64;
            if (v >= 2) { int n = v / 7 + 2; r -= (25 * n - 10) * n - 55; if (v >= 7) r -= 36; }
            return r / 8;
        }
        private static int DataWords(int v, bool low) => RawWords(v) - (low ? EccL[v] * BlocksL[v] : EccM[v] * BlocksM[v]);

        private static int[] AlignAt(int v, int size)
        {
            if (v == 1) return new int[0];
            int n = v / 7 + 2, step = (v * 8 + n * 3 + 5) / (n * 4 - 4) * 2;
            var r = new int[n];
            r[0] = 6;
            for (int i = n - 1, pos = size - 7; i >= 1; i--, pos -= step) r[i] = pos;
            return r;
        }

        private static void Format(int mask, bool low, int size, Action<int, int, bool> set)
        {
            int data = (low ? 1 : 0) << 3 | mask, rem = data;   // 00 = 오류 복원 M, 01 = L
            for (int i = 0; i < 10; i++) rem = rem << 1 ^ (rem >> 9) * 0x537;
            int bits = (data << 10 | rem) ^ 0x5412;
            bool B(int i) => (bits >> i & 1) == 1;
            for (int i = 0; i <= 5; i++) set(8, i, B(i));
            set(8, 7, B(6)); set(8, 8, B(7)); set(7, 8, B(8));
            for (int i = 9; i < 15; i++) set(14 - i, 8, B(i));
            for (int i = 0; i < 8; i++) set(size - 1 - i, 8, B(i));
            for (int i = 8; i < 15; i++) set(8, size - 15 + i, B(i));
            set(8, size - 8, true);
        }

        private static bool Masked(int m, int x, int y)
        {
            switch (m)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
            }
        }

        private static int Penalty(bool[,] m, int size)
        {
            int p = 0, dark = 0;
            foreach (bool flip in new[] { false, true })
                for (int a = 0; a < size; a++)
                {
                    int run = 0; bool last = false; int seen = 0;
                    for (int b = 0; b < size; b++)
                    {
                        bool on = flip ? m[b, a] : m[a, b];
                        if (b > 0 && on == last) { run++; if (run == 5) p += 3; else if (run > 5) p++; } else { run = 1; last = on; }
                        seen = (seen << 1 | (on ? 1 : 0)) & 0x7FF;
                        if (b >= 10 && (seen == 0x5D0 || seen == 0x05D)) p += 40;
                        if (!flip && on) dark++;
                    }
                }
            for (int y = 0; y < size - 1; y++) for (int x = 0; x < size - 1; x++)
                if (m[y, x] == m[y, x + 1] && m[y, x] == m[y + 1, x] && m[y, x] == m[y + 1, x + 1]) p += 3;
            return p + Math.Abs(dark * 20 - size * size * 10) / (size * size) * 10;
        }

        private static byte Mul(byte a, byte b)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--) { z = z << 1 ^ (z >> 7) * 0x11D; z ^= (b >> i & 1) * a; }
            return (byte)z;
        }

        private static byte[] Divisor(int n)
        {
            var r = new byte[n]; r[n - 1] = 1; byte root = 1;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++) { r[j] = Mul(r[j], root); if (j + 1 < n) r[j] ^= r[j + 1]; }
                root = Mul(root, 2);
            }
            return r;
        }

        private static byte[] Remainder(byte[] data, byte[] div)
        {
            var r = new byte[div.Length];
            foreach (byte b in data)
            {
                byte f = (byte)(b ^ r[0]);
                Array.Copy(r, 1, r, 0, r.Length - 1); r[r.Length - 1] = 0;
                for (int i = 0; i < r.Length; i++) r[i] ^= Mul(div[i], f);
            }
            return r;
        }
    }
}
