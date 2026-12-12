using System.Drawing;
using System.Drawing.Drawing2D;

namespace WindowsFormsApp1.Views.Components
{
    public static class MinimalIcons
    {
        public static readonly Color KpiColor = Color.FromArgb(107, 114, 128);

        public static Bitmap Create(string key, int size, Color color)
        {
            var bitmap = new Bitmap(size, size);
            using (var graphics = Graphics.FromImage(bitmap))
                Draw(graphics, key, new Rectangle(0, 0, size, size), color);
            return bitmap;
        }

        static void Line(GraphicsPath path, params Point[] points)
        {
            path.StartFigure();
            path.AddLines(points);
        }

        static Point P(int x, int y) { return new Point(x, y); }

        public static void Draw(Graphics graphics, string key, Rectangle bounds, Color color)
        {
            int side = System.Math.Min(bounds.Width, bounds.Height);
            if (side <= 0) return;
            using (var path = new GraphicsPath())
            using (var pen = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                switch (key)
                {
                    case "home":
                        Line(path, P(2,10), P(10,3), P(18,10));
                        Line(path, P(4,9), P(4,17), P(8,17), P(8,12), P(12,12), P(12,17), P(16,17), P(16,9));
                        break;
                    case "users":
                        path.AddEllipse(4,3,6,6);
                        path.StartFigure(); path.AddBezier(2,17,2,10,12,10,12,17);
                        path.StartFigure(); path.AddArc(10,3,5,6,-70,140);
                        path.StartFigure(); path.AddBezier(14,11,17,12,18,13,18,16);
                        break;
                    case "card":
                        path.AddRectangle(new Rectangle(2,4,16,12));
                        Line(path, P(2,8), P(18,8)); break;
                    case "calendar":
                        path.AddRectangle(new Rectangle(3,5,14,12));
                        Line(path, P(6,3), P(6,7)); Line(path, P(14,3), P(14,7));
                        Line(path, P(3,9), P(17,9)); break;
                    case "wallet":
                        Line(path, P(16,6), P(15,3), P(3,6), P(3,16), P(17,16), P(17,6), P(3,6));
                        Line(path, P(17,9), P(13,9), P(13,13), P(17,13)); break;
                    case "bag":
                        Line(path, P(4,7), P(16,7), P(17,17), P(3,17), P(4,7));
                        path.StartFigure(); path.AddArc(7,2,6,9,180,180); break;
                    case "search":
                        path.AddEllipse(3,3,10,10);
                        Line(path, P(12,12), P(17,17)); break;
                    case "chevron-right": Line(path, P(8,4), P(14,10), P(8,16)); break;
                    case "chevron-left": Line(path, P(12,4), P(6,10), P(12,16)); break;
                    case "plus": Line(path, P(4,10), P(16,10)); Line(path, P(10,4), P(10,16)); break;
                    case "close": case "error": case "x": Line(path, P(5,5), P(15,15)); Line(path, P(15,5), P(5,15)); break;
                    case "check": Line(path, P(3,10), P(8,15), P(17,5)); break;
                    case "info":
                        path.AddEllipse(2,2,16,16);
                        Line(path, P(10,10), P(10,14)); path.StartFigure(); path.AddLine(10f,6f,10f,6.2f); break;
                    case "warning": case "alert":
                        Line(path, P(10,2), P(18,17), P(2,17)); path.CloseFigure();
                        Line(path, P(10,7), P(10,11)); path.StartFigure(); path.AddLine(10f,14f,10f,14.2f); break;
                    case "clock":
                        path.AddEllipse(2,2,16,16); Line(path, P(10,5), P(10,10), P(14,12)); break;
                    case "pulse": Line(path, P(2,10), P(6,10), P(8,3), P(12,17), P(14,10), P(18,10)); break;
                    case "copy":
                        path.AddRectangle(new Rectangle(7,7,10,10));
                        Line(path, P(13,5), P(13,3), P(3,3), P(3,13), P(5,13)); break;
                    case "save":
                        Line(path, P(3,3), P(14,3), P(17,6), P(17,17), P(3,17)); path.CloseFigure();
                        Line(path, P(6,3), P(6,8), P(13,8), P(13,3));
                        Line(path, P(6,17), P(6,12), P(14,12), P(14,17)); break;
                    case "edit":
                        Line(path, P(3,17), P(4,12), P(13,3), P(17,7), P(8,16)); path.CloseFigure();
                        Line(path, P(11,5), P(15,9)); break;
                    case "bell":
                        path.AddBezier(3,14,7,11,3,4,10,3);
                        path.AddBezier(10,3,17,4,13,11,17,14); path.CloseFigure();
                        path.StartFigure(); path.AddArc(8,14,4,4,20,140); break;
                    default: return;
                }
                using (var transform = new Matrix(side / 20f, 0, 0, side / 20f,
                    bounds.X + (bounds.Width - side) / 2f, bounds.Y + (bounds.Height - side) / 2f))
                    path.Transform(transform);
                var state = graphics.Save();
                try { graphics.SmoothingMode = SmoothingMode.AntiAlias; graphics.DrawPath(pen, path); }
                finally { graphics.Restore(state); }
            }
        }
    }
}

