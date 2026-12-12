using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views.Components
{
    internal class HostedDialog : Form
    {
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ClassStyle |= 0x20000; return p; }
        }
    }

    public static class ModalHost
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

        public static DialogResult ShowModal(Form owner, Form modalForm)
        {
            var host = owner;
            modalForm.StartPosition = FormStartPosition.CenterParent;
            modalForm.FormBorderStyle = FormBorderStyle.None;
            modalForm.KeyPreview = true;
            KeyEventHandler escape = (s,e) => { if(e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; modalForm.DialogResult = DialogResult.Cancel; } };
            EventHandler round = (s,e) => {
                using (var p = Round(modalForm.ClientRectangle,14))
                {
                    var previous = modalForm.Region;
                    modalForm.Region = new Region(p);
                    if (previous != null) previous.Dispose();
                }
            };
            round(null,EventArgs.Empty);
            modalForm.Resize += round;
            modalForm.KeyDown += escape;
            try
            {
                if (host == null) return modalForm.ShowDialog(owner);
                using(var overlay = new Form { FormBorderStyle=FormBorderStyle.None, StartPosition=FormStartPosition.Manual, ShowInTaskbar=false, Bounds=host.Bounds, BackColor=Color.Black, Opacity=.45 })
                {
                    EventHandler sync = (s,e) => overlay.Bounds = host.Bounds;
                    host.LocationChanged += sync;
                    host.SizeChanged += sync;
                    try { overlay.Show(host); return modalForm.ShowDialog(overlay); }
                    finally { host.LocationChanged -= sync; host.SizeChanged -= sync; }
                }
            }
            finally { modalForm.Resize -= round; modalForm.KeyDown -= escape; }
        }
    }

}
