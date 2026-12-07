using GymRios.UI.Components;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowsFormsApp1
{
    public partial class Form1 : Form
    {
        readonly Demo data = new Demo();
        readonly Panel content = new Panel(), side = new Panel(), top = new Panel();
        readonly TextBox search = new TextBox();
        readonly Label crumb = new Label();
        readonly MinimalToolTip hints = new MinimalToolTip();
        readonly Timer searchDelay = new Timer { Interval = 250 };
        readonly Timer sectionDelay = new Timer { Interval = 350 };
        SkeletonLoader placeholder;
        BufferedView activeView;
        bool resettingSearch;
        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x02000000;
                return parameters;
            }
        }
        readonly Dictionary<string,Button> navigation = new Dictionary<string,Button>();
        readonly Color ink = Color.FromArgb(20,20,20), red = Color.FromArgb(185,28,28);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,string text);

        public Form1()
        {
            InitializeComponent();
            DoubleBuffered = true;
            searchDelay.Tick += (s,e) => {
                searchDelay.Stop();
                var target = activeView as ISearchableView;
                if (target != null) target.FiltrarPorTexto(search.Text.Trim());
            };
            sectionDelay.Tick += (s,e) => ClearPlaceholder();
            Disposed += (s,e) => { searchDelay.Dispose(); sectionDelay.Dispose(); };

            Text = "GymRios · Panel de gestión";
            var brandIcon=Icon.ExtractAssociatedIcon(typeof(Form1).Assembly.Location);
            if (brandIcon!=null)
            {
                Icon=brandIcon;
                Disposed+=(s,e)=>brandIcon.Dispose();
            }
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 10);
            MinimumSize = new Size(900,650);
            Size = new Size(1360,850);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            BackColor = Color.FromArgb(248,249,250);
            side.Dock = DockStyle.Left;
            side.Width = 218;
            side.BackColor = ink;
            top.Height = 58;
            top.Dock = DockStyle.Top;
            top.BackColor = Color.White;
            content.Dock = DockStyle.Fill;
            Controls.Add(content); Controls.Add(top); Controls.Add(side);
            BuildSidebar(); BuildHeader(); Navigate("Resumen");
        }

        static Label LabelAt(Control parent,string caption,int x,int y,int width,int height,float size,Color color,bool bold=false)
        {
            var label = new Label { Text=caption,Bounds=new Rectangle(x,y,width,height), ForeColor=color,BackColor=Color.Transparent,
                Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft };
            parent.Controls.Add(label);
            return label;
        }
        static Panel Circle(Control parent,int x,int y,int size,string letters,Color fill,Color foreground)
        {
            var badge = new Panel {Bounds=new Rectangle(x,y,size,size)};
            badge.Paint += (s,e) => {
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var brush=new SolidBrush(fill)) e.Graphics.FillEllipse(brush,1,1,size-2,size-2);
                using(var font=new Font("Segoe UI",size*0.27f,FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics,letters,font,badge.ClientRectangle,foreground,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            parent.Controls.Add(badge);
            return badge;
        }
        void BuildSidebar()
        {
            var logo = new PictureBox { Bounds=new Rectangle(13,14,57,57), SizeMode=PictureBoxSizeMode.Zoom, AccessibleName="Logo de Gym Rios" };
            using (var stream=typeof(Form1).Assembly.GetManifestResourceStream("GymRios.Logo.jpg"))
            using (var original=Image.FromStream(stream)) logo.Image=new Bitmap(original);
            using (var circle=new GraphicsPath())
            {
                circle.AddEllipse(0,0,logo.Width,logo.Height);
                logo.Region=new Region(circle);
            }
            logo.Disposed+=(s,e)=>logo.Image.Dispose();
            side.Controls.Add(logo);
            LabelAt(side,"GymRios",79,17,142,31,17,Color.White,true);
            LabelAt(side,"Panel de gestión",80,47,140,20,9,Color.Silver);
            LabelAt(side,"GENERAL",22,101,120,22,8,Color.Gray,true);
            string[] pages={"Resumen","Socios","Membresías","Asistencia","Registro de pagos","Pagos extra"};
            string[] icons={"home","users","card","calendar","wallet","bag"};
            for(int i=0;i<pages.Length;i++)
            {
                string page=pages[i], glyph=icons[i];
                int y=132+i*44+(i>=4?55:0);
                var button=new Button {Bounds=new Rectangle(10,y,198,39),Text=page,AccessibleName=page,
                    TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(39,0,0,0),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                    Font=new Font("Segoe UI Semibold",10),ForeColor=Color.Silver,BackColor=ink};
                button.FlatAppearance.BorderSize=0; button.FlatAppearance.MouseOverBackColor=Color.FromArgb(53,34,35);
                button.Paint+=(s,e)=>MinimalIcons.Draw(e.Graphics,glyph,new Rectangle(13,10,18,18),button.ForeColor);
                button.Click+=(s,e)=>Navigate(page);
                navigation.Add(page,button); side.Controls.Add(button);
            }
            LabelAt(side,"COBROS",22,327,160,24,8,Color.Gray,true);
            var footer=new Panel {Dock=DockStyle.Bottom,Height=83,BackColor=ink};
            side.Controls.Add(footer);
            Circle(footer,18,16,39,"GR",Color.FromArgb(66,37,39),Color.FromArgb(255,165,165));
            LabelAt(footer,"GymRios",66,12,135,25,10,Color.White,true);
            LabelAt(footer,"Administración",66,37,135,20,9,Color.Silver);
        }
        void BuildHeader()
        {
            var trail = new FlowLayoutPanel { AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink,
                WrapContents=false, Location=new Point(22,17), BackColor=Color.White };
            var section = new Label { Text="Gestión", ForeColor=Color.DimGray, AutoSize=true };
            var separator = new Label { Text="›", ForeColor=Color.Gray, AutoSize=true };
            crumb.AutoSize=true;
            trail.Controls.AddRange(new Control[]{section, separator, crumb});
            top.Controls.Add(trail);
            var box=new Panel {Width=229,Height=32,BackColor=Color.FromArgb(247,248,249)};
            top.Controls.Add(box);
            box.Paint+=(s,e)=>MinimalIcons.Draw(e.Graphics,"search",new Rectangle(9,7,18,18),Color.DimGray);
            search.BorderStyle=BorderStyle.None; search.BackColor=box.BackColor; search.SetBounds(37,6,139,23);
            search.AccessibleName="Buscar socio"; box.Controls.Add(search);
            search.HandleCreated+=(s,e)=>SendMessage(search.Handle,0x1501,new IntPtr(1),"Buscar socio...");
            var shortcut=new StatusBadge { Text="Ctrl K", Variant=BadgeVariant.Neutral, Bounds=new Rectangle(177,5,46,22), Cursor=Cursors.Hand };
            shortcut.Click+=(s,e)=>search.Focus();
            box.Controls.Add(shortcut);
            hints.SetToolTip(shortcut,"Buscar socio (Ctrl + K)");
            hints.SetToolTip(search,"Buscar socio (Ctrl + K)");
            Disposed+=(s,e)=>hints.Dispose();
            Action updateShortcut = () => {
                shortcut.Visible = !search.Focused && search.TextLength == 0;
                search.Width = shortcut.Visible ? 139 : 180;
            };
            search.Enter += (s,e) => updateShortcut();
            search.Leave += (s,e) => updateShortcut();
            search.TextChanged += (s,e) => {
                updateShortcut();
                searchDelay.Stop();
                if (!resettingSearch) searchDelay.Start();
            };
            var avatar=Circle(top,0,10,36,"GR",Color.FromArgb(254,226,226),red);
            Action layout=()=>{avatar.Left=top.Width-57; box.Location=new Point(avatar.Left-246,13);};
            top.Resize+=(s,e)=>layout(); layout();
            top.Paint+=(s,e)=>e.Graphics.DrawLine(Pens.Gainsboro,0,top.Height-1,top.Width,top.Height-1);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if(keyData==(Keys.Control|Keys.K)){ search.Focus(); search.SelectAll(); return true; }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        void Navigate(string page)
        {
            resettingSearch=true;
            try { search.Clear(); } finally { resettingSearch=false; }
            Navigate(page,"");
        }
        void Navigate(string destination,string query)
        {
            string page=destination=="Vencimientos"?"Membresías":destination=="Pagos del mes"?"Registro de pagos":destination;
            if(!navigation.ContainsKey(page)) return;
            crumb.Text=page;
            foreach(var entry in navigation)
            {
                bool selected=entry.Key==page;
                entry.Value.BackColor=selected?Color.FromArgb(58,24,27):ink;
                entry.Value.ForeColor=selected?Color.White:Color.FromArgb(156,163,175);
            }
            BufferedView view;
            if(page=="Resumen") view=new Dashboard(data,Navigate,()=>{if(Members.NewMember(this,data)) Navigate("Resumen");});
            else if(page=="Socios"||page=="Membresías") view=new Members(data,page=="Membresías",query,destination=="Vencimientos");
            else view=new Records(data,page,destination=="Pagos del mes");
            content.SuspendLayout();
            ClearPlaceholder();
            if(activeView!=null) activeView.Dispose();
            activeView=view;
            view.Dock=DockStyle.Fill; content.Controls.Add(view);
            placeholder = new SkeletonLoader { Dock=DockStyle.Fill, Mode=page=="Resumen"?SkeletonMode.Card:SkeletonMode.TableRows, IsLoading=true };
            content.Controls.Add(placeholder);
            placeholder.BringToFront();
            sectionDelay.Start();
            content.ResumeLayout();
        }
        void ClearPlaceholder()
        {
            sectionDelay.Stop();
            if (placeholder==null) return;
            placeholder.Dispose();
            placeholder=null;
        }
    }
}
