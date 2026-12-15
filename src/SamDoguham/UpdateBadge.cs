using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SamDoguham
{
    /// <summary>업데이트할 개수를 알려 주는 빨간 동그라미. 마우스를 올리면 목록(도움말 풍선), 누르면 메뉴가 나온다.</summary>
    public class UpdateBadge : Control
    {
        public static readonly Color Red = Color.FromArgb(0xE5, 0x3E, 0x3E);
        private int _count;

        public UpdateBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Back;
            Cursor = Cursors.Hand;
            Size = new Size(LogicalToDeviceUnits(28), LogicalToDeviceUnits(28));
            Visible = false;
        }

        /// <summary>0이면 숨는다.</summary>
        public int Count
        {
            get => _count;
            set { _count = value; Visible = value > 0; AccessibleName = $"업데이트 {value}개"; Invalidate(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e) =>
            Draw(e.Graphics, new RectangleF(1, 1, Width - 3, Height - 3), Short(_count), 10.5f);

        public static string Short(int count) => count > 9 ? "9+" : count.ToString();

        /// <summary>빨간 동그라미와 숫자를 그린다 (타일 모서리, 작업 표시줄 아이콘에도 같이 쓴다).</summary>
        public static void Draw(Graphics g, RectangleF box, string text, float size)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Red)) g.FillEllipse(b, box);
            if (text.Length > 0) Theme.DrawText(g, text, Theme.Current, size, true, box, Color.White, StringAlignment.Center);
        }
    }

    /// <summary>작업 표시줄의 한결 아이콘 위에 빨간 숫자를 붙인다. 안 되는 윈도우에서는 조용히 넘어간다.</summary>
    public static class TaskbarBadge
    {
        [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ITaskbarList3
        {
            // 쓰지 않는 앞쪽 기능들도 순서대로 적어야 SetOverlayIcon 자리가 맞는다
            void HrInit();
            void AddTab(IntPtr hwnd);
            void DeleteTab(IntPtr hwnd);
            void ActivateTab(IntPtr hwnd);
            void SetActiveAlt(IntPtr hwnd);
            void MarkFullscreenWindow(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool on);
            void SetProgressValue(IntPtr hwnd, ulong done, ulong total);
            void SetProgressState(IntPtr hwnd, int state);
            void RegisterTab(IntPtr tab, IntPtr mdi);
            void UnregisterTab(IntPtr tab);
            void SetTabOrder(IntPtr tab, IntPtr before);
            void SetTabActive(IntPtr tab, IntPtr mdi, uint reserved);
            void ThumbBarAddButtons(IntPtr hwnd, uint count, IntPtr buttons);
            void ThumbBarUpdateButtons(IntPtr hwnd, uint count, IntPtr buttons);
            void ThumbBarSetImageList(IntPtr hwnd, IntPtr list);
            void SetOverlayIcon(IntPtr hwnd, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string description);
        }

        [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
        private class TaskbarList { }

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        public static void Show(Form form, int count)
        {
            IntPtr icon = IntPtr.Zero;
            try
            {
                if (!form.IsHandleCreated) return;
                var bar = (ITaskbarList3)new TaskbarList();
                bar.HrInit();
                if (count > 0)
                    using (var image = new Bitmap(32, 32))
                    {
                        using (var g = Graphics.FromImage(image))
                        {
                            g.TextRenderingHint = Theme.TextHint;
                            UpdateBadge.Draw(g, new RectangleF(0, 0, 31, 31), UpdateBadge.Short(count), 16f * 96 / g.DpiX);
                        }
                        icon = image.GetHicon();
                    }
                bar.SetOverlayIcon(form.Handle, icon, count > 0 ? $"업데이트 {count}개" : "");
                Marshal.ReleaseComObject(bar);
            }
            catch (Exception) { }
            finally
            {
                try { if (icon != IntPtr.Zero) DestroyIcon(icon); } catch (Exception) { }
            }
        }
    }
}
