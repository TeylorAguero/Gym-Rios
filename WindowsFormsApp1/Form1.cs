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
        bool resettingSearch;
        readonly Dictionary<string,Button> navigation = new Dictionary<string,Button>();
        readonly Color ink = Color.FromArgb(20,20,20), red = Color.FromArgb(185,28,28);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,string text);

        public Form1()
        {
            InitializeComponent();

            Text = "GymRios · Panel de gestión";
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
            Circle(side,18,22,43,"GR",red,Color.White);
            LabelAt(side,"GymRios",71,17,142,31,17,Color.White,true);
            LabelAt(side,"Panel de gestión",73,47,140,20,9,Color.Silver);
            LabelAt(side,"GENERAL",22,101,120,22,8,Color.Gray,true);
            string[] pages={"Resumen","Socios","Membresías","Asistencia","Registro de pagos","Pagos extra"};
            string[] icons={"\uE80F","\uE716","\uE8C7","\uE787","\uE8C7","\uE719"};
            for(int i=0;i<pages.Length;i++)
            {
                string page=pages[i], glyph=icons[i];
                int y=132+i*44+(i>=4?55:0);
                var button=new Button {Bounds=new Rectangle(10,y,198,39),Text=page,AccessibleName=page,
                    TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(39,0,0,0),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                    Font=new Font("Segoe UI Semibold",10),ForeColor=Color.Silver,BackColor=ink};
                button.FlatAppearance.BorderSize=0; button.FlatAppearance.MouseOverBackColor=Color.FromArgb(53,34,35);
                button.Paint+=(s,e)=>{using(var icon=new Font("Segoe MDL2 Assets",12)) TextRenderer.DrawText(e.Graphics,glyph,icon,new Rectangle(10,0,26,39),button.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);};
                button.Click+=(s,e)=>Navigate(page);
                navigation.Add(page,button); side.Controls.Add(button);
            }
            LabelAt(side,"COBROS",22,327,160,24,8,Color.Gray,true);
            var footer=new Panel {Dock=DockStyle.Bottom,Height=151,BackColor=ink};
            side.Controls.Add(footer);
            var demo=new Panel {Bounds=new Rectangle(14,3,190,58),BackColor=Color.FromArgb(36,36,36)};
            footer.Controls.Add(demo);
            LabelAt(demo,"Modo demostración",13,5,166,24,10,Color.White,true);
            LabelAt(demo,"Datos de ejemplo",13,29,164,18,9,Color.Silver);
            Circle(footer,18,84,39,"GR",Color.FromArgb(66,37,39),Color.FromArgb(255,165,165));
            LabelAt(footer,"GymRios",66,80,135,25,10,Color.White,true);
            LabelAt(footer,"Administración",66,105,135,20,9,Color.Silver);
        }
        void BuildHeader()
        {
            LabelAt(top,"Gestión    ›",24,0,81,57,10,Color.DimGray);
            crumb.SetBounds(105,0,190,57); crumb.TextAlign=ContentAlignment.MiddleLeft;
            top.Controls.Add(crumb);
            var box=new Panel {Width=229,Height=32,BackColor=Color.FromArgb(247,248,249)};
            top.Controls.Add(box);
            var loupe=LabelAt(box,"\uE721",8,0,25,32,11,Color.DimGray);
            loupe.Font=new Font("Segoe MDL2 Assets",11);
            search.BorderStyle=BorderStyle.None; search.BackColor=box.BackColor; search.SetBounds(37,6,139,23);
            search.AccessibleName="Buscar socio"; box.Controls.Add(search);
            search.HandleCreated+=(s,e)=>SendMessage(search.Handle,0x1501,new IntPtr(1),"Buscar socio...");
            LabelAt(box,"Ctrl K",179,1,45,30,8,Color.DimGray);
            search.TextChanged+=(s,e)=>{ if(!resettingSearch) Navigate("Socios",search.Text); };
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
                entry.Value.ForeColor=selected?Color.FromArgb(255,154,154):Color.Silver;
            }
            Control view;
            if(page=="Resumen") view=new Dashboard(data,Navigate,()=>{if(Members.NewMember(this,data)) Navigate("Resumen");});
            else if(page=="Socios"||page=="Membresías") view=new Members(data,page=="Membresías",query,destination=="Vencimientos");
            else view=new Records(data,page,destination=="Pagos del mes");
            content.SuspendLayout();
            if(content.Controls.Count>0) content.Controls[0].Dispose();
            view.Dock=DockStyle.Fill; content.Controls.Add(view); content.ResumeLayout();
        }
    }
}
