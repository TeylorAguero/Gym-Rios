using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GymRios.UI.Components
{
    internal sealed class MorphLoaderButton : Button
    {
        readonly Timer timer = new Timer { Interval = 16 };
        readonly string icon;
        readonly bool primary;
        int fullWidth, angle;
        float progress;
        bool loading, wasEnabled, hover;
        Action pending;

        internal MorphLoaderButton(string caption, bool primary, string icon = null)
        {
            this.primary = primary;
            this.icon = icon;
            Text = caption;
            AccessibleName = caption;
            Font = new Font("Segoe UI", 9);
            BackColor = primary ? Color.FromArgb(185,28,28) : Color.White;
            ForeColor = primary ? Color.White : Color.FromArgb(20,20,20);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            int textWidth = caption.Length == 0 ? 0 : TextRenderer.MeasureText(caption, Font).Width;
            Width = Math.Max(36, textWidth + (icon == null ? 0 : caption.Length == 0 ? 18 : 24) + 18);
            Height = 36;
            timer.Tick += Tick;
        }

        internal static MorphLoaderButton ForAction(string text, bool primary)
        {
            string icon = null;
            string caption = text;
            if (text.StartsWith("+ ",StringComparison.Ordinal)) { icon = "plus"; caption = text.Substring(2); }
            else if (text == "×" || text == "‹" || text == "›")
            {
                icon = text == "×" ? "close" : text == "‹" ? "chevron-left" : "chevron-right";
                caption = "";
            }
            else if (text.StartsWith("Registrar ") || text == "Agregar socio") icon = "plus";
            else if (text == "Guardar precios") icon = "save";
            else if (text == "Editar precios") icon = "edit";
            else if (text == "Copiar mensaje") icon = "copy";
            var button = new MorphLoaderButton(caption,primary,icon);
            if (caption.Length == 0) button.AccessibleName = text == "×" ? "Cerrar" : text == "‹" ? "Año anterior" : "Año siguiente";
            return button;
        }

        public bool IsLoading
        {
            get { return loading; }
            set
            {
                if (value == loading) return;
                if (value)
                {
                    if (progress == 0) fullWidth = Math.Max(Width, Height);
                    wasEnabled = Enabled;
                    Enabled = false;
                }
                else
                {
                    pending = null;
                    Enabled = wasEnabled;
                }
                loading = value;
                timer.Start();
            }
        }

        internal void Run(Action action)
        {
            if (loading || !Enabled) return;
            pending = action;
            IsLoading = true;
        }

        void Tick(object sender, EventArgs e)
        {
            float goal = loading ? 1 : 0;
            progress += (goal - progress) * .25f;
            if (Math.Abs(goal - progress) < .025f) progress = goal;
            Width = (int)Math.Round(fullWidth + (Height - fullWidth) * progress);
            angle = (angle + 12) % 360;
            Invalidate();
            if (loading && progress == 1 && pending != null)
            {
                var action = pending;
                pending = null;
                try { if (Visible) action(); }
                finally { if (!IsDisposed) IsLoading = false; }
            }
            if (!loading && progress == 0) timer.Stop();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent == null ? Color.White : Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width-1, Height-1);
            var fill = hover && Enabled ? (primary ? Color.FromArgb(153,27,27) : Color.WhiteSmoke) : BackColor;
            using (var path = ModalDialogHost.Round(rect, 6 + (int)((Height/2-6)*progress)))
            using (var brush = new SolidBrush(fill))
            using (var border = new Pen(primary ? fill : Color.FromArgb(220,223,228)))
            { g.FillPath(brush,path); g.DrawPath(border,path); }

            float opacity = Math.Max(0,1-progress*1.8f);
            if (opacity > 0)
            {
                var ink = Color.FromArgb((int)(fill.R+(ForeColor.R-fill.R)*opacity), (int)(fill.G+(ForeColor.G-fill.G)*opacity), (int)(fill.B+(ForeColor.B-fill.B)*opacity));
                var textBounds = ClientRectangle;
                if (icon != null)
                {
                    Icons.Draw(g,icon,new Rectangle(Text.Length == 0 ? (Width-18)/2 : 9,(Height-18)/2,18,18),ink);
                    textBounds.X += 24;
                    textBounds.Width -= 24;
                }
                TextRenderer.DrawText(g,Text,Font,textBounds,ink,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            if (progress > .4f)
            {
                using (var pen = new Pen(primary ? Color.White : Color.FromArgb(185,28,28), 1.75f) { StartCap=LineCap.Round, EndCap=LineCap.Round })
                    g.DrawArc(pen,(Width-18)/2,(Height-18)/2,18,18,angle,270);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(rect,-4,-4),ForeColor,fill);
        }
        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

    internal class HostedDialog : Form
    {
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; }
        }
    }

    internal static class ModalDialogHost
    {
        internal static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = Math.Max(1, Math.Min(radius*2,Math.Min(r.Width,r.Height)));
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }

        internal static DialogResult Open(IWin32Window owner, Form dialog)
        {
            var host = owner is Control ? ((Control)owner).FindForm() : null;
            dialog.StartPosition = FormStartPosition.CenterParent;
            dialog.FormBorderStyle = FormBorderStyle.None;
            dialog.KeyPreview = true;
            KeyEventHandler escape = (s,e) => { if(e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; dialog.DialogResult = DialogResult.Cancel; } };
            EventHandler round = (s,e) => {
                using (var p = Round(dialog.ClientRectangle,16))
                {
                    var previous = dialog.Region;
                    dialog.Region = new Region(p);
                    if (previous != null) previous.Dispose();
                }
            };
            round(null,EventArgs.Empty);
            dialog.Resize += round;
            dialog.KeyDown += escape;
            try
            {
                if (host == null) return dialog.ShowDialog(owner);
                using(var overlay = new Form { FormBorderStyle=FormBorderStyle.None, StartPosition=FormStartPosition.Manual, ShowInTaskbar=false, Bounds=host.Bounds, BackColor=Color.Black, Opacity=110/255d })
                {
                    EventHandler sync = (s,e) => overlay.Bounds = host.Bounds;
                    host.LocationChanged += sync;
                    host.SizeChanged += sync;
                    try { overlay.Show(host); return dialog.ShowDialog(overlay); }
                    finally { host.LocationChanged -= sync; host.SizeChanged -= sync; }
                }
            }
            finally { dialog.Resize -= round; dialog.KeyDown -= escape; }
        }
    }

    internal enum ToastKind { Success, Error, Info, Warning }

    internal sealed class ToastNotification : Form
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

        ToastNotification(Form host, ToastKind kind, string title, string message)
        {
            anchor = host;
            while(anchor.Owner != null) anchor = anchor.Owner;
            this.title = title;
            this.message = message;
            accent = kind == ToastKind.Success ? Color.FromArgb(21,128,61) : kind == ToastKind.Warning ? Color.FromArgb(180,83,9) : kind == ToastKind.Error ? Color.FromArgb(185,28,28) : Color.FromArgb(20,20,20);
            icon = kind == ToastKind.Success ? "check" : kind == ToastKind.Warning ? "warning" : kind == ToastKind.Error ? "error" : "info";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.White;
            Size = new Size(336, Math.Max(74, 45 + TextRenderer.MeasureText(message,messageFont,new Size(250,0),TextFormatFlags.WordBreak).Height));
            Opacity = 0;
            AccessibleName = title + ". " + message;
            var close = new MorphLoaderButton("",false,"close") { AccessibleName="Cerrar notificación", Size=new Size(26,26), Location=new Point(Width-34,8) };
            close.Click += (s,e) => closing = true;
            Controls.Add(close);
            timer.Tick += Tick;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000; return p; } }

        internal static void Notify(Form host, ToastKind kind, string title, string message)
        {
            if (host == null || host.IsDisposed) return;
            var toast = new ToastNotification(host,kind,title,message);
            active.Add(toast);
            toast.Location = toast.Target();
            toast.Top += 18;
            toast.Show(host);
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
            closing |= life.ElapsedMilliseconds >= 3500;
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
            using(var pen = new Pen(Color.FromArgb(220,223,228))) g.DrawRectangle(pen,0,0,Width-1,Height-1);
            using(var brush = new SolidBrush(accent)) g.FillRectangle(brush,0,0,3,Height);
            Icons.Draw(g,icon,new Rectangle(14,15,18,18),accent);
            TextRenderer.DrawText(g,title,titleFont,new Rectangle(40,9,Width-82,22),Color.FromArgb(20,20,20),TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g,message,messageFont,new Rectangle(40,33,Width-62,Height-37),Color.FromArgb(75,85,99),TextFormatFlags.WordBreak);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { active.Remove(this); timer.Dispose(); titleFont.Dispose(); messageFont.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
