using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace SamDoguham
{
    /// <summary>
    /// 고를 수 있는 아이콘 세트 하나. 그림은 exe 안의 icons.zip에 "세트/도구id.ico", "세트/도구id.png"로 들어 있다.
    /// 고른 세트는 theme.json에 적고 ico 파일도 Icons 폴더에 꺼내 둔다 (글꼴과 같은 방식, 다른 도구도 읽음).
    /// 그림을 고치거나 더하려면 tools\icons.py를 고치고 tools\make_ico.py를 돌린다.
    /// </summary>
    public class IconSet
    {
        public const string Launcher = "sam";   // 샘 도구함 자신의 그림 이름

        public string Id, Name, Hint;

        public static readonly IconSet[] All =
        {
            new IconSet { Id = "object", Name = "실제 물건", Hint = "한눈에 알아보기 쉬워요" },
            new IconSet { Id = "friend", Name = "표정 있는 친구들", Hint = "귀엽고 부드러워요" }
        };
        public static IconSet Default => All[0];

        /// <summary>지금 쓰는 세트</summary>
        public static IconSet Current { get; private set; } = Default;

        /// <summary>세트를 바꾸면 알려 준다 (화면을 다시 그리도록).</summary>
        public static event Action Changed;

        public string Folder => Path.Combine(Store.Root, "Icons", Id);

        /// <summary>프로그램 시작 때 한 번 부른다. 모르는 이름이면 기본 세트.</summary>
        public static void Load(string id) => Current = All.FirstOrDefault(x => x.Id == id) ?? Default;

        /// <summary>이 세트로 바꾼다. 저장하지 못하면 원래대로 돌려놓고 오류를 낸다.</summary>
        public void Choose()
        {
            var before = Current;
            Current = this;
            try { AppFont.Chosen().Choose(); }   // theme.json에는 글꼴과 아이콘이 같이 들어간다
            catch (Exception) { Current = before; throw; }
            Changed?.Invoke();
        }

        // ── 그리기 ─────────────────────────────────────────────

        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>(); // "세트/id/크기" → 그림 (없는 그림은 null)

        /// <summary>도구 그림을 그린다. 이 도구의 그림이 없으면 false (새 도구는 글자 아이콘으로 나온다).</summary>
        public bool Draw(Graphics g, RectangleF box, string toolId, bool faded)
        {
            if (string.IsNullOrEmpty(toolId)) return false;
            int size = Math.Max(1, (int)Math.Round(box.Width));
            var image = Scaled(toolId, size);
            if (image == null) return false;
            var to = new Rectangle((int)Math.Round(box.X), (int)Math.Round(box.Y), size, size);
            if (!faded) { g.DrawImage(image, to, 0, 0, size, size, GraphicsUnit.Pixel); return true; }
            using (var look = new ImageAttributes())
            {
                look.SetColorMatrix(new ColorMatrix { Matrix33 = 0.4f });
                g.DrawImage(image, to, 0, 0, size, size, GraphicsUnit.Pixel, look);
            }
            return true;
        }

        private Bitmap Scaled(string toolId, int size)
        {
            string key = Id + "/" + toolId + "/" + size;
            if (Cache.TryGetValue(key, out var done)) return done;
            Bitmap result = null;
            try
            {
                byte[] data = Read(toolId + ".png");
                if (data != null)
                    using (var ms = new MemoryStream(data))
                    using (var full = new Bitmap(ms))
                    {
                        result = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
                        using (var g = Graphics.FromImage(result))
                        using (var edge = new ImageAttributes())
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            edge.SetWrapMode(WrapMode.TileFlipXY);   // 가장자리가 흐려지지 않게
                            g.DrawImage(full, new Rectangle(0, 0, size, size), 0, 0, full.Width, full.Height, GraphicsUnit.Pixel, edge);
                        }
                    }
            }
            catch (Exception) { result = null; }
            Cache[key] = result;
            return result;
        }

        /// <summary>창과 작업 표시줄에 쓸 아이콘. 못 읽으면 null.</summary>
        public Icon WindowIcon(string toolId = Launcher)
        {
            try
            {
                byte[] data = Read(toolId + ".ico");
                return data == null ? null : new Icon(new MemoryStream(data));
            }
            catch (Exception) { return null; }
        }

        // ── 꺼내 두기 ───────────────────────────────────────────

        private static ZipArchive OpenZip() =>
            new ZipArchive(typeof(IconSet).Assembly.GetManifestResourceStream("SamDoguham.icons.zip"), ZipArchiveMode.Read);

        private byte[] Read(string file)
        {
            using (var zip = OpenZip())
            {
                var entry = zip.GetEntry(Id + "/" + file);
                return entry == null ? null : Bytes(entry);
            }
        }

        private static byte[] Bytes(ZipArchiveEntry entry)
        {
            using (var s = entry.Open())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        /// <summary>이 세트의 ico 파일을 Icons 폴더에 꺼낸다. 이미 똑같은 파일이 있으면 그대로 둔다.</summary>
        public void Extract()
        {
            Directory.CreateDirectory(Folder);
            using (var zip = OpenZip())
                foreach (var entry in zip.Entries.Where(x => x.FullName.StartsWith(Id + "/") && x.Name.EndsWith(".ico")))
                {
                    string path = Path.Combine(Folder, entry.Name);
                    byte[] data = Bytes(entry);
                    if (File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(data)) continue;
                    File.WriteAllBytes(path + ".tmp", data);
                    if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
                    else File.Move(path + ".tmp", path);
                }
        }
    }
}
