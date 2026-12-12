using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views.Components
{
    public enum ToastType { Success, Error, Info, Warning }

    public sealed class ToastNotification : Form
    {
        static readonly List<ToastNotification> active = new List<ToastNotification>();
        readonly Timer timer = new Timer { Interval = 16 };
        readonly Stopwatch life = Stopwatch.StartNew();
        readonly Form anchor;
        readonly Color accent;
        readonly string icon, title, message;
        readonly Font titleFont = new Font("Segoe UI",10,FontStyle.Bold);
        readonly Font messageFont = new Font("Segoe UI",9);
        bool closing;

        ToastNotification(Form host, ToastType kind, string title, string message)
        {
            anchor = host;
            this.title = title;
            this.message = message;
            accent = kind == ToastType.Success ? Color.FromArgb(22,163,74) : kind == ToastType.Warning ? Color.FromArgb(217,119,6) : kind == ToastType.Error ? Color.FromArgb(185,28,28) : Color.FromArgb(17,24,39);
            icon = kind == ToastType.Success ? "check" : kind == ToastType.Warning ? "warning" : kind == ToastType.Error ? "error" : "info";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = ViewColors.Surface;
            Size = new Size(336, Math.Max(74, 45 + TextRenderer.MeasureText(message,messageFont,new Size(250,0),TextFormatFlags.WordBreak).Height));
            using (var path = ModalHost.Round(ClientRectangle,8)) Region = new Region(path);
            Opacity = 0;
            AccessibleName = title + ". " + message;
            var close = new MorphLoaderButton("",false,"close") { AccessibleName="Cerrar notificaciÃ³n", Size=new Size(26,26), Location=new Point(Width-34,8) };
            close.Click += (s,e) => closing = true;
            Controls.Add(close);
            timer.Tick += Tick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000; return p; } }

        public static void Show(Form owner, string title, string message, ToastType type)
        {
            if (owner == null || owner.IsDisposed) return;
            var toast = new ToastNotification(owner,type,title,message);
            active.Add(toast);
            toast.Location = toast.Target();
            toast.Top += 18;
            ((Form)toast).Show(owner);
            toast.timer.Start();
        }

        Point Target()
        {
            var b = Rectangle.Intersect(anchor.Bounds,Screen.FromControl(anchor).WorkingArea);
            int y = b.Bottom-16;
            for(int i=active.Count-1; i>=0; i--)
            {
                var toast = active[i];
                if(toast.anchor != anchor) continue;
                y -= toast.Height;
                if(toast == this) break;
                y -= 8;
            }
            return new Point(b.Right-Width-16,y);
        }
        void Tick(object sender,EventArgs e)
        {
            closing |= life.ElapsedMilliseconds >= 3200;
            Opacity = Math.Max(0,Math.Min(1,Opacity + (closing ? -.09 : .09)));
            if(closing && Opacity <= .01) { Close(); return; }
            var p = Target();
            if (closing) p.Y += 18;
            int delta = p.Y-Top;
            Location = new Point(p.X,Top + Math.Sign(delta)*(int)Math.Ceiling(Math.Abs(delta)*.25));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using(var brush = new SolidBrush(accent)) g.FillRectangle(brush,0,0,4,Height);
            using(var path = ModalHost.Round(new Rectangle(0,0,Width-1,Height-1),8))
            using(var pen = new Pen(Color.FromArgb(229,231,235))) g.DrawPath(pen,path);
            MinimalIcons.Draw(g,icon,new Rectangle(14,15,18,18),accent);
            TextRenderer.DrawText(g,title,titleFont,new Rectangle(40,9,Width-82,22),Color.FromArgb(17,24,39),TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,message,messageFont,new Rectangle(40,33,Width-62,Height-37),Color.FromArgb(75,85,99),TextFormatFlags.WordBreak);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { active.Remove(this); timer.Dispose(); titleFont.Dispose(); messageFont.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
