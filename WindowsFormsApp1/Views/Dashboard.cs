using WindowsFormsApp1.Services;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using WindowsFormsApp1.Views.Components;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views
{
    internal sealed class Dashboard : BufferedView, ISearchableView
    {
        static Color Hex(string hex) { return ColorTranslator.FromHtml(hex); }
        static readonly Color Ink = Hex("#18181B"), Grey = Hex("#686971"), Red = Hex("#B91C1C"), Line = ViewColors.Border;
        static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CR");
        readonly Panel page = new Panel();
        readonly Panel header = new Panel();
        readonly Tile banner = new Tile(true), chart = new Tile(), renewals = new Tile(), payments = new Tile();
        readonly Tile[] metrics = new Tile[4];
        readonly GymService service;
        readonly Action<string> navigate;
        ComboBox period;
        Button add;
        readonly Panel plot = new PlotPanel();

        sealed class PlotPanel : Panel { public PlotPanel() { DoubleBuffered = true; } }
        static GraphicsPath Round(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right-d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom-d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
        sealed class Tile : Panel
        {
            readonly bool hero;
            public Tile(bool hero = false) { this.hero = hero; DoubleBuffered = true; BackColor = ViewColors.Surface; }
            protected override void OnSizeChanged(EventArgs e)
            {
                base.OnSizeChanged(e);
                if (Width < 22 || Height < 22) return;
                using (var path = Round(new RectangleF(0,0,Width,Height), 11))
                {
                    var old = Region;
                    Region = new Region(path);
                    if (old != null) old.Dispose();
                }
                Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                if (hero)
                {
                    using (var gradient = new LinearGradientBrush(ClientRectangle, Hex("#1C1719"), Hex("#791E25"), 5f))
                        g.FillRectangle(gradient, ClientRectangle);
                    var state = g.Save();
                    g.TranslateTransform(Width - 103, Height / 2f);
                    g.RotateTransform(-27);
                    using (var pen = new Pen(Color.FromArgb(24,Color.White), 1))
                        for (int i = 105; i <= 370; i += 34) g.DrawEllipse(pen, -i/2, -i/2, i, i);
                    using (var metal = new LinearGradientBrush(new Rectangle(-85,-43,170,86), Hex("#A25D61"), Hex("#542C32"), 80f))
                    using (var edge = new Pen(Color.FromArgb(120, 220,155,156),1.3f))
                    {
                        foreach (var plate in new[] { new Rectangle(-85,-7,170,14), new Rectangle(-50,-39,17,78), new Rectangle(-68,-30,15,60), new Rectangle(-80,-20,11,40), new Rectangle(33,-39,17,78), new Rectangle(53,-30,15,60), new Rectangle(69,-20,11,40) })
                            using (var path = Round(plate,4)) { g.FillPath(metal,path); g.DrawPath(edge,path); }
                    }
                    g.Restore(state);
                }
                else using (var outline = Round(new RectangleF(.5f,.5f,Width-1,Height-1),10))
                    using (var p = new Pen(Line)) g.DrawPath(p,outline);
                base.OnPaint(e);
            }
        }
        static Label LabelAt(Control parent,string value,int x,int y,int w,int h,float size, Color color,bool bold=false)
        {
            var label = new Label { Text=value, ForeColor=color, Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular), BackColor=Color.Transparent, AutoEllipsis=true, TextAlign=ContentAlignment.MiddleLeft, Bounds=new Rectangle(x,y,w,h) };
            parent.Controls.Add(label); return label;
        }
        static Button ActionAt(Control parent,string value,int x,int y,int w,int h,Color bg,Color fg,Action click,string icon=null,bool trailing=false)
        {
            var btn = new Button { Text=value, Font=new Font("Segoe UI",9,FontStyle.Bold), BackColor=bg, ForeColor=fg, FlatStyle=FlatStyle.Flat, Cursor=Cursors.Hand, Bounds=new Rectangle(x,y,w,h), UseVisualStyleBackColor=false };
            if(icon!=null)
            {
                var image=MinimalIcons.Create(icon,18,fg);
                btn.Image=image;
                btn.TextImageRelation=trailing?TextImageRelation.TextBeforeImage:TextImageRelation.ImageBeforeText;
                btn.Disposed+=(s,e)=>image.Dispose();
            }
            btn.FlatAppearance.BorderSize=0;
            btn.FlatAppearance.MouseOverBackColor = bg == Red ? Hex("#991B1B") : Hex("#F4EEEE");
            using(var path=Round(new RectangleF(0,0,w,h),6)) btn.Region=new Region(path);
            btn.Click += (s,e)=>click(); parent.Controls.Add(btn); return btn;
        }
        static Button LinkAt(Tile tile,string caption,int width, Action click)
        {
            var link = ActionAt(tile,caption,0,16,width,30,ViewColors.Surface,Red,click);
            tile.Resize += (s,e)=>link.Left=tile.Width-width-14; return link;
        }
        public Dashboard(GymService service, Action<string> navigate, Action newMember)
        {
            this.service=service; this.navigate=navigate;
            AutoScroll=true; BackColor=ViewColors.Surface; Controls.Add(page);
            page.Controls.AddRange(new Control[]{header,banner,chart,renewals,payments});
            header.Paint+=(s,e)=>MinimalIcons.Draw(e.Graphics,"calendar",new Rectangle(1,1,18,18),Grey);
            LabelAt(header,DateTime.Today.ToString("dddd, d 'de' MMMM 'de' yyyy",Spanish),25,0,390,20,9,Grey);
            LabelAt(header,"Resumen del gimnasio",0,23,470,39,22,Ink,true);
            LabelAt(header,"Revisa socios, cobros y visitas desde un solo lugar.",1,65,500,23,10,Grey);
            add=ActionAt(header,"Nuevo socio",0,29,132,39,Red,Color.White,newMember,"plus");
            BuildContent();
            period = new ComboBox { BackColor=ViewColors.Input, DropDownStyle=ComboBoxStyle.DropDownList, Font=new Font("Segoe UI",9), Width=129, AccessibleName="Período de asistencia" };
            period.Items.AddRange(new object[]{"Esta semana","Semana anterior"}); period.SelectedIndex=0;
            chart.Controls.Add(period); period.SelectedIndexChanged+=(s,e)=>plot.Invalidate();
            LabelAt(chart,"Asistencia semanal",20,15,230,27,13,Ink,true);
            LabelAt(chart,"Entradas registradas por día",20,45,275,20,9,Grey);
            chart.Controls.Add(plot); plot.Paint+=PaintPlot;
            chart.Resize+=(s,e)=>{ period.Location=new Point(chart.Width-period.Width-19,21); plot.Bounds=new Rectangle(16,83,chart.Width-32,chart.Height-95); plot.Invalidate(); };
            Resize+=(s,e)=>Arrange(); Arrange();
        }
        void Arrange()
        {
            int pad=ClientSize.Width>1000?32:22;
            int w=Math.Max(660,ClientSize.Width-pad*2-SystemInformation.VerticalScrollBarWidth);
            bool compact=w<845;
            int y=0;
            header.SetBounds(0,y,w,98); add.Left=w-add.Width;
            y+=98; banner.SetBounds(0,y,w,156); y+=174;
            int cols=compact?2:4, gap=12;
            for(int i=0;i<4;i++)
            {
                int x=i%cols*(w+gap)/cols;
                metrics[i].SetBounds(x,y+i/cols*105,(i%cols+1)*(w+gap)/cols-gap-x,93);
            }
            y+=105*(4/cols)+4;
            int left=compact?w:(int)(w*.60);
            chart.SetBounds(0,y,left,240);
            if(compact) { y+=254; renewals.SetBounds(0,y,w,150); y+=164; }
            else { renewals.SetBounds(left+14,y,w-left-14,240); y+=254; }
            payments.SetBounds(0,y,w,Math.Max(145,104+recentCount*48));
            page.SetBounds(pad+AutoScrollPosition.X,18+AutoScrollPosition.Y,w,payments.Bottom+20);
            AutoScrollMinSize=new Size(w+pad*2,page.Height+18);
        }
        int recentCount;
        DataGridView grid;
        readonly Panel renewalList = new Panel { BackColor=ViewColors.Surface, AutoScroll=true };
        readonly System.Collections.Generic.List<Panel> renewalRows = new System.Collections.Generic.List<Panel>();
        Label emptyRenewals;

        public void FiltrarPorTexto(string query)
        {
            query=(query??string.Empty).Trim();
            renewalList.SuspendLayout();
            renewalList.AutoScrollPosition=Point.Empty;
            int y=0;
            foreach(var row in renewalRows)
            {
                bool match=((string)row.Tag).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
                row.Visible=match;
                if(match) { row.Top=y; y+=57; }
            }
            emptyRenewals.Text=query.Length==0?"Sin vencimientos en los próximos 7 días.":"Sin vencimientos para esta búsqueda.";
            emptyRenewals.Visible=y==0;
            renewalList.ResumeLayout();
            foreach(DataGridViewRow row in grid.Rows)
                row.Visible=Convert.ToString(row.Cells[0].Value).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
            grid.ClearSelection();
        }

        void BuildContent()
        {
            var today=DateTime.Today;
            var soon=service.Socios.Where(m=>m.TitularFamilia==null && m.Vencimiento.Date>=today && m.Vencimiento.Date<=today.AddDays(7)).OrderBy(m=>m.Vencimiento).ToList();
            var monthly=service.Pagos.Where(p=>!p.Extra && p.Fecha.Year==today.Year && p.Fecha.Month==today.Month);
            var heroLabel=LabelAt(banner,"SEGUIMIENTO DE MEMBRESÍAS",22,12,265,22,8,Hex("#F0C6C8"),true);
            string headline=soon.Count==1?"1 membresía vence en los próximos 7 días":soon.Count+" membresías vencen en los próximos 7 días";
            var title=LabelAt(banner,headline,21,39,600,36,18,Color.White,true);
            banner.Resize+=(s,e)=>title.Width=banner.Width-155;
            LabelAt(banner,"Revisa a quién contactar para coordinar su renovación.",23,78,500,22,10,Hex("#E2D3D3"));
            ActionAt(banner,"Ver vencimientos",22,108,152,31,ViewColors.Input,Ink,()=>navigate("Vencimientos"),"chevron-right",true);
            heroLabel.AccessibleName="Seguimiento de membresías";
            string[] names={"Socios activos","Membresías del mes","Por vencer","Visitas de hoy"};
            string[] values={service.Socios.Count(m=>m.Vencimiento.Date>=today).ToString(),DisplayFormat.Moneda(monthly.Sum(p=>p.Total)),soon.Count.ToString(),service.Entradas.Count(a=>a.Fecha.Date==today).ToString()};
            string[] descriptions={"De "+service.Socios.Count+" socios inscritos","Cobros de "+today.ToString("MMMM 'de' yyyy",Spanish),"En los próximos 7 días","Entradas registradas"};
            string[] icons={"users","wallet","clock","pulse"};
            for(int i=0;i<4;i++)
            {
                var tile=metrics[i]=new Tile(); page.Controls.Add(tile);
                var label=LabelAt(tile,names[i],15,8,170,22,9,Ink,true);
                LabelAt(tile,values[i],14,28,180,38,20,Ink,true);
                var description=LabelAt(tile,descriptions[i],15,65,220,22,8.5f,Grey);
                string key=icons[i];
                tile.Paint+=(s,e)=>MinimalIcons.Draw(e.Graphics,key,new Rectangle(tile.Width-34,10,20,20),MinimalIcons.KpiColor);
                tile.Resize+=(s,e)=>{label.Width=tile.Width-53; description.Width=tile.Width-23;};
            }
            LabelAt(renewals,"Próximos vencimientos",18,15,235,27,13,Ink,true);
            LabelAt(renewals,"Socios pendientes de renovar",19,45,235,20,9,Grey);
            LinkAt(renewals,"Ver todos",72,()=>navigate("Vencimientos")).BringToFront();
            var list=renewalList; list.AutoScroll=soon.Count>1; renewals.Controls.Add(list);
            renewals.Resize+=(s,e)=>list.Bounds=new Rectangle(17,77,renewals.Width-34,renewals.Height-87);
            emptyRenewals=LabelAt(list,"Sin vencimientos en los próximos 7 días.",0,5,300,26,9,Grey);
            emptyRenewals.Visible=soon.Count==0;
            for(int i=0;i<soon.Count;i++)
            {
                var m=soon[i]; var row=new Panel { Top=i*57, Height=57, Tag=m.Nombre };
                list.Controls.Add(row); renewalRows.Add(row);
                list.Resize+=(s,e)=>row.Width=list.ClientSize.Width;
                string initials=string.Concat(m.Nombre.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Take(2).Select(n=>n[0]));
                var avatar=LabelAt(row,initials,0,6,32,32,9,Hex("#9B4D59"),true); avatar.BackColor=Hex("#F9E4EA"); avatar.TextAlign=ContentAlignment.MiddleCenter;
                using(var circle=new GraphicsPath()){circle.AddEllipse(0,0,32,32); avatar.Region=new Region(circle);}
                var name=LabelAt(row,m.Nombre,42,0,160,22,9,Ink,true);
                LabelAt(row,m.Plan,42,22,150,19,8.5f,Grey);
                int days=(m.Vencimiento.Date-today).Days;
                var badge=new StatusBadge {Text=days==0?"Hoy":"En "+days+(days==1?" día":" días"), Variant=BadgeVariant.Warning, Bounds=new Rectangle(0,9,69,23)};
                row.Controls.Add(badge);
                row.Resize+=(s,e)=>{badge.Left=row.ClientSize.Width-70; name.Width=badge.Left-47;};
            }
            LabelAt(payments,"Pagos recientes de membresías",18,13,380,31,13,Ink,true);
            LinkAt(payments,"Ver pagos del mes",137,()=>navigate("Pagos del mes"));
            grid=new DataGridView {ReadOnly=true, AllowUserToAddRows=false, AllowUserToDeleteRows=false, AllowUserToResizeRows=false, AllowUserToResizeColumns=false, RowHeadersVisible=false, BorderStyle=BorderStyle.None, CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal, ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None, EnableHeadersVisualStyles=false, BackgroundColor=ViewColors.Surface, GridColor=ViewColors.Border, SelectionMode=DataGridViewSelectionMode.FullRowSelect, AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill, ColumnHeadersHeight=32, ScrollBars=ScrollBars.None, AccessibleName="Pagos recientes de membresías"};
            grid.DefaultCellStyle=new DataGridViewCellStyle{BackColor=ViewColors.Surface,Font=new Font("Segoe UI",9),ForeColor=Ink,SelectionBackColor=Hex("#FCF1F1"),SelectionForeColor=Ink,Padding=new Padding(8,0,0,0)};
            grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=ViewColors.Secondary,SelectionBackColor=ViewColors.Secondary,SelectionForeColor=Grey,ForeColor=Grey,Font=new Font("Segoe UI",8.5f,FontStyle.Bold),Padding=new Padding(8,0,0,0)};
            grid.RowTemplate.Height=48;
            foreach(var column in new[]{"Socio","Tipo de membresía","Fecha","Método","Monto"}) grid.Columns.Add(column,column);
            grid.Columns[0].FillWeight=125; grid.Columns[4].DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleRight;
            grid.Columns[4].HeaderCell.Style.Alignment=DataGridViewContentAlignment.MiddleRight; grid.Columns[4].DefaultCellStyle.Padding=new Padding(0,0,9,0);
            foreach(var p in service.Pagos.Where(p=>!p.Extra).OrderByDescending(p=>p.Fecha).Take(5))
                grid.Rows.Add(p.Socio==null?"Sin cliente":p.Socio.Nombre,p.Concepto,p.Fecha.ToString("d MMM yyyy",Spanish),p.Metodo,DisplayFormat.Moneda(p.Total));
            recentCount=grid.Rows.Count; payments.Controls.Add(grid); grid.ClearSelection();
            payments.Resize+=(s,e)=>grid.Bounds=new Rectangle(12,58,payments.Width-24,payments.Height-65);
        }
        void PaintPlot(object sender, PaintEventArgs e)
        {
            var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
            var today=DateTime.Today;
            int offset=((int)today.DayOfWeek+6)%7 + 7*period.SelectedIndex;
            var monday=today.AddDays(-offset);
            int[] counts=Enumerable.Range(0,7).Select(i=>service.Entradas.Count(a=>a.Fecha.Date==monday.AddDays(i))).ToArray();
            int scale=Math.Max(6,(int)Math.Ceiling(counts.Max()/4.0));
            int left=28,right=plot.Width-8,top=8,bottom=plot.Height-24;
            if(right<=left || bottom<=top) return;
            using(var font=new Font("Segoe UI",8))
            using(var brush=new SolidBrush(Grey))
            using(var pen=new Pen(Line))
            using(var bar=new SolidBrush(Red))
            using(var centered=new StringFormat{Alignment=StringAlignment.Center})
            {
                for(int tick=0;tick<=4;tick++)
                {
                    int y=bottom-(bottom-top)*tick/4;
                    g.DrawLine(pen,left,y,right,y); g.DrawString((tick*scale).ToString(),font,brush,1,y-7);
                }
                if (counts.Max() == 0)
                {
                    const string message = "Sin entradas en la semana seleccionada";
                    var label = TextRenderer.MeasureText(message, font);
                    var bounds = new Rectangle((left + right - label.Width) / 2 - 6,
                        (top + bottom - label.Height) / 2 - 3, label.Width + 12, label.Height + 6);
                    using (var fill = new SolidBrush(ViewColors.Surface)) g.FillRectangle(fill, bounds);
                    TextRenderer.DrawText(g, message, font, bounds, Grey,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                string[] days={"Lun","Mar","Mié","Jue","Vie","Sáb","Dom"};
                float spacing=(right-left)/7f, width=Math.Min(32,spacing*.55f);
                for(int i=0;i<7;i++)
                {
                    float x=left+spacing*(i+.5f);
                    float h=(bottom-top)*counts[i]/(4f*scale);
                    if(h>0)
                    {
                        var r=new RectangleF(x-width/2,bottom-h,width,h);
                        using(var shape=Round(r,Math.Min(4,h/2))) g.FillPath(bar,shape);
                        g.FillRectangle(bar,r.X,bottom-h/2,width,h/2);
                    }
                    g.DrawString(days[i],font,brush,x,bottom+5,centered);
                }
            }
        }
    }
}
