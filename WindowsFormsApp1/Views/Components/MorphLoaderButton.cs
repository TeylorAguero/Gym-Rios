using System;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views.Components
{
    public sealed class MorphLoaderButton : Control, IButtonControl
    {
        readonly Timer timer = new Timer { Interval = 16 };
        readonly string icon;
        readonly bool primary;
        int fullWidth, angle;
        float progress;
        bool loading, wasEnabled, hover;
        int cornerRadius = 8;
        bool defaultButton;
        internal Color? HoverBackColor { get; set; }
        public int CornerRadius
        {
            get { return cornerRadius; }
            set { cornerRadius = Math.Max(0,value); Invalidate(); }
        }
        public DialogResult DialogResult { get; set; }
        public void NotifyDefault(bool value) { defaultButton = value; Invalidate(); }
        public void PerformClick() { if (CanSelect) OnClick(EventArgs.Empty); }
        protected override void OnClick(EventArgs e)
        {
            if (!Enabled) return;
            var form = FindForm();
            if (form != null && DialogResult != DialogResult.None) form.DialogResult = DialogResult;
            base.OnClick(e);
        }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space && !e.Handled) { PerformClick(); e.Handled = true; }
        }


        public MorphLoaderButton() : this("",true) { }

        public MorphLoaderButton(string caption, bool primary, string icon = null)
        {
            this.primary = primary;
            this.icon = icon;
            Text = caption;
            AccessibleRole = AccessibleRole.PushButton;
            TabStop = true;
            AccessibleName = caption;
            Font = new Font("Segoe UI", 9);
            BackColor = primary ? Color.FromArgb(185,28,28) : ViewColors.Secondary;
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
            else if (text == "Ã—" || text == "â€¹" || text == "â€º")
            {
                icon = text == "Ã—" ? "close" : text == "â€¹" ? "chevron-left" : "chevron-right";
                caption = "";
            }
            else if (text.StartsWith("Registrar ") || text == "Agregar socio") icon = "plus";
            else if (text == "Guardar precios") icon = "save";
            else if (text == "Editar precios") icon = "edit";
            else if (text == "Copiar mensaje") icon = "copy";
            var button = new MorphLoaderButton(caption,primary,icon);
            if (caption.Length == 0) button.AccessibleName = text == "Ã—" ? "Cerrar" : text == "â€¹" ? "AÃ±o anterior" : "AÃ±o siguiente";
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
                    Enabled = wasEnabled;
                }
                loading = value;
                timer.Start();
            }
        }

        internal async void Run(Action action)
        {
            if (loading || !Enabled) return;
            IsLoading = true;
            try
            {
                await Task.Delay(700);
                if (!IsDisposed && Visible && IsLoading) action();
            }
            finally { if (!IsDisposed) IsLoading = false; }
        }

        void Tick(object sender, EventArgs e)
        {
            float goal = loading ? 1 : 0;
            progress += (goal - progress) * .25f;
            if (Math.Abs(goal - progress) < .025f) progress = goal;
            Width = (int)Math.Round(fullWidth + (Height - fullWidth) * progress);
            angle = (angle + 12) % 360;
            Invalidate();
            if (!loading && progress == 0) timer.Stop();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent == null ? ViewColors.Surface : Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width-1, Height-1);
            var fill = hover && Enabled
                ? HoverBackColor ?? (primary ? Color.FromArgb(153,27,27) : ViewColors.Input)
                : BackColor;
            using (var path = ModalHost.Round(rect, CornerRadius + (int)((Height/2-CornerRadius)*progress)))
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
                    MinimalIcons.Draw(g,icon,new Rectangle(Text.Length == 0 ? (Width-18)/2 : 9,(Height-18)/2,18,18),ink);
                    textBounds.X += 24;
                    textBounds.Width -= 24;
                }
                TextRenderer.DrawText(g,Text,Font,textBounds,ink,TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            if (progress > .4f)
            {
                using (var pen = new Pen(primary ? Color.White : Color.FromArgb(185,28,28), 2.2f) { StartCap=LineCap.Round, EndCap=LineCap.Round })
                    g.DrawArc(pen,(Width-18)/2,(Height-18)/2,18,18,angle,270);
            }
            if ((Focused || defaultButton) && ShowFocusCues) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(rect,-4,-4),ForeColor,fill);
        }
        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
    }

}
