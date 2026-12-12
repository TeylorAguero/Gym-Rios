using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views.Components
{
    public sealed class MinimalToolTip : ToolTip
    {
        readonly Font textFont = new Font("Segoe UI", 8.5f);
        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        [DllImport("user32.dll")] static extern IntPtr WindowFromDC(IntPtr dc);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x, int y, int right, int bottom, int width, int height);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr region);

        public MinimalToolTip()
        {
            OwnerDraw = true;
            ShowAlways = true;
            Popup += (s, e) => {
                string message = GetToolTip(e.AssociatedControl);
                Size size = TextRenderer.MeasureText(message, textFont, Size.Empty, Flags);
                e.ToolTipSize = new Size(size.Width + 20, size.Height + 12);
            };
            Draw += (s, e) => {
                var dc = e.Graphics.GetHdc();
                IntPtr window;
                try { window = WindowFromDC(dc); }
                finally { e.Graphics.ReleaseHdc(dc); }
                if (window != IntPtr.Zero)
                {
                    var region = CreateRoundRectRgn(0, 0, e.Bounds.Width + 1, e.Bounds.Height + 1, 12, 12);
                    if (region != IntPtr.Zero && SetWindowRgn(window, region, false) == 0) DeleteObject(region);
                }
                e.Graphics.Clear(Color.FromArgb(20,20,20));
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, textFont, Rectangle.Inflate(e.Bounds, -10, -6), Color.White, Flags | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            };
        }

        public void ShowAt(Control control, string message, Point position)
        {
            Hide(control);
            SetToolTip(control, message);
            if (!String.IsNullOrEmpty(message)) Show(message, control, position, AutoPopDelay);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) textFont.Dispose();
            base.Dispose(disposing);
        }
    }
}
