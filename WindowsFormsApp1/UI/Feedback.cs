using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GymRios.UI.Components
{
    public sealed class ModernToolTip : ToolTip
    {
        readonly Font textFont = new Font("Segoe UI", 8.5f);
        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        [DllImport("user32.dll")] static extern IntPtr WindowFromDC(IntPtr dc);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int x, int y, int right, int bottom, int width, int height);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr region);

        public ModernToolTip()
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
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, textFont, Rectangle.Inflate(e.Bounds, -10, -6), Color.White, Flags | TextFormatFlags.VerticalCenter);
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

    public enum BadgeKind { Neutral, Success, Warning, Danger }

    public sealed class StatusBadge : Control
    {
        BadgeKind kind;
        public BadgeKind Kind { get { return kind; } set { kind = value; Invalidate(); } }

        public StatusBadge()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = new Size(72, 24);
            TabStop = false;
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); DrawBadge(e.Graphics, ClientRectangle, Text, Font, kind); }

        internal static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            var path = new GraphicsPath();
            path.AddArc(r.X,r.Y,d,d,180,90);
            path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.X,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }

        internal static void DrawBadge(Graphics g, Rectangle r, string text, Font font, BadgeKind kind)
        {
            if (r.Width < 2 || r.Height < 2 || String.IsNullOrEmpty(text)) return;
            Color bg = Color.FromArgb(243,244,246), fg = Color.FromArgb(75,85,99);
            switch (kind)
            {
                case BadgeKind.Success: bg = Color.FromArgb(220,252,231); fg = Color.FromArgb(21,128,61); break;
                case BadgeKind.Warning: bg = Color.FromArgb(254,243,199); fg = Color.FromArgb(180,83,9); break;
                case BadgeKind.Danger: bg = Color.FromArgb(254,226,226); fg = Color.FromArgb(185,28,28); break;
            }
            var prior = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(r, r.Height / 2))
            using (var brush = new SolidBrush(bg)) g.FillPath(brush, shape);
            TextRenderer.DrawText(g, text, font, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            g.Restore(prior);
        }
    }

    public sealed class DataGridViewBadgeCell : DataGridViewTextBoxCell
    {
        protected override void Paint(Graphics graphics, Rectangle clipBounds, Rectangle cellBounds, int rowIndex, DataGridViewElementStates cellState, object value, object formattedValue, string errorText, DataGridViewCellStyle cellStyle, DataGridViewAdvancedBorderStyle advancedBorderStyle, DataGridViewPaintParts paintParts)
        {
            base.Paint(graphics, clipBounds, cellBounds, rowIndex, cellState, value, formattedValue, errorText, cellStyle, advancedBorderStyle, paintParts & ~DataGridViewPaintParts.ContentForeground);
            if ((paintParts & DataGridViewPaintParts.ContentForeground) == 0) return;
            string text = Convert.ToString(formattedValue);
            var kind = text == "Activa" ? BadgeKind.Success : text == "Vencida" ? BadgeKind.Danger : text == "Por vencer" || text.StartsWith("En ", StringComparison.OrdinalIgnoreCase) ? BadgeKind.Warning : BadgeKind.Neutral;
            int height = Math.Min(24,cellBounds.Height-4);
            int width = Math.Min(cellBounds.Width-6, TextRenderer.MeasureText(text,cellStyle.Font).Width+12);
            StatusBadge.DrawBadge(graphics, new Rectangle(cellBounds.X+3,cellBounds.Y+(cellBounds.Height-height)/2,width,height),text,cellStyle.Font,kind);
        }
    }

    public sealed class SkeletonLoader : Control
    {
        readonly Timer animation = new Timer { Interval = 16 };
        int offset;
        bool animate, cards;
        public bool IsAnimating { get { return animate; } set { animate = value; animation.Enabled = value && Visible; Invalidate(); } }
        public bool CardLayout { get { return cards; } set { cards = value; Invalidate(); } }
        public SkeletonLoader()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            SetStyle(ControlStyles.ResizeRedraw,true);
            animation.Tick += (s,e) => { offset = (offset + 5) % Math.Max(1,Width + 160); Invalidate(); };
            AccessibleName = "Cargando";
        }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); animation.Enabled = animate && Visible; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Color gray = Color.FromArgb(229,231,235);
            using (var shine = new LinearGradientBrush(new Rectangle(offset-160,0,160,1),gray,gray,0f))
            using (var solid = new SolidBrush(gray))
            {
                shine.InterpolationColors = new ColorBlend { Colors = new[]{gray,Color.FromArgb(243,244,246),gray}, Positions = new[]{0f,.5f,1f} };
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                for (int y = 12; y < Height; y += cards ? 84 : 44)
                {
                    int columns = cards ? 4 : 5;
                    for (int i = 0; i < columns; i++)
                    {
                        int width = Width / columns - 16;
                        if (width < 2) continue;
                        var rect = new Rectangle(8+i*Width/columns,y,width,cards ? 62 : 15);
                        using (var path = StatusBadge.Rounded(rect,6))
                        {
                            e.Graphics.FillPath(solid,path);
                            var prior = e.Graphics.Save();
                            e.Graphics.SetClip(new Rectangle(offset-160,0,160,Height),CombineMode.Intersect);
                            e.Graphics.FillPath(shine,path);
                            e.Graphics.Restore(prior);
                        }
                    }
                }
            }
        }

        internal static Action Debounce(Control lifetime, Action update, params DataGridView[] grids)
        {
            var covers = Array.ConvertAll(grids, grid => {
                var cover = new SkeletonLoader { Dock = DockStyle.Fill, Visible = false };
                grid.Controls.Add(cover);
                return cover;
            });
            var delay = new Timer { Interval = 150 };
            delay.Tick += (s,e) => {
                delay.Stop();
                try { update(); }
                finally { foreach (var cover in covers) { cover.IsAnimating = false; cover.Hide(); } }
            };
            lifetime.Disposed += (s,e) => delay.Dispose();
            return () => {
                foreach (var cover in covers) { cover.Show(); cover.BringToFront(); cover.IsAnimating = true; }
                delay.Stop();
                delay.Start();
            };
        }
        protected override void Dispose(bool disposing) { if (disposing) animation.Dispose(); base.Dispose(disposing); }
    }
}
