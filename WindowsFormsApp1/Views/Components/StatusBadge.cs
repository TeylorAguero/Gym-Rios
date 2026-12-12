using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views.Components
{
    public enum BadgeVariant { Neutral, Success, Warning, Danger }

    public sealed class StatusBadge : Control
    {
        BadgeVariant kind;
        public BadgeVariant Variant { get { return kind; } set { kind = value; Invalidate(); } }

        public StatusBadge()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = new Size(72, 24);
            TabStop = false;
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); BadgeRenderer.DrawBadge(e.Graphics, ClientRectangle, Text, Font, kind); }

    }

    public static class BadgeRenderer
    {
        public static void DrawBadge(Graphics g, Rectangle bounds, string text, BadgeVariant variant)
        {
            DrawBadge(g, bounds, text, SystemFonts.MessageBoxFont, variant);
        }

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

        internal static void DrawBadge(Graphics g, Rectangle r, string text, Font font, BadgeVariant kind)
        {
            if (r.Width < 2 || r.Height < 2 || String.IsNullOrEmpty(text)) return;
            Color bg = Color.FromArgb(243,244,246), fg = Color.FromArgb(55,65,81);
            switch (kind)
            {
                case BadgeVariant.Success: bg = Color.FromArgb(220,252,231); fg = Color.FromArgb(21,128,61); break;
                case BadgeVariant.Warning: bg = Color.FromArgb(254,243,199); fg = Color.FromArgb(180,83,9); break;
                case BadgeVariant.Danger: bg = Color.FromArgb(254,226,226); fg = Color.FromArgb(185,28,28); break;
            }
            var prior = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Rounded(r, r.Height / 2))
            using (var brush = new SolidBrush(bg)) g.FillPath(brush, shape);
            TextRenderer.DrawText(g, text, font, r, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            g.Restore(prior);
        }
    }
}
