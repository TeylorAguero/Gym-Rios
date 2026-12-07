using GymRios.UI.Components;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowsFormsApp1
{
    internal sealed class Members : BufferedView, ISearchableView
    {
        static readonly Color Red = Color.FromArgb(185, 28, 28), Ink = Color.FromArgb(17, 24, 39), Muted = Color.FromArgb(107, 114, 128), Line = Color.FromArgb(229, 231, 235);
        static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CR");
        readonly Demo db;
        readonly TextBox search = new TextBox();
        readonly ComboBox state = Options("Todos los estados", "Activa", "Por vencer", "Vencida");
        readonly ComboBox plan = Options("Todos los planes", "Cliente normal", "Cliente fiel", "Estudiante", "Plan familiar");
        readonly TableLayoutPanel sheet = Stack();
        readonly DataGridView families, individuals;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, string value);
        static void Hint(TextBox box, string hint)
        {
            box.HandleCreated += delegate { SendMessage(box.Handle, 0x1501, new IntPtr(1), hint); };
            box.AccessibleName = hint;
        }
        static ComboBox Options(params string[] options)
        {
            var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Standard };
            combo.Items.AddRange(options);
            if (options.Length > 0) combo.SelectedIndex = 0;
            return combo;
        }
        static TableLayoutPanel Stack()
        {
            return new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, ColumnCount = 1, Margin = Padding.Empty, Padding = Padding.Empty };
        }
        static Label LabelOf(string text, float size, bool bold = false)
        {
            return new Label { Text = text, ForeColor = bold ? Ink : Muted, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), AutoSize = true, Margin = new Padding(0, 3, 0, 3) };
        }
        static GraphicsPath Shape(Rectangle rect, int radius)
        {
            var p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(rect.Left, rect.Top, d, d, 180, 90);
            p.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
            p.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            p.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        static MorphLoaderButton ActionButton(string label, bool primary, EventHandler click)
        {
            var button = MorphLoaderButton.ForAction(label,primary);
            button.Margin = new Padding(6,1,0,1);
            if (click != null) button.Click += click;
            return button;
        }
        static void Round(Control c, int radius)
        {
            if (c.Width < radius * 2 || c.Height < radius * 2) return;
            using (var path = Shape(c.ClientRectangle, radius))
            {
                var old = c.Region;
                c.Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        public Members(Demo db, bool memberships, string query, bool expiring)
        {
            this.db = db;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            Font = new Font("Segoe UI", 9);
            BackColor = Color.FromArgb(248,249,250);
            Padding = new Padding(24);
            var root = Stack();
            Controls.Add(root);
            var header = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 18) };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.Controls.Add(header);
            var titles = Stack();
            titles.Controls.Add(LabelOf(memberships ? "Membresías" : "Socios", 21, true));
            titles.Controls.Add(LabelOf(memberships ? "Consulta los vencimientos y el monto de cada renovación." : "Encuentra a tus socios y consulta su membresía.", 10));
            header.Controls.Add(titles, 0, 0);
            var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
            header.Controls.Add(actions, 1, 0);
            if (memberships) actions.Controls.Add(ActionButton("Editar precios", false, delegate { Prices(); }));
            actions.Controls.Add(ActionButton(memberships ? "+ Registrar renovación" : "+ Nuevo socio", true, delegate {
                if (memberships) Renew(); else if (NewMember(this, db)) Reload();
            }));
            sheet.BackColor = Color.White;
            sheet.Padding = new Padding(16);
            sheet.Resize += delegate { Round(sheet, 10); };
            root.Controls.Add(sheet);
            var filters = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 12) };
            Hint(search, "Buscar socio");
            search.Text = query ?? "";
            search.Width = 196;
            state.Width = 144;
            plan.Width = 146;
            state.AccessibleName = "Filtrar por estado";
            plan.AccessibleName = "Filtrar por plan";
            if (expiring) state.SelectedItem = "Por vencer";
            filters.Controls.AddRange(new Control[] { search, state, plan });
            sheet.Controls.Add(filters);
            families = Grid(true);
            individuals = Grid(false);
            search.TextChanged += delegate { ApplyFilters(); };
            state.SelectedIndexChanged += delegate { ApplyFilters(); };
            plan.SelectedIndexChanged += delegate { ApplyFilters(); };
            Reload();
        }

        DataGridView Grid(bool family)
        {
            sheet.Controls.Add(LabelOf(family ? "Planes familiares" : "Socios individuales", 13, true));
            var grid = new DataGridView { Dock = DockStyle.Top, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, GridColor = Color.FromArgb(243,244,246), CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, RowHeadersVisible = false, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, EnableHeadersVisualStyles = false, ColumnHeadersHeight = 38, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Margin = new Padding(0,6,0,18), AccessibleName = family ? "Planes familiares" : "Socios individuales" };
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(249,250,251);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(252,245,245);
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.RowTemplate.Height = 48;
            string[] headers = family ? new[] { "Familia", "Titular", "Integrantes", "Vencimiento", "Tiempo restante", "Estado", "Total familiar", "Recordatorio" } : new[] { "Socio", "Tipo de membresía", "Vencimiento", "Tiempo restante", "Estado", "Monto", "Recordatorio" };
            foreach (string h in headers)
            {
                grid.Columns.Add(h, h);
                var col = grid.Columns[h];
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                col.MinimumWidth = h == "Titular" || h == "Socio" ? 156 : h == "Recordatorio" ? 112 : 85;
            }
            var tips = new MinimalToolTip();
            grid.Disposed += (s,e) => tips.Dispose();
            grid.ShowCellToolTips = false;
            grid.CellMouseEnter += (s,e) => {
                string tip = null;
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Rows[e.RowIndex].Tag != null)
                {
                    string column = grid.Columns[e.ColumnIndex].Name;
                    if (column == "Recordatorio") tip = "Recordar cobro";
                    if (column == "Titular" || column == "Socio") tip = "Ver perfil de " + grid[e.ColumnIndex,e.RowIndex].Value;
                }
                var cell = grid.GetCellDisplayRectangle(e.ColumnIndex,e.RowIndex,true);
                tips.ShowAt(grid,tip,new Point(cell.Left + 4,cell.Bottom));
            };
            grid.MouseLeave += (s,e) => tips.ShowAt(grid,null,Point.Empty);
            grid.CellPainting += PaintCell;
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Columns[e.ColumnIndex].Name != "Recordatorio") Profile(grid.Rows[e.RowIndex].Tag as Socio);
            };
            grid.CellClick += delegate(object s, DataGridViewCellEventArgs e) {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                var member = grid.Rows[e.RowIndex].Tag as Socio;
                if (member == null) return;
                string col = grid.Columns[e.ColumnIndex].Name;
                if (col == "Recordatorio")
                {
                    if (grid.Controls.ContainsKey("reminderAction")) return;
                    var bounds = grid.GetCellDisplayRectangle(e.ColumnIndex,e.RowIndex,true);
                    var holder = new Panel { Name = "reminderAction", Bounds = bounds, BackColor = grid.DefaultCellStyle.SelectionBackColor };
                    grid.Controls.Add(holder);
                    holder.BringToFront();
                    var button = MorphLoaderButton.ForAction("Recordar cobro",false);
                    button.SetBounds(2, (bounds.Height-28)/2, Math.Min(button.Width,bounds.Width-4),28);
                    holder.Controls.Add(button);
                    button.Run(delegate {
                        holder.Dispose();
                        ToastNotification.Show(FindForm(),"Recordar cobro","Revisa el mensaje para " + member.Nombre + " antes de copiarlo.",ToastType.Info);
                        Reminder(member);
                    });
                }
                if (col == "Titular" || col == "Socio") Profile(member);
            };
            sheet.Controls.Add(grid);
            return grid;
        }
        static string Remaining(Socio m)
        {
            int days = (m.Vencimiento.Date - DateTime.Today).Days;
            int count = Math.Abs(days);
            return days == 0 ? "Vence hoy" : (days < 0 ? "Venció hace " : days == 1 ? "Queda " : "Quedan ") + count + (count == 1 ? " día" : " días");
        }
        int Price(Socio m) { return db.Precios[m.Plan] * (m.Plan == "Plan familiar" ? 1 + m.Integrantes.Count : 1); }
        void Reload()
        {
            families.Rows.Clear();
            individuals.Rows.Clear();
            foreach (var m in db.Socios.OrderBy(x => x.Nombre, StringComparer.CurrentCultureIgnoreCase))
            {
                string due = m.Vencimiento.ToString("d MMM yyyy", Spanish).Replace(".", "");
                bool family = m.Plan == "Plan familiar";
                var grid = family ? families : individuals;
                object[] row = family ? new object[] { "Familia de " + m.Nombre, m.Nombre, m.Integrantes.Count > 0 ? String.Join(", ", m.Integrantes) : "—", due, Remaining(m), m.Estado, Demo.Moneda(Price(m)), "Recordar cobro" } : new object[] { m.Nombre, m.Plan, due, Remaining(m), m.Estado, Demo.Moneda(Price(m)), "Recordar cobro" };
                grid.Rows[grid.Rows.Add(row)].Tag = m;
            }
            families.Rows.Add("Sin resultados");
            individuals.Rows.Add("Sin resultados");
            ApplyFilters();
        }

        public void FiltrarPorTexto(string query)
        {
            search.Text = query ?? "";
        }

        void ApplyFilters()
        {
            string term = search.Text.Trim();
            sheet.SuspendLayout();
            try
            {
                foreach (var grid in new[] { families, individuals })
                {
                    int visible = 0;
                    for (int i = 0; i < grid.Rows.Count - 1; i++)
                    {
                        var row = grid.Rows[i];
                        var m = (Socio)row.Tag;
                        bool match = (state.SelectedIndex <= 0 || m.Estado == state.Text)
                            && (plan.SelectedIndex <= 0 || m.Plan == plan.Text)
                            && (term.Length == 0 || new[] { m.Nombre, m.Cedula, String.Join(" ", m.Integrantes) }
                                .Any(value => Spanish.CompareInfo.IndexOf(value ?? "", term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));
                        if (row.Visible != match) row.Visible = match;
                        if (match) visible++;
                    }
                    grid.Rows[grid.Rows.Count-1].Visible = visible == 0;
                    grid.Height = grid.ColumnHeadersHeight + Math.Max(1,visible) * grid.RowTemplate.Height + SystemInformation.HorizontalScrollBarHeight + 1;
                    grid.ClearSelection();
                }
            }
            finally { sheet.ResumeLayout(true); }
        }
        static void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            var grid = (DataGridView)sender;
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Rows[e.RowIndex].Tag == null) return;
            string column = grid.Columns[e.ColumnIndex].Name;
            if (column == "Estado")
            {
                e.Paint(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
                string status = Convert.ToString(e.Value);
                var variant = status == "Activa" ? BadgeVariant.Success : status == "Vencida" ? BadgeVariant.Danger : BadgeVariant.Warning;
                var cell = e.CellBounds;
                int width = Math.Min(cell.Width-6,TextRenderer.MeasureText(status,e.CellStyle.Font).Width+12);
                BadgeRenderer.DrawBadge(e.Graphics,new Rectangle(cell.X+3,cell.Y+(cell.Height-24)/2,width,24),status,e.CellStyle.Font,variant);
                e.Handled = true;
                return;
            }
            if (column != "Socio" && column != "Titular" && column != "Recordatorio") return;
            e.PaintBackground(e.ClipBounds, true);
            e.Paint(e.ClipBounds, DataGridViewPaintParts.Border);
            var g = e.Graphics;
            var prior = g.Save();
            g.SetClip(Rectangle.Intersect(e.CellBounds, e.ClipBounds));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var b = e.CellBounds;
            string value = Convert.ToString(e.Value);
            var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            if (column == "Socio" || column == "Titular")
            {
                var circle = new Rectangle(b.Left + 3, b.Top + (b.Height-30)/2, 30, 30);
                Color[] colors = { Color.Honeydew, Color.MistyRose, Color.LightBlue, Color.LemonChiffon };
                using (var brush = new SolidBrush(colors[e.RowIndex % 4])) g.FillEllipse(brush, circle);
                string initials = String.Concat(value.Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => w.Substring(0,1))).ToUpperInvariant();
                TextRenderer.DrawText(g, initials, grid.Font, circle, Ink, center);
                TextRenderer.DrawText(g, value, grid.Font, Rectangle.FromLTRB(circle.Right+3,b.Top,b.Right,b.Bottom), Red, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }
            else
            {
                int width = Math.Min(b.Width-6, TextRenderer.MeasureText(value, grid.Font).Width + 10);
                var r = new Rectangle(b.Left+3,b.Top+(b.Height-24)/2,width,24);
                using (var path = Shape(r,5))
                using (var pen = new Pen(Line)) { g.FillPath(Brushes.White,path); g.DrawPath(pen,path); }
                TextRenderer.DrawText(g,value,grid.Font,r,Ink,center);
            }
            g.Restore(prior);
            e.Handled = true;
        }
        static TableLayoutPanel Fields()
        {
            var fields = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Margin = Padding.Empty };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            return fields;
        }
        static void Field(TableLayoutPanel fields, string label, Control input, int row, int column = 0, bool wide = true)
        {
            var wrapper = Stack();
            wrapper.Margin = new Padding(0,0,wide || column == 1 ? 0 : 12,9);
            wrapper.Controls.Add(LabelOf(label,9,true));
            input.Dock = DockStyle.Top;
            input.AccessibleName = label;
            wrapper.Controls.Add(input);
            fields.Controls.Add(wrapper,column,row);
            if (wide) fields.SetColumnSpan(wrapper,2);
        }

        public static bool Dialog(IWin32Window owner, string title, string subtitle, Control fields, string submit, Func<string> validateAndSave, string success = null)
        {
            var control = owner as Control;
            var host = control == null ? null : control.FindForm();
            using (var dialog = new HostedDialog { Text = title, ShowInTaskbar = false, Font = new Font("Segoe UI",10), BackColor = Color.White, AutoScaleMode = AutoScaleMode.Font })
            {
                var layout = Stack();
                layout.Padding = new Padding(24);
                dialog.Controls.Add(layout);
                var head = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
                head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                head.Controls.Add(LabelOf(title,18,true),0,0);
                var close = ActionButton("×",false,delegate { dialog.DialogResult = DialogResult.Cancel; });
                close.AccessibleName = "Cerrar";
                head.Controls.Add(close,1,0);
                layout.Controls.Add(head);
                if (!String.IsNullOrEmpty(subtitle)) layout.Controls.Add(LabelOf(subtitle,9));
                fields.Margin = new Padding(0,12,0,4);
                layout.Controls.Add(fields);
                var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
                var ok = ActionButton(submit,true,null);
                Action save = delegate {
                    string error = validateAndSave();
                    if (String.IsNullOrEmpty(error)) dialog.DialogResult = DialogResult.OK;
                    else ToastNotification.Show(dialog,title,error,ToastType.Warning);
                };
                ok.Click += delegate { if (submit == "Cerrar") save(); else ok.Run(save); };
                var cancel = ActionButton("Cancelar",false,delegate { dialog.DialogResult = DialogResult.Cancel; });
                buttons.Controls.Add(ok);
                buttons.Controls.Add(cancel);
                layout.Controls.Add(buttons);
                dialog.CancelButton = cancel;
                dialog.AcceptButton = ok;
                dialog.ClientSize = new Size(520, layout.GetPreferredSize(new Size(520,0)).Height);
                dialog.AutoScroll = true;
                var area = host == null ? Screen.PrimaryScreen.WorkingArea : Screen.FromControl(host).WorkingArea;
                if (dialog.Height > area.Height) dialog.Height = area.Height;
                if (ModalHost.ShowModal(host,dialog) != DialogResult.OK) return false;
                if (success != null) ToastNotification.Show(host,title,success,ToastType.Success);
                return true;
            }
        }

        public static bool NewMember(IWin32Window owner, Demo db)
        {
            var form = Fields();
            var name = new TextBox();
            var id = new TextBox();
            var birth = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", ShowCheckBox = true, MaxDate = DateTime.Today, Checked = false };
            var phone = new TextBox();
            Hint(phone,"8888-8888");
            var email = new TextBox();
            var description = new TextBox { Multiline = true, Height = 54, ScrollBars = ScrollBars.Vertical };
            var kind = Options("Cliente normal","Cliente fiel","Estudiante","Plan familiar");
            Field(form,"Nombre completo",name,0);
            Field(form,"Cédula",id,1,0,false);
            Field(form,"Fecha de nacimiento",birth,1,1,false);
            Field(form,"Teléfono / WhatsApp",phone,2,0,false);
            Field(form,"Correo electrónico",email,2,1,false);
            Field(form,"Descripción de la persona",description,3);
            Field(form,"Tipo de membresía",kind,4);
            return Dialog(owner,"Nuevo socio",null,form,"Agregar socio",delegate {
                if (name.Text.Trim().Length == 0) { name.Focus(); return "Ingresa el nombre completo."; }
                if (id.Text.Trim().Length > 0 && db.Socios.Any(x => String.Equals(x.Cedula,id.Text.Trim(), StringComparison.OrdinalIgnoreCase))) return "Ya existe un socio con esta cédula.";
                if (email.Text.Trim().Length > 0)
                {
                    try { if (new MailAddress(email.Text.Trim()).Address != email.Text.Trim()) return "Revisa el correo electrónico."; }
                    catch (FormatException) { return "Revisa el correo electrónico."; }
                }
                db.Socios.Add(new Socio { Nombre = name.Text.Trim(), Cedula = id.Text.Trim(), Telefono = phone.Text.Trim(), Correo = email.Text.Trim(), Descripcion = description.Text.Trim(), Nacimiento = birth.Checked ? birth.Value.Date : DateTime.MinValue, Plan = kind.Text, Vencimiento = DateTime.Today.AddMonths(1) });
                return null;
            }, "Se agregó el socio.");
        }

        void Prices()
        {
            var fields = Fields();
            string[] plans = {"Cliente fiel","Estudiante","Plan familiar","Cliente normal"};
            var inputs = new List<NumericUpDown>();
            for (int i = 0; i < plans.Length; i++)
            {
                var n = new NumericUpDown { Minimum = 1, Maximum = Int32.MaxValue, Value = db.Precios[plans[i]] };
                inputs.Add(n);
                Field(fields,plans[i] == "Plan familiar" ? "Plan familiar (por persona)" : plans[i],n,i/2,i%2,false);
            }
            if (Dialog(this,"Precios de los planes","Ingresa los precios mensuales en colones.",fields,"Guardar precios",delegate {
                int maxFamily = db.Socios.Where(m => m.Plan == "Plan familiar").Select(m => m.Integrantes.Count + 1).DefaultIfEmpty(1).Max();
                if (inputs[2].Value * maxFamily > Int32.MaxValue) return "El total familiar supera el monto admitido.";
                for (int i = 0; i < plans.Length; i++) db.Precios[plans[i]] = Decimal.ToInt32(inputs[i].Value);
                return null;
            }, "Se actualizaron los precios de los planes.")) Reload();
        }

        void Renew()
        {
            if (db.Socios.Count == 0) { ToastNotification.Show(FindForm(),"Registrar renovación","Agrega un socio para registrar la renovación.",ToastType.Info); return; }
            var fields = Fields();
            var members = db.Socios.OrderBy(m => m.Nombre).ToList();
            var member = Options(members.Select(m => m.Nombre).ToArray());
            var method = Options("SINPE Móvil","Efectivo","Transferencia bancaria");
            var amount = new TextBox { ReadOnly = true, Text = Demo.Moneda(Price(members[0])) };
            member.SelectedIndexChanged += delegate { amount.Text = Demo.Moneda(Price(members[member.SelectedIndex])); };
            Field(fields,"Socio",member,0);
            Field(fields,"Monto",amount,1,0,false);
            Field(fields,"Método",method,1,1,false);
            if (Dialog(this,"Registrar renovación","La renovación extiende un mes la membresía y registra el pago.",fields,"Registrar renovación",delegate {
                var m = members[member.SelectedIndex];
                var start = m.Vencimiento.Date < DateTime.Today ? DateTime.Today : m.Vencimiento.Date;
                m.Vencimiento = start.AddMonths(1);
                db.Pagos.Add(new Pago { Socio = m, Concepto = m.Plan, Metodo = method.Text, Fecha = DateTime.Today, Precio = Price(m), Cantidad = 1, Extra = false });
                return null;
            }, "Se renovó la membresía y se registró el pago.")) Reload();
        }
        void Profile(Socio m)
        {
            if (m == null) return;
            var fields = Fields();
            Field(fields,"Tipo de membresía",LabelOf(m.Plan,10),0,0,false);
            Field(fields,"Vencimiento",LabelOf(m.Vencimiento.ToString("d MMM yyyy",Spanish),10),0,1,false);
            Field(fields,"Cédula",LabelOf(m.Cedula ?? "—",10),1,0,false);
            Field(fields,"Teléfono / WhatsApp",LabelOf(m.Telefono ?? "—",10),1,1,false);
            Field(fields,"Correo electrónico",LabelOf(m.Correo ?? "—",10),2);
            Field(fields,"Descripción de la persona",LabelOf(m.Descripcion ?? "—",10),3);
            Dialog(this,m.Nombre,m.Estado,fields,"Cerrar",() => null);
        }
        void Reminder(Socio m)
        {
            var fields = Fields();
            var note = new TextBox { Multiline = true, Height = 85, Text = "Hola, " + m.Nombre + ". La fecha de vencimiento de tu membresía es el " + m.Vencimiento.ToString("d MMM yyyy",Spanish) + ". El monto de renovación es " + Demo.Moneda(Price(m)) + "." };
            Field(fields,"Mensaje",note,0);
            Dialog(this,"Recordar cobro",m.Telefono,fields,"Copiar mensaje",delegate {
                if (String.IsNullOrWhiteSpace(note.Text)) return "Escribe el mensaje del recordatorio.";
                try { Clipboard.SetText(note.Text); return null; }
                catch (ExternalException) { return "El portapapeles está ocupado. Vuelve a intentarlo."; }
            }, "El mensaje se copió al portapapeles.");
        }
    }
}
