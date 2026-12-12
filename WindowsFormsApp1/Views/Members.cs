using WindowsFormsApp1.Model;
using WindowsFormsApp1.Services;
using WindowsFormsApp1.Views.Components;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WindowsFormsApp1.Views
{
    internal sealed class Members : BufferedView, ISearchableView
    {
        const string ReactivationColumn = "Reactivar";
        static readonly Color ReactivationBlue = Color.FromArgb(29, 78, 216);
        static readonly Color ReactivationHover = Color.FromArgb(30, 64, 175);
        static readonly Color Red = Color.FromArgb(185, 28, 28), Ink = Color.FromArgb(17, 24, 39), Muted = Color.FromArgb(107, 114, 128);
        static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-CR");
        readonly GymService service;
        readonly TextBox search = new TextBox { BackColor = ViewColors.Input };
        readonly ComboBox state = Options("Todos los estados", "Activa", "Por vencer", "Vencida", "Desactivada");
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
            var combo = new ComboBox { BackColor = ViewColors.Input, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Standard };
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

        public Members(GymService service, bool memberships, string query, bool expiring)
        {
            this.service = service;
            Dock = DockStyle.Fill;
            AutoScroll = true;
            Font = new Font("Segoe UI", 9);
            BackColor = ViewColors.Surface;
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
                if (memberships) Renew(); else if (NewMember(this, service)) Reload();
            }));
            sheet.BackColor = ViewColors.Surface;
            sheet.Padding = new Padding(16);
            sheet.Resize += delegate { Round(sheet, 10); };
            root.Controls.Add(sheet);
            var filters = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 12) };
            Hint(search, "Buscar socio o familia");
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
            DateTime displayedDate = DateTime.Today;
            var refresh = new Timer { Interval = 60000 };
            refresh.Tick += delegate {
                if (displayedDate == DateTime.Today) return;
                displayedDate = DateTime.Today;
                Reload();
            };
            Disposed += delegate { refresh.Dispose(); };
            refresh.Start();
        }

        DataGridView Grid(bool family)
        {
            sheet.Controls.Add(LabelOf(family ? "Planes familiares" : "Socios individuales", 13, true));
            var grid = new DataGridView { Dock = DockStyle.Top, BackgroundColor = ViewColors.Surface, BorderStyle = BorderStyle.None, GridColor = ViewColors.Border, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, RowHeadersVisible = false, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, EnableHeadersVisualStyles = false, ColumnHeadersHeight = 38, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Margin = new Padding(0,6,0,18), AccessibleName = family ? "Planes familiares" : "Socios individuales" };
            grid.ColumnHeadersDefaultCellStyle.BackColor = ViewColors.Secondary;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Muted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = grid.ColumnHeadersDefaultCellStyle.ForeColor;
            grid.DefaultCellStyle.BackColor = ViewColors.Surface;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(252,245,245);
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.RowTemplate.Height = 48;
            string[] headers = family
                ? new[] { "Familia", "Titular", "Integrantes", "Vencimiento", "Antigüedad", "Tiempo restante", "Estado", "Total familiar", "Recordatorio" }
                : new[] { "Socio", "Tipo de membresía", "Vencimiento", "Antigüedad", "Tiempo restante", "Estado", "Monto", "Recordatorio" };
            foreach (string h in headers)
            {
                grid.Columns.Add(h, h);
                var col = grid.Columns[h];
                col.SortMode = DataGridViewColumnSortMode.NotSortable;
                col.MinimumWidth = h == "Titular" || h == "Socio" ? 156 : h == "Recordatorio" ? 112 : 85;
            }
            grid.Columns.Add(new DataGridViewTextBoxColumn {
                Name = ReactivationColumn, HeaderText = "Reactivación", SortMode = DataGridViewColumnSortMode.NotSortable,
                MinimumWidth = 95, Visible = false
            });
            grid.CellContentClick += delegate(object sender, DataGridViewCellEventArgs e) {
                if (e.RowIndex < 0 || e.ColumnIndex != grid.Columns[ReactivationColumn].Index) return;
                var member = grid.Rows[e.RowIndex].Tag as Socio;
                if (member != null && member.Desactivado) Reactivate(member);
            };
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
                    if (column == "Integrantes" && Convert.ToString(grid[e.ColumnIndex,e.RowIndex].Value) != "—")
                        tip = "Ver integrantes: " + grid[e.ColumnIndex,e.RowIndex].Value;
                }
                var cell = grid.GetCellDisplayRectangle(e.ColumnIndex,e.RowIndex,true);
                tips.ShowAt(grid,tip,new Point(cell.Left + 4,cell.Bottom));
            };
            grid.MouseLeave += (s,e) => tips.ShowAt(grid,null,Point.Empty);
            grid.CellPainting += PaintCell;
            grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e) {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string column = grid.Columns[e.ColumnIndex].Name;
                if (column != "Recordatorio" && column != "Titular" && column != "Socio" && column != "Integrantes" && column != ReactivationColumn)
                    Profile(grid.Rows[e.RowIndex].Tag as Socio);
            };
            grid.CellClick += delegate(object s, DataGridViewCellEventArgs e) {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                var member = grid.Rows[e.RowIndex].Tag as Socio;
                if (member == null) return;
                string col = grid.Columns[e.ColumnIndex].Name;
                if (col == "Recordatorio")
                    ReviewReminder(member);
                if (col == "Titular" || col == "Socio") Profile(member);
                if (col == "Integrantes") ChooseFamilyMember(member);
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
        static string Tenure(DateTime? joined)
        {
            if (!joined.HasValue) return "Sin registrar";
            DateTime start = joined.Value.Date;
            DateTime today = DateTime.Today;
            if (start >= today) return "Hoy";

            int months = (today.Year - start.Year) * 12 + today.Month - start.Month;
            if (start.AddMonths(months) > today) months--;
            if (months >= 12)
            {
                int years = months / 12;
                int remainingMonths = months % 12;
                string tenure = years + (years == 1 ? " año" : " años");
                if (remainingMonths > 0) tenure += " y " + remainingMonths + (remainingMonths == 1 ? " mes" : " meses");
                return tenure;
            }
            if (months > 0) return months + (months == 1 ? " mes" : " meses");
            int days = (today - start).Days;
            return days + (days == 1 ? " día" : " días");
        }

        static string FamilyName(Socio holder)
        {
            return String.IsNullOrWhiteSpace(holder.NombreFamilia) ? "Familia de " + holder.Nombre : holder.NombreFamilia;
        }

        void Reload()
        {
            families.Rows.Clear();
            individuals.Rows.Clear();
            foreach (var m in service.Socios.Where(x => x.TitularFamilia == null).OrderBy(x => x.Nombre, StringComparer.CurrentCultureIgnoreCase))
            {
                string due = m.Vencimiento.ToString("d MMM yyyy", Spanish).Replace(".", "");
                bool family = m.Plan == "Plan familiar";
                var grid = family ? families : individuals;
                string familyMembers = family ? String.Join(", ", service.FamilyMemberNames(m)) : "";
                string tenure = Tenure(m.FechaIngreso);
                object[] row = family
                    ? new object[] { FamilyName(m), m.Nombre, familyMembers.Length == 0 ? "—" : familyMembers, due, tenure, Remaining(m), m.Estado, DisplayFormat.Moneda(service.GetRenewalPrice(m)), "Recordar cobro" }
                    : new object[] { m.Nombre, m.Plan, due, tenure, Remaining(m), m.Estado, DisplayFormat.Moneda(service.GetRenewalPrice(m)), "Recordar cobro" };
                var added = grid.Rows[grid.Rows.Add(row)];
                added.Tag = m;
                if (m.Desactivado)
                    added.Cells[ReactivationColumn] = new DataGridViewButtonCell { Value = "Reactivar", FlatStyle = FlatStyle.Flat };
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
                    bool showReactivation = false;
                    for (int i = 0; i < grid.Rows.Count - 1; i++)
                    {
                        var row = grid.Rows[i];
                        var m = (Socio)row.Tag;
                        bool match = (state.SelectedIndex <= 0 || m.Estado == state.Text)
                            && (plan.SelectedIndex <= 0 || m.Plan == plan.Text)
                            && (term.Length == 0 || new[] { m.Nombre, m.Cedula, Convert.ToString(row.Cells[0].Value), grid == families ? Convert.ToString(row.Cells["Integrantes"].Value) : "" }
                                .Any(value => Spanish.CompareInfo.IndexOf(value ?? "", term, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0));
                        if (row.Visible != match) row.Visible = match;
                        if (match)
                        {
                            visible++;
                            showReactivation |= m.Desactivado;
                        }
                    }
                    grid.Rows[grid.Rows.Count-1].Visible = visible == 0;
                    grid.Columns[ReactivationColumn].Visible = showReactivation;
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
                var variant = status == "Activa" ? BadgeVariant.Success : status == "Por vencer" ? BadgeVariant.Warning : BadgeVariant.Danger;
                var cell = e.CellBounds;
                int width = Math.Min(cell.Width-6,TextRenderer.MeasureText(status,e.CellStyle.Font).Width+12);
                BadgeRenderer.DrawBadge(e.Graphics,new Rectangle(cell.X+3,cell.Y+(cell.Height-24)/2,width,24),status,e.CellStyle.Font,variant);
                e.Handled = true;
                return;
            }
            bool reactivation = column == ReactivationColumn && e.Value != null;
            if (column != "Socio" && column != "Titular" && column != "Recordatorio" && !reactivation) return;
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
                using (var fill = new SolidBrush(reactivation ? ReactivationBlue : ViewColors.Input))
                using (var pen = new Pen(reactivation ? ReactivationBlue : ViewColors.Border)) { g.FillPath(fill,path); g.DrawPath(pen,path); }
                TextRenderer.DrawText(g,value,grid.Font,r,reactivation ? Color.White : Ink,center);
            }
            g.Restore(prior);
            if (reactivation) e.Paint(e.ClipBounds, DataGridViewPaintParts.Focus);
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
            if (input is TextBox || input is ComboBox || input is NumericUpDown)
                input.BackColor = ViewColors.Input;
            wrapper.Controls.Add(input);
            fields.Controls.Add(wrapper,column,row);
            if (wide) fields.SetColumnSpan(wrapper,2);
        }

        public static bool Dialog(IWin32Window owner, string title, string subtitle, Control fields, string submit,
            Func<string> validateAndSave, string success = null, bool resizeWithContent = false, Control[] footerActions = null)
        {
            var control = owner as Control;
            var host = control == null ? null : control.FindForm();
            using (var dialog = new HostedDialog { Text = title, FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, Font = new Font("Segoe UI",10), BackColor = ViewColors.Surface, AutoScaleMode = AutoScaleMode.Font })
            {
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(24) };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                dialog.Controls.Add(layout);
                var header = Stack();
                var head = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
                head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                head.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                head.Controls.Add(LabelOf(title,18,true),0,0);
                var close = ActionButton("×", false, null);
                close.DialogResult = DialogResult.Cancel;
                close.AccessibleName = "Cerrar";
                head.Controls.Add(close,1,0);
                header.Controls.Add(head);
                if (!String.IsNullOrEmpty(subtitle)) header.Controls.Add(LabelOf(subtitle,9));
                layout.Controls.Add(header, 0, 0);
                var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
                var body = Stack();
                fields.Margin = new Padding(0,12,0,4);
                body.Controls.Add(fields);
                viewport.Controls.Add(body);
                layout.Controls.Add(viewport, 0, 1);
                var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = false, FlowDirection = FlowDirection.RightToLeft };
                if (submit != null)
                {
                    var ok = ActionButton(submit, true, delegate {
                        string error = validateAndSave();
                        if (String.IsNullOrEmpty(error)) dialog.DialogResult = DialogResult.OK;
                        else ToastNotification.Show(dialog, title, error, ToastType.Warning);
                    });
                    buttons.Controls.Add(ok);
                    dialog.AcceptButton = ok;
                }
                if (footerActions != null) buttons.Controls.AddRange(footerActions);
                var cancel = ActionButton(submit == null ? "Cerrar" : "Cancelar", false, null);
                cancel.DialogResult = DialogResult.Cancel;
                buttons.Controls.Add(cancel);
                layout.Controls.Add(buttons, 0, 2);
                dialog.CancelButton = cancel;
                var area = host == null ? Screen.PrimaryScreen.WorkingArea : Screen.FromControl(host).WorkingArea;
                Action fit = delegate {
                    int width = Math.Min(520, area.Width);
                    var available = new Size(Math.Max(1, width - layout.Padding.Horizontal), 0);
                    int height = layout.Padding.Vertical + header.GetPreferredSize(available).Height
                        + body.GetPreferredSize(available).Height + buttons.GetPreferredSize(available).Height + buttons.Margin.Vertical;
                    var size = new Size(width, Math.Min(Math.Max(1, area.Height - 32), height));
                    if (dialog.ClientSize != size) dialog.ClientSize = size;
                    if (dialog.Visible) dialog.Top = Math.Max(area.Top, Math.Min(dialog.Top, area.Bottom - dialog.Height));
                };
                fit();
                if (resizeWithContent) body.SizeChanged += delegate {
                    if (dialog.Visible && dialog.DialogResult == DialogResult.None) fit();
                };
                if (ModalHost.ShowModal(host,dialog) != DialogResult.OK) return false;
                if (success != null) ToastNotification.Show(host,title,success,ToastType.Success);
                return true;
            }
        }

        sealed class MemberFields
        {
            public readonly TextBox Name = new TextBox();
            readonly TextBox id = new TextBox(), phone = new TextBox(), email = new TextBox();
            readonly TextBox description = new TextBox { Multiline = true, Height = 54, ScrollBars = ScrollBars.Vertical };
            readonly DateTimePicker birth = new DateTimePicker {
                Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", ShowCheckBox = true, MaxDate = DateTime.Today, Checked = false
            };
            readonly DateTimePicker joined = new DateTimePicker {
                Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy", MaxDate = DateTime.Today, Value = DateTime.Today
            };
            readonly DateTime defaultJoinDate;

            public bool HasName { get { return !String.IsNullOrWhiteSpace(Name.Text); } }

            public bool HasData
            {
                get
                {
                    return HasName || !String.IsNullOrWhiteSpace(id.Text) || !String.IsNullOrWhiteSpace(phone.Text) ||
                        !String.IsNullOrWhiteSpace(email.Text) || !String.IsNullOrWhiteSpace(description.Text) ||
                        birth.Checked || joined.Value.Date != defaultJoinDate;
                }
            }

            public MemberFields(TableLayoutPanel fields, Socio existing = null)
            {
                defaultJoinDate = joined.Value.Date;
                Hint(phone, "8888-8888");
                Field(fields, "Nombre completo", Name, 0);
                Field(fields, "Cédula", id, 1, 0, false);
                Field(fields, "Fecha de nacimiento", birth, 1, 1, false);
                Field(fields, "Teléfono / WhatsApp", phone, 2, 0, false);
                Field(fields, "Correo electrónico", email, 2, 1, false);
                Field(fields, "Fecha de ingreso", joined, 3, 0, false);
                Field(fields, "Descripción de la persona", description, 4);
                if (existing == null) return;

                Name.Text = existing.Nombre;
                id.Text = existing.Cedula;
                phone.Text = existing.Telefono;
                email.Text = existing.Correo;
                description.Text = existing.Descripcion;
                if (existing.Nacimiento != DateTime.MinValue) birth.Value = existing.Nacimiento;
                birth.Checked = existing.Nacimiento != DateTime.MinValue;
                joined.ShowCheckBox = true;
                if (existing.FechaIngreso.HasValue) joined.Value = existing.FechaIngreso.Value;
                joined.Checked = existing.FechaIngreso.HasValue;
            }

            public Socio Read()
            {
                return new Socio {
                    Nombre = Name.Text.Trim(), Cedula = id.Text.Trim(), Telefono = phone.Text.Trim(),
                    Correo = email.Text.Trim(), Descripcion = description.Text.Trim(),
                    Nacimiento = birth.Checked ? birth.Value.Date : DateTime.MinValue,
                    FechaIngreso = !joined.ShowCheckBox || joined.Checked ? (DateTime?)joined.Value.Date : null
                };
            }
        }

        static void AddMemberCard(Control container, List<MemberFields> members, Action updateTotal)
        {
            var fields = Fields();
            fields.Dock = DockStyle.Top;
            var inputs = new MemberFields(fields);
            var card = new GroupBox {
                Text = "Integrante", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Padding = new Padding(12)
            };
            var remove = ActionButton("Quitar integrante", false, delegate {
                members.Remove(inputs);
                card.Dispose();
                updateTotal();
            });
            fields.Controls.Add(remove, 0, 5);
            fields.SetColumnSpan(remove, 2);
            card.Controls.Add(fields);
            members.Add(inputs);
            inputs.Name.TextChanged += delegate { updateTotal(); };
            container.Controls.Add(card);
            updateTotal();
            inputs.Name.Focus();
        }

        static string FamilyTotal(GymService service, int size)
        {
            return size + (size == 1 ? " persona" : " personas") + " × " +
                DisplayFormat.Moneda(service.FamilyPricePerPerson) + " = " + DisplayFormat.Moneda(service.GetFamilyPrice(size));
        }

        public static bool NewMember(IWin32Window owner, GymService service)
        {
            var form = Fields();
            var memberFields = new MemberFields(form);
            var kind = Options("Cliente normal","Cliente fiel","Estudiante","Plan familiar");
            var holders = service.Socios.Where(m => m.Plan == "Plan familiar" && m.TitularFamilia == null)
                .OrderBy(FamilyName).ToList();
            var family = Options(new[] { "Este socio es el titular" }.Concat(holders.Select(m => FamilyName(m) + " · " + m.Nombre)).ToArray());
            var familyName = new TextBox();
            Hint(familyName, "Familia Mora");
            var memberInputs = new List<MemberFields>();
            var familyFields = Fields();
            var familyMembers = Stack();
            var familyTotal = LabelOf("", 9, true);
            Action updateTotal = delegate {
                int existingMembers = family.SelectedIndex == 0 ? 0 : service.GetFamilySize(holders[family.SelectedIndex - 1]);
                familyTotal.Text = FamilyTotal(service, existingMembers + 1 + memberInputs.Count(input => input.HasName));
            };
            familyFields.Dock = DockStyle.Top;
            Field(familyFields, "Nombre de la familia", familyName, 0);
            familyFields.Controls.Add(familyMembers, 0, 1);
            familyFields.SetColumnSpan(familyMembers, 2);
            var addMember = ActionButton("Añadir integrante", false, delegate {
                AddMemberCard(familyMembers, memberInputs, updateTotal);
            });
            familyFields.Controls.Add(addMember, 0, 2);
            var familyDetails = new GroupBox { Text = "Datos de la familia", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top, Padding = new Padding(12) };
            familyDetails.Controls.Add(familyFields);
            var familySection = Fields();
            familySection.Visible = false;
            Field(familySection, "Familia", family, 0);
            familySection.Controls.Add(familyDetails, 0, 1);
            familySection.SetColumnSpan(familyDetails, 2);
            familySection.Controls.Add(familyTotal, 0, 2);
            familySection.SetColumnSpan(familyTotal, 2);
            kind.SelectedIndexChanged += delegate { familySection.Visible = kind.Text == "Plan familiar"; };
            family.SelectedIndexChanged += delegate {
                familyName.Parent.Visible = family.SelectedIndex == 0;
                updateTotal();
            };
            updateTotal();
            Field(form,"Tipo de membresía",kind,5);
            form.Controls.Add(familySection, 0, 6);
            form.SetColumnSpan(familySection, 2);
            return Dialog(owner,"Nuevo socio",null,form,"Agregar socio",delegate {
                bool isFamily = kind.Text == "Plan familiar";
                var holder = isFamily && family.SelectedIndex > 0 ? holders[family.SelectedIndex - 1] : null;
                bool newFamily = isFamily && holder == null;
                var newMembers = isFamily ? memberInputs.Where(input => input.HasData).Select(input => input.Read()).ToArray() : Array.Empty<Socio>();
                var member = memberFields.Read();
                member.Plan = kind.Text;
                member.TitularFamilia = holder;
                member.NombreFamilia = newFamily ? familyName.Text.Trim() : null;
                if (member.Nombre.Length == 0) memberFields.Name.Focus();
                return service.AddMember(member, newMembers);
            }, "Se agregó el socio.", resizeWithContent: true);
        }

        void Prices()
        {
            var fields = Fields();
            string[] plans = {"Cliente fiel","Estudiante","Plan familiar","Cliente normal"};
            var inputs = new List<NumericUpDown>();
            for (int i = 0; i < plans.Length; i++)
            {
                var n = new NumericUpDown { Minimum = 1, Maximum = Int32.MaxValue, Value = service.GetPlanPrice(plans[i]) };
                inputs.Add(n);
                Field(fields,plans[i] == "Plan familiar" ? "Plan familiar (por persona)" : plans[i],n,i/2,i%2,false);
            }
            if (Dialog(this,"Precios de los planes","Ingresa los precios mensuales en colones.",fields,"Guardar precios",delegate {
                var prices = plans.Select((planName, index) => new { planName, price = Decimal.ToInt32(inputs[index].Value) })
                    .ToDictionary(entry => entry.planName, entry => entry.price);
                return service.UpdatePlanPrices(prices);
            }, "Se actualizaron los precios de los planes.")) Reload();
        }

        void ReviewReminder(Socio member)
        {
            member = member.TitularFamilia ?? member;
            var reminders = service.PaymentReminders;
            var messages = reminders.GetMessages();
            var owner = FindForm();
            string due = member.Vencimiento.ToString("d MMM yyyy", Spanish);
            string amount = DisplayFormat.Moneda(service.GetRenewalPrice(member));
            var fields = Fields();
            var subject = new TextBox { Text = messages.EmailSubject };
            var body = new TextBox { Text = messages.EmailBody, Multiline = true, Height = 100, ScrollBars = ScrollBars.Vertical };
            var whatsappBody = new TextBox { Text = messages.WhatsAppBody, Multiline = true, Height = 87, ScrollBars = ScrollBars.Vertical };
            var emailPreview = new TextBox { ReadOnly = true, Multiline = true, Height = 94, ScrollBars = ScrollBars.Vertical };
            var whatsappPreview = new TextBox { ReadOnly = true, Multiline = true, Height = 94, ScrollBars = ScrollBars.Vertical };
            var saveDefault = new CheckBox { Text = "Usar estos textos como predeterminados", AutoSize = true };
            Field(fields, "Correo", ProfileValue(member.Correo), 0, 0, false);
            Field(fields, "WhatsApp", ProfileValue(member.Telefono), 0, 1, false);
            Field(fields, "Vista previa del correo", emailPreview, 1);
            Field(fields, "Vista previa de WhatsApp", whatsappPreview, 2);
            Field(fields, "Asunto del correo", subject, 3);
            Field(fields, "Mensaje del correo", body, 4);
            Field(fields, "Mensaje de WhatsApp", whatsappBody, 5);
            fields.Controls.Add(saveDefault, 0, 6);
            fields.SetColumnSpan(saveDefault, 2);

            Func<ReminderMessages> read = () => new ReminderMessages {
                EmailSubject = subject.Text.Trim(), EmailBody = body.Text.Trim(),
                WhatsAppBody = whatsappBody.Text.Trim()
            };
            Action updatePreview = delegate {
                var draft = read();
                string renderedSubject = ReminderMessages.Render(draft.EmailSubject, member.Nombre, due, amount);
                string renderedBody = ReminderMessages.Render(draft.EmailBody, member.Nombre, due, amount);
                emailPreview.Text = renderedSubject + Environment.NewLine + Environment.NewLine + renderedBody;
                whatsappPreview.Text = ReminderMessages.Render(draft.WhatsAppBody, member.Nombre, due, amount);
            };
            subject.TextChanged += delegate { updatePreview(); };
            body.TextChanged += delegate { updatePreview(); };
            whatsappBody.TextChanged += delegate { updatePreview(); };
            updatePreview();

            var email = ActionButton("Enviar correo", true, null);
            email.Click += async delegate {
                var dialog = email.FindForm();
                var draft = read();
                string error = saveDefault.Checked ? reminders.SaveMessages(draft) : null;
                if (error == null)
                {
                    email.Enabled = false;
                    try { error = await reminders.SendEmailAsync(member, due, amount, draft); }
                    finally { if (!email.IsDisposed) email.Enabled = true; }
                }
                ToastNotification.Show(dialog.IsDisposed || !dialog.Visible ? owner : dialog, "Recordar cobro",
                    error ?? "Correo aceptado para envío.", error == null ? ToastType.Success : ToastType.Warning);
            };
            var whatsapp = ActionButton("Abrir WhatsApp", false, null);
            whatsapp.Click += delegate {
                var draft = read();
                string error = saveDefault.Checked ? reminders.SaveMessages(draft) : null;
                if (error == null) error = reminders.OpenWhatsApp(member, due, amount, draft);
                if (error != null) ToastNotification.Show(whatsapp.FindForm(), "Recordar cobro", error, ToastType.Warning);
            };

            Dialog(this, "Recordar cobro", "Para " + member.Nombre + ". Puedes usar {nombre}, {vencimiento} y {monto}.",
                fields, null, null, footerActions: new Control[] { email, whatsapp });
        }

        void Renew()
        {
            if (service.Socios.Count == 0) { ToastNotification.Show(FindForm(),"Registrar renovación","Agrega un socio para registrar la renovación.",ToastType.Info); return; }
            var fields = Fields();
            var members = service.Socios.Where(m => m.TitularFamilia == null).OrderBy(m => m.Nombre).ToList();
            var member = Options(members.Select(m => m.Nombre).ToArray());
            var method = Options("SINPE Móvil","Efectivo","Transferencia bancaria");
            var amount = new TextBox { ReadOnly = true, Text = DisplayFormat.Moneda(service.GetRenewalPrice(members[0])) };
            member.SelectedIndexChanged += delegate { amount.Text = DisplayFormat.Moneda(service.GetRenewalPrice(members[member.SelectedIndex])); };
            Field(fields,"Socio",member,0);
            Field(fields,"Monto",amount,1,0,false);
            Field(fields,"Método",method,1,1,false);
            if (Dialog(this,"Registrar renovación","La renovación extiende un mes la membresía y registra el pago.",fields,"Registrar renovación",delegate {
                service.RenewMembership(members[member.SelectedIndex], method.Text);
                return null;
            }, "Se renovó la membresía y se registró el pago.")) Reload();
        }
        void Profile(Socio m)
        {
            if (m == null) return;
            var fields = Fields();
            Field(fields,"Tipo de membresía",LabelOf(m.Plan,10),0,0,false);
            Field(fields,"Estado",LabelOf(m.Estado,10),0,1,false);
            Field(fields,"Vencimiento",LabelOf(m.Vencimiento.ToString("d MMM yyyy",Spanish),10),1,0,false);
            Field(fields,"Antigüedad",LabelOf(Tenure(m.FechaIngreso),10),1,1,false);
            Field(fields,"Cédula",ProfileValue(m.Cedula),2,0,false);
            Field(fields,"Teléfono / WhatsApp",ProfileValue(m.Telefono),2,1,false);
            Field(fields,"Correo electrónico",ProfileValue(m.Correo),3,0,false);
            Field(fields,"Fecha de nacimiento",ProfileValue(m.Nacimiento == DateTime.MinValue ? null : m.Nacimiento.ToString("d MMM yyyy",Spanish)),3,1,false);
            Field(fields,"Descripción de la persona",ProfileValue(m.Descripcion),4);
            if (m.Plan == "Plan familiar")
            {
                var holder = m.TitularFamilia ?? m;
                Field(fields,"Familia",ProfileValue(FamilyName(holder)),5,0,false);
                Field(fields,"Titular del plan",ProfileValue(holder.Nombre),5,1,false);
                Field(fields,"Total familiar mensual",ProfileValue(DisplayFormat.Moneda(service.GetRenewalPrice(holder))),6);
            }
            bool reactivate = false;
            if (m.Desactivado)
            {
                var action = ActionButton(m.Plan == "Plan familiar" ? "Reactivar familia" : "Reactivar socio", true, null);
                action.BackColor = ReactivationBlue;
                action.HoverBackColor = ReactivationHover;
                action.Click += delegate {
                    reactivate = true;
                    action.FindForm().DialogResult = DialogResult.Cancel;
                };
                fields.Controls.Add(action, 0, 7);
                fields.SetColumnSpan(action, 2);
            }
            if (Dialog(this,m.Nombre,null,fields,"Editar socio",() => null))
                EditMember(m);
            else if (reactivate) Reactivate(m);
        }

        void Reactivate(Socio member)
        {
            service.ReactivateMember(member);
            Reload();
            ToastNotification.Show(FindForm(), "Reactivación", "Se habilitó la membresía. El saldo pendiente se mantiene.", ToastType.Success);
        }

        static Label ProfileValue(string value)
        {
            return LabelOf(String.IsNullOrWhiteSpace(value) ? "Sin registrar" : value, 10);
        }

        void ChooseFamilyMember(Socio holder)
        {
            var relatives = service.Socios.Where(m => m.TitularFamilia == holder).OrderBy(m => m.Nombre).ToList();
            if (relatives.Count == 0) return;
            var fields = Fields();
            var picker = Options(relatives.Select(m => m.Nombre).ToArray());
            Field(fields, "Integrante", picker, 0);
            Socio selected = null;
            if (Dialog(this, FamilyName(holder), null, fields, "Ver perfil", delegate {
                selected = relatives[picker.SelectedIndex];
                return null;
            })) Profile(selected);
        }

        void EditMember(Socio member)
        {
            var fields = Fields();
            var inputs = new MemberFields(fields, member);
            bool familyPlan = member.Plan == "Plan familiar";
            var kind = familyPlan ? Options(member.Plan) : Options("Cliente normal","Cliente fiel","Estudiante");
            kind.SelectedItem = member.Plan;
            kind.Enabled = !familyPlan;
            Field(fields, "Tipo de membresía", kind, 5);
            TextBox familyName = null;
            FamilyRoster roster = null;
            if (familyPlan && member.TitularFamilia == null)
            {
                familyName = new TextBox { Text = member.NombreFamilia ?? "" };
                Hint(familyName, FamilyName(member));
                Field(fields, "Nombre de la familia", familyName, 6);
                roster = new FamilyRoster(service, member);
                fields.Controls.Add(roster.Group, 0, 7);
                fields.SetColumnSpan(roster.Group, 2);
            }

            if (Dialog(this, "Editar socio", null, fields, "Guardar cambios", delegate {
                var edited = inputs.Read();
                edited.Plan = kind.Text;
                if (familyName != null) edited.NombreFamilia = familyName.Text.Trim();
                if (edited.Nombre.Length == 0) inputs.Name.Focus();
                return roster == null ? service.UpdateMember(member, edited) : roster.Save(edited);
            }, "Se guardaron los cambios.", resizeWithContent: roster != null)) Reload();
        }

        sealed class FamilyRoster
        {
            readonly GymService service;
            readonly Socio holder;
            readonly List<Socio> candidates, members;
            readonly List<string> legacyNames;
            readonly List<MemberFields> newMembers = new List<MemberFields>();
            readonly TableLayoutPanel existingRows = Stack(), newRows = Stack();
            readonly ComboBox picker = Options();
            readonly MorphLoaderButton link;
            readonly Label total = LabelOf("", 9, true);
            List<Socio> available;

            public GroupBox Group { get; }

            public FamilyRoster(GymService service, Socio holder)
            {
                this.service = service;
                this.holder = holder;
                candidates = service.FamilyCandidates(holder).OrderBy(m => m.Nombre).ToList();
                members = candidates.Where(m => m.TitularFamilia == holder).ToList();
                legacyNames = holder.Integrantes.ToList();

                var body = Fields();
                body.Dock = DockStyle.Top;
                body.Controls.Add(existingRows, 0, 0);
                body.SetColumnSpan(existingRows, 2);
                Field(body, "Socio existente", picker, 1, 0, false);
                link = ActionButton("Vincular socio", false, delegate {
                    var member = available[picker.SelectedIndex];
                    members.Add(member);
                    AddExistingRow(member.Nombre, () => members.Remove(member));
                    RefreshChoices();
                });
                body.Controls.Add(link, 1, 1);
                body.Controls.Add(newRows, 0, 2);
                body.SetColumnSpan(newRows, 2);
                body.Controls.Add(ActionButton("Añadir integrante", false, delegate {
                    AddMemberCard(newRows, newMembers, UpdateTotal);
                }), 0, 3);
                body.Controls.Add(total, 0, 4);
                body.SetColumnSpan(total, 2);
                Group = new GroupBox {
                    Text = "Integrantes de la familia", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Dock = DockStyle.Top, Padding = new Padding(12)
                };
                Group.Controls.Add(body);

                foreach (var member in members) AddExistingRow(member.Nombre, () => members.Remove(member));
                foreach (var name in legacyNames) AddExistingRow(name, () => legacyNames.Remove(name));
                RefreshChoices();
            }

            void AddExistingRow(string name, Action removeMember)
            {
                var row = Fields();
                row.ColumnStyles[0] = new ColumnStyle(SizeType.Percent, 100);
                row.ColumnStyles[1] = new ColumnStyle(SizeType.AutoSize);
                var label = LabelOf(name, 9, true);
                label.Anchor = AnchorStyles.Left;
                row.Controls.Add(label, 0, 0);
                var remove = ActionButton("Quitar", false, delegate {
                    removeMember();
                    row.Dispose();
                    RefreshChoices();
                });
                remove.AccessibleName = "Quitar a " + name;
                row.Controls.Add(remove, 1, 0);
                existingRows.Controls.Add(row);
            }

            void RefreshChoices()
            {
                available = candidates.Except(members).ToList();
                picker.Items.Clear();
                picker.Items.AddRange(available.Select(m => String.IsNullOrEmpty(m.Cedula) ? m.Nombre : m.Nombre + " · " + m.Cedula).ToArray());
                picker.Enabled = link.Enabled = available.Count != 0;
                if (picker.Enabled) picker.SelectedIndex = 0;
                UpdateTotal();
            }

            void UpdateTotal()
            {
                total.Text = FamilyTotal(service, 1 + members.Count + legacyNames.Count + newMembers.Count(input => input.HasName));
            }

            public string Save(Socio edited)
            {
                var draftsWithData = newMembers.Where(input => input.HasData).Select(input => input.Read()).ToArray();
                return service.UpdateFamily(holder, edited, members, draftsWithData, legacyNames);
            }
        }

    }
}
