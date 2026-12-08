using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views.Components
{
    public enum SkeletonMode { TableRows, Card }

    public sealed class SkeletonLoader : Control
    {
        readonly Timer animation = new Timer { Interval = 20 };
        int offset;
        bool animate;
        SkeletonMode mode;
        public bool IsLoading { get { return animate; } set { animate = value; animation.Enabled = value && Visible; Invalidate(); } }
        public SkeletonMode Mode { get { return mode; } set { mode = value; Invalidate(); } }
        public SkeletonLoader()
        {
            DoubleBuffered = true;
            BackColor = ViewColors.Surface;
            SetStyle(ControlStyles.ResizeRedraw,true);
            animation.Tick += (s,e) => { offset = (offset + 5) % Math.Max(1,Width + 160); Invalidate(); };
            AccessibleName = "Cargando";
        }
        protected override void OnVisibleChanged(EventArgs e) { base.OnVisibleChanged(e); animation.Enabled = animate && Visible; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!IsLoading) return;
            bool cards = Mode == SkeletonMode.Card;
            Color gray = ViewColors.Secondary;
            using (var shine = new LinearGradientBrush(new Rectangle(offset-160,0,160,1),gray,gray,0f))
            using (var solid = new SolidBrush(gray))
            {
                shine.InterpolationColors = new ColorBlend { Colors = new[]{gray,ViewColors.Input,gray}, Positions = new[]{0f,.5f,1f} };
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                for (int y = 12; y < Height; y += cards ? 84 : 44)
                {
                    int columns = cards ? 4 : 5;
                    for (int i = 0; i < columns; i++)
                    {
                        int width = Width / columns - 16;
                        if (width < 2) continue;
                        var rect = new Rectangle(8+i*Width/columns,y,width,cards ? 62 : 15);
                        using (var path = BadgeRenderer.Rounded(rect,6))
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

        protected override void Dispose(bool disposing) { if (disposing) animation.Dispose(); base.Dispose(disposing); }
    }
}
