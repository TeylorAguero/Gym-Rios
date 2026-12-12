using WindowsFormsApp1.Model;
using WindowsFormsApp1.Services;
using WindowsFormsApp1.Views.Components;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views
{
    internal class Records : BufferedView, ISearchableView
    {
        static readonly Color Red = Color.FromArgb(185,28,28), Ink = Color.FromArgb(17,24,39),
            Muted = Color.FromArgb(100,108,120), Line = ViewColors.Border;
        static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CR");
        readonly GymService service;
        readonly string page;
        readonly TableLayoutPanel layout;
        readonly bool currentMonth;
        int year = DateTime.Today.Year;
        TextBox search;
        ComboBox month, type;
        DataGridView grid;
        Label total, count, unitsSold, calendarCount;
        TableLayoutPanel calendarMonths;
        readonly Dictionary<DateTime,int> calendarCounts = new Dictionary<DateTime,int>();
        string query = "";

        public void FiltrarPorTexto(string text)
        {
            query=(text??"").Trim();
            if(page=="Asistencia") FilterCalendar();
            else Filter();
        }

        bool MatchesMember(Socio member)
        {
            return (member==null?"Sin cliente":member.Nombre).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0;
        }

        void FilterCalendar()
        {
            calendarCounts.Clear();
            int entries=0;
            foreach(var visit in service.Entradas.Where(v=>v.Fecha.Year==year && MatchesMember(v.Socio)))
            {
                int visits; calendarCounts.TryGetValue(visit.Fecha.Date,out visits);
                calendarCounts[visit.Fecha.Date]=visits+1;
                entries++;
            }
            calendarCount.Text=entries+(entries==1?" entrada":" entradas");
            foreach(Control tile in calendarMonths.Controls) tile.Invalidate();
        }

        internal Records(GymService service, string page, bool currentMonth)
        {
            this.service = service;
            this.page = page;
            this.currentMonth = currentMonth;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            BackColor = ViewColors.Surface;
            Font = new Font("Segoe UI", 9);
            layout = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1,
                Padding = new Padding(22,16,22,20), MinimumSize = new Size(740,0) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            Controls.Add(layout);
            Build();
        }

        static GraphicsPath Shape(Rectangle r, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();
            return p;
        }

        sealed class Card : Panel
        {
            public Card() { BackColor = ViewColors.Surface; DoubleBuffered = true; ResizeRedraw = true; }
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                base.OnPaintBackground(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Shape(new Rectangle(0,0,Width-1,Height-1),9))
                using (var pen = new Pen(Line))
                using (var fill = new SolidBrush(ViewColors.Surface))
                { e.Graphics.FillPath(fill,path); e.Graphics.DrawPath(pen,path); }
            }
        }

        static Label TextLabel(string value, float size, bool bold = false)
        {
            return new Label { Text = value, AutoEllipsis = true, BackColor = Color.Transparent,
                ForeColor = bold ? Ink : Muted, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular) };
        }

        static MorphLoaderButton ActionButton(string value, bool primary, Action click)
        {
            var button = MorphLoaderButton.ForAction(value,primary);
            if (click != null) button.Click += (s,e) => click();
            return button;
        }

        static ComboBox Choices(IEnumerable<string> values)
        {
            var c = new ComboBox { BackColor = ViewColors.Input, DropDownStyle = ComboBoxStyle.DropDownList, IntegralHeight = true };
            c.Items.AddRange(values.Cast<object>().ToArray());
            if (c.Items.Count > 0) c.SelectedIndex = 0;
            return c;
        }

        void Section(Control c, int height)
        {
            int row = layout.RowStyles.Count;
            layout.RowCount = row+1;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
            c.Dock = DockStyle.Fill;
            c.Margin = new Padding(0,0,0,12);
            layout.Controls.Add(c,0,row);
        }

        void Build()
        {
            layout.SuspendLayout();
            while (layout.Controls.Count > 0) layout.Controls[0].Dispose();
            layout.RowStyles.Clear();
            layout.RowCount = 0;
            bool attendance = page == "Asistencia", extra = page == "Pagos extra";
            var heading = new Panel();
            var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Right, Padding = new Padding(0,6,0,0) };
            if (!attendance && !extra)
                actions.Controls.Add(ActionButton("Registrar extra",false, () => { if (Payment(service,FindForm(),true)) Build(); }));
            actions.Controls.Add(ActionButton(attendance ? "+ Registrar entrada" : extra ? "+ Registrar extra" : "+ Registrar pago",true, () => {
                if (attendance) Entry(DateTime.Today);
                else if (Payment(service,FindForm(),extra)) Build();
            }));
            var title = TextLabel(page,21,true); title.SetBounds(0,0,320,39);
            var sub = TextLabel(attendance ? "Selecciona un día para consultar o registrar entradas." :
                extra ? "Ventas de productos y otros cobros de " + DateTime.Today.ToString("MMMM 'de' yyyy",Spanish) + "." :
                "Consulta los cobros de membresías y las ventas extra.",10);
            sub.SetBounds(0,39,600,22);
            heading.Controls.AddRange(new Control[] {title,sub,actions});
            Section(heading,82);
            if (attendance) Calendar();
            else Payments(extra);
            layout.ResumeLayout(true);
        }

        void Calendar()
        {
            var card = new Card();
            var title = TextLabel(year.ToString(),18,true); title.SetBounds(16,10,110,32);
            var subtitle = calendarCount = TextLabel("",10); subtitle.SetBounds(17,43,220,24);
            var nav = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = ViewColors.Surface, Anchor = AnchorStyles.Top | AnchorStyles.Right, WrapContents = false };
            nav.Controls.Add(ActionButton("‹",false,() => { if (year > 1) { year--; Build(); } }));
            nav.Controls.Add(ActionButton("Año actual",false,() => { year = DateTime.Today.Year; Build(); }));
            nav.Controls.Add(ActionButton("›",false,() => { if (year < 9999) { year++; Build(); } }));
            card.Controls.AddRange(new Control[] {title,subtitle,nav});
            card.Resize += (s,e) => nav.Location = new Point(card.Width-nav.Width-14,18);
            var months = calendarMonths = new TableLayoutPanel { BackColor = ViewColors.Surface, ColumnCount = 6, RowCount = 2,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Location = new Point(10,80), Height = 436 };
            for (int n=0;n<6;n++) months.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/6));
            months.RowStyles.Add(new RowStyle(SizeType.Percent,50)); months.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            for (int n=0;n<12;n++) months.Controls.Add(new MonthTile(new DateTime(year,n+1,1),calendarCounts,Day),n%6,n/6);
            FilterCalendar();
            card.Controls.Add(months);
            card.Resize += (s,e) => months.Width = card.Width-20;
            Section(card,544);
        }

        sealed class MonthTile : Control
        {
            readonly DateTime first;
            readonly Dictionary<DateTime,int> counts;
            readonly Action<DateTime> select;
            readonly int offset;
            const int DaysTop = 48, RowHeight = 25;
            readonly MinimalToolTip tips = new MinimalToolTip();
            int hoveredDay, focusedDay = 1;
            public MonthTile(DateTime first, Dictionary<DateTime,int> counts, Action<DateTime> select)
            {
                this.first=first; this.counts=counts; this.select=select;
                offset=((int)first.DayOfWeek+6)%7;
                Dock=DockStyle.Fill; Margin=new Padding(2); BackColor=ViewColors.Surface;
                DoubleBuffered=true; TabStop=true; Cursor=Cursors.Hand;
                AccessibleName=first.ToString("MMMM yyyy",Spanish);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var border=new Pen(Line)) using(var path=Shape(new Rectangle(0,0,Width-1,Height-1),6)) g.DrawPath(border,path);
                using(var bold=new Font("Segoe UI",9,FontStyle.Bold))
                using(var small=new Font("Segoe UI",Width < 156 ? 6f : 7f))
                {
                    TextRenderer.DrawText(g,Spanish.TextInfo.ToTitleCase(first.ToString("MMMM",Spanish)),bold,new Rectangle(6,4,Width-12,23),Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
                    string[] names={"Lun","Mar","Mié","Jue","Vie","Sáb","Dom"};
                    var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding;
                    for(int col=0;col<7;col++)
                        TextRenderer.DrawText(g,names[col],small,Cell(col,28,18),Muted,flags);
                    for(int day=1;day<=DateTime.DaysInMonth(first.Year,first.Month);day++)
                    {
                        int i=offset+day-1; var date=first.AddDays(day-1);
                        var r=Cell(i%7,DaysTop+(i/7)*RowHeight,RowHeight-1);
                        int visits;
                        if(counts.TryGetValue(date,out visits))
                        {
                            using(var mint=new SolidBrush(Color.FromArgb(220,252,231))) g.FillRectangle(mint,r);
                            TextRenderer.DrawText(g,visits.ToString(),small,new Rectangle(r.X,r.Y+12,r.Width,12),Color.DarkGreen,flags);
                        }
                        if(date==DateTime.Today) using(var red=new Pen(Red)) g.DrawRectangle(red,r.X,r.Y,r.Width-1,r.Height-1);
                        TextRenderer.DrawText(g,day.ToString(),small,new Rectangle(r.X,r.Y,r.Width,visits>0?13:r.Height),Ink,flags);
                        if(Focused && day==focusedDay) ControlPaint.DrawFocusRectangle(g,r);
                    }
                }
            }
            Rectangle Cell(int col,int top,int height)
            {
                int area=Width-4, left=2+col*area/7;
                return new Rectangle(left,top,Math.Max(1,2+(col+1)*area/7-left),height);
            }
            int DayAt(Point point)
            {
                if (point.Y < DaysTop || point.X < 2 || point.X >= Width-2) return 0;
                int col = Math.Min(6,((point.X-1)*7-1)/(Width-4));
                int day = (point.Y-DaysTop)/RowHeight*7+col-offset+1;
                return day >= 1 && day <= DateTime.DaysInMonth(first.Year,first.Month) ? day : 0;
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int day = DayAt(e.Location);
                if (day == hoveredDay) return;
                hoveredDay = day;
                if (day == 0) { tips.ShowAt(this,null,Point.Empty); return; }
                var date = first.AddDays(day-1);
                int visits;
                counts.TryGetValue(date,out visits);
                tips.ShowAt(this,date.ToString("d 'de' MMMM",Spanish) + " · " + visits + (visits == 1 ? " entrada" : " entradas"),new Point(e.X,e.Y+18));
            }
            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                hoveredDay = 0;
                tips.ShowAt(this,null,Point.Empty);
            }
            protected override void Dispose(bool disposing) { if (disposing) tips.Dispose(); base.Dispose(disposing); }
            protected override void OnMouseClick(MouseEventArgs e)
            {
                base.OnMouseClick(e);
                int day = DayAt(e.Location);
                if (day != 0) { focusedDay=day; select(first.AddDays(day-1)); }
            }
            protected override bool IsInputKey(Keys keyData)
            { return keyData==Keys.Left || keyData==Keys.Right || keyData==Keys.Up || keyData==Keys.Down || base.IsInputKey(keyData); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                base.OnKeyDown(e);
                if(e.KeyCode==Keys.Enter || e.KeyCode==Keys.Space) select(first.AddDays(focusedDay-1));
                int delta=e.KeyCode==Keys.Left?-1:e.KeyCode==Keys.Right?1:e.KeyCode==Keys.Up?-7:e.KeyCode==Keys.Down?7:0;
                focusedDay=Math.Max(1,Math.Min(DateTime.DaysInMonth(first.Year,first.Month),focusedDay+delta)); Invalidate();
            }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        }

        static void KpiIcon(Panel card,bool bag)
        {
            card.Paint+=(s,e)=>MinimalIcons.Draw(e.Graphics,bag?"bag":"wallet",
                new Rectangle(card.Width-36,12,20,20),MinimalIcons.KpiColor);
        }
        void Payments(bool extra)
        {
            var kpis=new TableLayoutPanel { ColumnCount=2,RowCount=1 };
            kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50)); kpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            var data=service.Pagos.Where(p=>!extra || p.Extra && p.Fecha.Year==DateTime.Today.Year && p.Fecha.Month==DateTime.Today.Month).ToList();
            var kpi=new Card { Dock=DockStyle.Fill,Margin=new Padding(0,0,6,0) };
            var label=TextLabel(extra?"Total de extras":"Total de pagos",10,true); label.SetBounds(16,9,200,23);
            total=TextLabel(DisplayFormat.Moneda(data.Sum(p=>p.Total)),20,true); total.SetBounds(16,34,260,38);
            count=TextLabel(data.Count+(extra?" ventas registradas":" pagos registrados"),9); count.SetBounds(16,74,240,22);
            kpi.Controls.AddRange(new Control[]{label,total,count}); kpis.Controls.Add(kpi,0,0); KpiIcon(kpi,false);
            if(extra)
            {
                var units=new Card { Dock=DockStyle.Fill,Margin=new Padding(6,0,0,0) };
                var name=TextLabel("Unidades vendidas",10,true); name.SetBounds(16,9,200,23);
                var number=unitsSold=TextLabel(data.Sum(p=>p.Cantidad).ToString(),20,true); number.SetBounds(16,34,240,38);
                var period=TextLabel("En el mes",9); period.SetBounds(16,74,200,22);
                units.Controls.AddRange(new Control[]{name,number,period}); kpis.Controls.Add(units,1,0); KpiIcon(units,true);
            }
            Section(kpis,118);
            var history=new Card();
            var title=TextLabel(extra?"Historial de extras":"Historial de pagos",13,true); title.SetBounds(16,12,300,32);
            history.Controls.Add(title);
            if(!extra)
            {
                search=new TextBox { BackColor=ViewColors.Input, Dock=DockStyle.Top };
                search.HandleCreated+=(s,e)=>SendMessage(search.Handle,0x1501,IntPtr.Zero,"Buscar por nombre");
                var dates=service.Pagos.Select(p=>new DateTime(p.Fecha.Year,p.Fecha.Month,1)).Concat(new[]{new DateTime(DateTime.Today.Year,DateTime.Today.Month,1)})
                    .Distinct().OrderByDescending(d=>d).Select(d=>d.ToString("MMMM yyyy",Spanish));
                month=Choices(new[]{"Todos los meses"}.Concat(dates));
                if(currentMonth) month.SelectedItem=DateTime.Today.ToString("MMMM yyyy",Spanish);
                type=Choices(new[]{"Todos los tipos","Membresía","Extra"});
                var filters=new TableLayoutPanel { BackColor=ViewColors.Surface,ColumnCount=3,RowCount=2,Location=new Point(15,52),Height=54 };
                filters.RowStyles.Add(new RowStyle(SizeType.Absolute,22));
                filters.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                string[] labels={"Cliente","Mes","Tipo de pago"}; Control[] fields={search,month,type};
                for(int i=0;i<3;i++)
                {
                    filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,i==0?40:30));
                    var l=TextLabel(labels[i],9,true); l.Dock=DockStyle.Fill;
                    fields[i].Dock=DockStyle.Top; fields[i].Margin=new Padding(3,0,10,0);
                    filters.Controls.Add(l,i,0); filters.Controls.Add(fields[i],i,1);
                }
                history.Controls.Add(filters); history.Resize+=(s,e)=>filters.Width=history.Width-30;
            }
            grid=new DataGridView { ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,
                RowHeadersVisible=false,BackgroundColor=ViewColors.Surface,BorderStyle=BorderStyle.None,EnableHeadersVisualStyles=false,
                CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,
                GridColor=ViewColors.Border,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,
                AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeight=36,Location=new Point(12,extra?55:122) };
            grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(253,242,242); grid.DefaultCellStyle.SelectionForeColor=Ink;
            grid.DefaultCellStyle.BackColor=ViewColors.Surface;
            grid.DefaultCellStyle.Padding=new Padding(5,0,3,0); grid.DefaultCellStyle.ForeColor=Ink;
            grid.ColumnHeadersDefaultCellStyle.BackColor=ViewColors.Secondary;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=ViewColors.Secondary;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=Muted;
            grid.ColumnHeadersDefaultCellStyle.ForeColor=Muted; grid.RowTemplate.Height=48;
            var headers=extra?new[]{"Concepto","Cantidad","Precio unitario","Fecha","Método","Total"}:new[]{"Cliente","Concepto","Fecha","Método","Monto"};
            foreach(var h in headers) { var col=grid.Columns[grid.Columns.Add(h,h)]; col.SortMode=DataGridViewColumnSortMode.NotSortable; }
            var money=grid.Columns[headers.Length-1]; money.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleRight; money.DefaultCellStyle.Font=new Font(Font,FontStyle.Bold);
            if(!extra)
            {
                grid.Columns[0].FillWeight=140; grid.Columns[1].FillWeight=135;
                grid.Columns[1].DefaultCellStyle.WrapMode=DataGridViewTriState.True;
                grid.CellPainting+=PaintClient;
            }
            history.Controls.Add(grid);
            history.Resize+=(s,e)=>grid.Size=new Size(history.Width-24,history.Height-grid.Top-10);
            Section(history,(extra?100:167)+Math.Min(10,Math.Max(3,data.Count))*48);
            foreach(var payment in data.OrderByDescending(p=>p.Fecha))
            {
                string date=payment.Fecha.ToString("d MMM yyyy",Spanish);
                int index=extra
                    ?grid.Rows.Add(payment.Concepto,payment.Cantidad,DisplayFormat.Moneda(payment.Precio),date,payment.Metodo,DisplayFormat.Moneda(payment.Total))
                    :grid.Rows.Add(payment.Socio==null?"Sin cliente":payment.Socio.Nombre,
                        payment.Concepto+(payment.Extra?"\nExtra · "+payment.Cantidad+(payment.Cantidad==1?" unidad":" unidades"):""),date,payment.Metodo,DisplayFormat.Moneda(payment.Total));
                grid.Rows[index].Tag=payment;
            }
            if(!extra)
            {
                search.TextChanged+=(s,e)=>Filter(); month.SelectedIndexChanged+=(s,e)=>Filter(); type.SelectedIndexChanged+=(s,e)=>Filter();
            }
            Filter();
            grid.ClearSelection();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle,int message,IntPtr wParam,string lParam);

        void Filter()
        {
            bool extra=page=="Pagos extra";
            int visible=0, amount=0; long units=0;
            foreach(DataGridViewRow row in grid.Rows)
            {
                var payment=(Pago)row.Tag;
                string name=payment.Socio==null?"Sin cliente":payment.Socio.Nombre;
                bool match=MatchesMember(payment.Socio) && (extra ||
                    (name.IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0 &&
                    (month.SelectedIndex==0 || payment.Fecha.ToString("MMMM yyyy",Spanish)==(string)month.SelectedItem) &&
                    (type.SelectedIndex==0 || payment.Extra==(type.SelectedIndex==2))));
                row.Visible=match;
                if(match) { visible++; amount+=payment.Total; units+=payment.Cantidad; }
            }
            total.Text=DisplayFormat.Moneda(amount);
            count.Text=visible+(extra?(visible==1?" venta registrada":" ventas registradas"):(visible==1?" pago registrado":" pagos registrados"));
            if(extra) unitsSold.Text=units.ToString();
            grid.ClearSelection();
        }

        void PaintClient(object sender,DataGridViewCellPaintingEventArgs e)
        {
            if(e.RowIndex<0 || e.ColumnIndex!=0) return;
            var payment=grid.Rows[e.RowIndex].Tag as Pago;
            if(payment==null || payment.Socio==null) return;
            e.PaintBackground(e.ClipBounds,true);
            var bounds=e.CellBounds;
            var circle=new Rectangle(bounds.Left+6,bounds.Top+(bounds.Height-28)/2,28,28);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var brush=new SolidBrush(Color.FromArgb(254,226,226))) e.Graphics.FillEllipse(brush,circle);
            string name=Convert.ToString(e.Value);
            var words=name.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            string initials=words.Length==0?"":words[0][0].ToString()+(words.Length>1?words[words.Length-1][0].ToString():"");
            TextRenderer.DrawText(e.Graphics,initials,Font,circle,Red,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            TextRenderer.DrawText(e.Graphics,name,Font,new Rectangle(circle.Right+4,bounds.Top,Math.Max(0,bounds.Right-circle.Right-6),bounds.Height),Red,
                TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            e.Paint(e.ClipBounds,DataGridViewPaintParts.Border); e.Handled=true;
        }

        sealed class Dialog : HostedDialog
        {
            readonly TableLayoutPanel body;
            readonly FlowLayoutPanel buttons;
            public Dialog(string title,int height)
            {
                Text=title; Font=new Font("Segoe UI",10); BackColor=ViewColors.Surface; ForeColor=Ink;
                ClientSize=new Size(430,height); FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
                StartPosition=FormStartPosition.CenterParent;
                var heading=TextLabel(title,16,true); heading.SetBounds(22,15,345,38);
                var close=ActionButton("×",false,Close); close.Location=new Point(376,16);
                buttons=new FlowLayoutPanel { Dock=DockStyle.Bottom,FlowDirection=FlowDirection.RightToLeft,Height=58,Padding=new Padding(12,3,15,0) };
                body=new TableLayoutPanel { ColumnCount=1, AutoSize=true,Dock=DockStyle.Top,Padding=new Padding(0,2,0,0) };
                body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                var holder=new Panel { Location=new Point(20,63),Size=new Size(390,height-126),AutoScroll=true };
                holder.Controls.Add(body);
                Controls.AddRange(new Control[]{heading,close,holder,buttons});
                var cancel=ActionButton("Cancelar",false,Close); cancel.DialogResult=DialogResult.Cancel;
                buttons.Controls.Add(cancel); CancelButton=cancel;
            }
            public void Field(string label,Control field,int height=34)
            {
                var l=TextLabel(label,9,true); l.Dock=DockStyle.Fill; l.Margin=new Padding(2,0,0,0);
                int n=body.RowCount; body.RowCount+=2;
                body.RowStyles.Add(new RowStyle(SizeType.Absolute,21)); body.RowStyles.Add(new RowStyle(SizeType.Absolute,height));
                field.Dock=DockStyle.Fill; field.Margin=new Padding(2,0,3,6);
                if (field is TextBox || field is ComboBox || field is NumericUpDown || field is ListBox)
                    field.BackColor = ViewColors.Input;
                body.Controls.Add(l,0,n); body.Controls.Add(field,0,n+1);
            }
            public void Submit(string caption,Func<bool> save)
            {
                var action=ActionButton(caption,true,null);
                action.Click += (s,e) => action.Run(() => { if(save()) DialogResult=DialogResult.OK; });
                buttons.Controls.Add(action); buttons.Controls.SetChildIndex(action,0); AcceptButton=action;
            }
            public bool Open(Form owner)
            {
                return ModalHost.ShowModal(owner,this)==DialogResult.OK;
            }
            public bool Error(string text) { ToastNotification.Show(this,Text,text,ToastType.Warning); return false; }
        }

        void Day(DateTime date)
        {
            bool register;
            using(var dialog=new Dialog(date.ToString("d 'de' MMMM 'de' yyyy",Spanish),360))
            {
                var visits=service.Entradas.Where(v=>v.Fecha.Date==date && MatchesMember(v.Socio)).OrderBy(v=>v.Fecha).ToList();
                var list=new ListBox { BorderStyle=BorderStyle.FixedSingle };
                foreach(var v in visits) list.Items.Add(v.Fecha.ToString("HH:mm")+"    "+v.Socio.Nombre);
                if(visits.Count==0) list.Items.Add("No hay entradas registradas.");
                dialog.Field("Entradas del día · "+visits.Count,list,148);
                dialog.Submit("Registrar entrada",()=>true); register=dialog.Open(FindForm());
            }
            if(register) Entry(date);
        }

        void Entry(DateTime date)
        {
            using(var dialog=new Dialog("Registrar entrada",306))
            {
                var members=service.Socios.OrderBy(s=>s.Nombre).ToList();
                var who=Choices(members.Select(s=>s.Nombre));
                var when=new DateTimePicker { Value=date.Date.Add(DateTime.Now.TimeOfDay),Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy HH:mm" };
                dialog.Field("Socio",who); dialog.Field("Fecha y hora",when);
                dialog.Submit("Registrar entrada",()=>{
                    if(who.SelectedIndex<0) return dialog.Error("Selecciona un socio para registrar su entrada.");
                    string error = service.RegisterAttendance(members[who.SelectedIndex], when.Value);
                    if (error != null) return dialog.Error(error);
                    year=when.Value.Year; return true;
                });
                if(dialog.Open(FindForm()))
                {
                    ToastNotification.Show(FindForm(),"Asistencia","Se registró la entrada del socio.",ToastType.Success);
                    Build();
                }
            }
        }

        static bool Payment(GymService service, Form owner,bool extra)
        {
            using(var dialog=new Dialog(extra?"Registrar extra":"Registrar pago",extra?490:365))
            {
                var members=service.Socios.OrderBy(s=>s.Nombre).ToList();
                var names=members.Select(s=>s.Nombre);
                var who=Choices(extra?new[]{"Sin cliente"}.Concat(names):names);
                var concept=new TextBox();
                var quantity=new NumericUpDown { Minimum=1,Maximum=9999,Value=1 };
                var price=new NumericUpDown { Minimum=1,Maximum=100000000,ThousandsSeparator=true };
                var when=new DateTimePicker { Format=DateTimePickerFormat.Short };
                var method=Choices(new[]{"SINPE Móvil","Efectivo","Transferencia bancaria"});
                dialog.Field(extra?"Cliente (opcional)":"Socio",who);
                if(extra) { dialog.Field("Concepto",concept); dialog.Field("Cantidad",quantity); }
                else
                {
                    Action suggest=()=>{ if(who.SelectedIndex>=0) price.Value=Math.Max(price.Minimum,Math.Min(price.Maximum,service.GetRenewalPrice(members[who.SelectedIndex]))); };
                    suggest(); who.SelectedIndexChanged+=(s,e)=>suggest();
                }
                dialog.Field(extra?"Precio unitario (₡)":"Monto (₡)",price); dialog.Field("Fecha",when); dialog.Field("Método",method);
                dialog.Submit(extra?"Registrar extra":"Registrar pago",()=>{
                    if(!extra && who.SelectedIndex<0) return dialog.Error("Selecciona un socio.");
                    if(extra && string.IsNullOrWhiteSpace(concept.Text)) return dialog.Error("Escribe el concepto de la venta.");
                    int index=who.SelectedIndex-(extra?1:0);
                    var member=index<0?null:members[index];
                    var payment = new Pago { Socio=member, Concepto=extra?concept.Text.Trim():member.Plan, Fecha=when.Value.Date,
                        Cantidad=(int)quantity.Value, Precio=(int)price.Value, Metodo=(string)method.SelectedItem, Extra=extra };
                    string error = service.RegisterPayment(payment);
                    return error == null || dialog.Error(error);
                });
                if (!dialog.Open(owner)) return false;
                ToastNotification.Show(owner,dialog.Text,extra ? "Se registró la venta extra." : "Se registró el pago.",ToastType.Success);
                return true;
            }
        }
    }
}


