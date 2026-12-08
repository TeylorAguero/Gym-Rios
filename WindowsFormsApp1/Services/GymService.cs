using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using WindowsFormsApp1.Model;
using WindowsFormsApp1.Repository;

namespace WindowsFormsApp1.Services
{
    internal sealed class GymService
    {
        const string FamilyPlan = "Plan familiar";
        readonly DemoRepository repository;

        public GymService(DemoRepository repository)
        {
            this.repository = repository;
            Socios = repository.Socios.AsReadOnly();
            Pagos = repository.Pagos.AsReadOnly();
            Entradas = repository.Entradas.AsReadOnly();
        }

        public IReadOnlyList<Socio> Socios { get; }
        public IReadOnlyList<Pago> Pagos { get; }
        public IReadOnlyList<Asistencia> Entradas { get; }
        public PaymentReminderService PaymentReminders { get; } = new PaymentReminderService();

        public int FamilyPricePerPerson { get { return GetPlanPrice(FamilyPlan); } }

        public string AddMember(Socio member, IReadOnlyList<Socio> newMembers)
        {
            var ids = new HashSet<string>(Socios.Select(m => m.Cedula), StringComparer.OrdinalIgnoreCase);
            string error = ValidateMember(member, ids) ?? ValidateNewFamilyMembers(newMembers, ids);
            if (error != null) return error;

            var holder = member.TitularFamilia;
            if (member.Plan == FamilyPlan)
            {
                int size = 1 + newMembers.Count + (holder == null ? 0 : GetFamilySize(holder));
                if (GetFamilyPrice(size) > Int32.MaxValue)
                    return "El total familiar supera el monto admitido.";
            }

            member.Vencimiento = DateTime.Today.AddMonths(1);
            foreach (var relative in newMembers)
            {
                relative.Plan = member.Plan;
                relative.TitularFamilia = holder ?? member;
            }
            repository.Socios.Add(member);
            repository.Socios.AddRange(newMembers);
            return null;
        }

        static string ValidateMember(Socio member, HashSet<string> ids)
        {
            if (String.IsNullOrWhiteSpace(member.Nombre)) return "Ingresa el nombre completo.";
            if (!String.IsNullOrWhiteSpace(member.Cedula) && !ids.Add(member.Cedula))
                return "Ya existe un socio con esta cédula.";
            if (!String.IsNullOrWhiteSpace(member.Correo))
            {
                try
                {
                    if (new MailAddress(member.Correo).Address != member.Correo) return "Revisa el correo electrónico.";
                }
                catch (FormatException) { return "Revisa el correo electrónico."; }
            }

            return null;
        }

        static string ValidateNewFamilyMembers(IReadOnlyList<Socio> newMembers, HashSet<string> ids)
        {
            for (int i = 0; i < newMembers.Count; i++)
            {
                string error = ValidateMember(newMembers[i], ids);
                if (error != null) return "Integrante " + (i + 1) + ". " + error;
            }
            return null;
        }

        public string UpdateMember(Socio member, Socio edited)
        {
            var ids = new HashSet<string>(Socios.Where(m => m != member).Select(m => m.Cedula), StringComparer.OrdinalIgnoreCase);
            string error = ValidateMember(edited, ids);
            if (error != null) return error;
            if (edited.Plan != member.Plan &&
                (member.Plan == FamilyPlan || edited.Plan == FamilyPlan || !repository.Precios.ContainsKey(edited.Plan)))
                return "Elige un tipo de membresía individual válido.";

            ApplyMemberDetails(member, edited);
            return null;
        }

        static void ApplyMemberDetails(Socio member, Socio edited)
        {
            member.Nombre = edited.Nombre;
            member.Cedula = edited.Cedula;
            member.Telefono = edited.Telefono;
            member.Correo = edited.Correo;
            member.Descripcion = edited.Descripcion;
            member.Nacimiento = edited.Nacimiento;
            member.FechaIngreso = edited.FechaIngreso;
            member.Plan = edited.Plan;
            if (member.Plan == FamilyPlan && member.TitularFamilia == null)
                member.NombreFamilia = edited.NombreFamilia;
        }

        public IEnumerable<Socio> FamilyCandidates(Socio holder)
        {
            return Socios.Where(m => m.TitularFamilia == holder || (m.TitularFamilia == null && m.Plan != FamilyPlan));
        }

        public string UpdateFamily(Socio holder, Socio edited, IReadOnlyList<Socio> members,
            IReadOnlyList<Socio> newMembers, IReadOnlyList<string> legacyNames)
        {
            if (holder.Plan != FamilyPlan || holder.TitularFamilia != null || edited.Plan != FamilyPlan)
                return "Edita la familia desde el perfil de su titular.";
            var selected = new HashSet<Socio>(members);
            if (selected.Count != members.Count || !selected.IsSubsetOf(FamilyCandidates(holder)))
                return "Selecciona integrantes disponibles para esta familia.";

            var ids = new HashSet<string>(Socios.Where(m => m != holder).Select(m => m.Cedula), StringComparer.OrdinalIgnoreCase);
            string error = ValidateMember(edited, ids) ?? ValidateNewFamilyMembers(newMembers, ids);
            if (error != null) return error;
            if (GetFamilyPrice(1 + members.Count + newMembers.Count + legacyNames.Count) > Int32.MaxValue)
                return "El total familiar supera el monto admitido.";

            ApplyMemberDetails(holder, edited);
            foreach (var relative in Socios.Where(m => m.TitularFamilia == holder && !selected.Contains(m)))
            {
                relative.Vencimiento = holder.Vencimiento;
                relative.Plan = relative.PlanIndividualAnterior ?? "Cliente normal";
                relative.PlanIndividualAnterior = null;
                relative.TitularFamilia = null;
            }
            foreach (var relative in members.Where(m => m.TitularFamilia == null))
            {
                relative.PlanIndividualAnterior = relative.Plan;
                relative.Plan = FamilyPlan;
                relative.TitularFamilia = holder;
            }
            foreach (var relative in newMembers)
            {
                relative.Plan = FamilyPlan;
                relative.TitularFamilia = holder;
            }
            holder.Integrantes = legacyNames.ToList();
            repository.Socios.AddRange(newMembers);
            return null;
        }

        public IEnumerable<string> FamilyMemberNames(Socio holder)
        {
            return holder.Integrantes.Concat(Socios.Where(m => m.TitularFamilia == holder).Select(m => m.Nombre));
        }

        public int GetPlanPrice(string plan)
        {
            return repository.Precios[plan];
        }

        public int GetRenewalPrice(Socio member)
        {
            var holder = member.TitularFamilia ?? member;
            return holder.Plan == FamilyPlan ? (int)GetFamilyPrice(GetFamilySize(holder)) : GetPlanPrice(holder.Plan);
        }

        public int GetFamilySize(Socio holder)
        {
            return 1 + FamilyMemberNames(holder).Count();
        }

        public long GetFamilyPrice(int size)
        {
            return (long)FamilyPricePerPerson * size;
        }

        public string UpdatePlanPrices(IReadOnlyDictionary<string, int> prices)
        {
            if (prices.Any(price => price.Value <= 0 || !repository.Precios.ContainsKey(price.Key)))
                return "Ingresa precios válidos para los planes.";

            int familyPrice;
            if (prices.TryGetValue(FamilyPlan, out familyPrice))
            {
                int maxPeople = Socios.Where(m => m.Plan == FamilyPlan && m.TitularFamilia == null)
                    .Select(GetFamilySize).DefaultIfEmpty(1).Max();
                if ((long)familyPrice * maxPeople > Int32.MaxValue)
                    return "El total familiar supera el monto admitido.";
            }

            foreach (var price in prices)
                repository.Precios[price.Key] = price.Value;
            return null;
        }

        public void RenewMembership(Socio member, string method)
        {
            member = member.TitularFamilia ?? member;
            DateTime today = DateTime.Today;
            var payment = new Pago {
                Socio = member, Concepto = member.Plan, Metodo = method, Fecha = today, Precio = GetRenewalPrice(member)
            };
            ApplyRenewal(member, today);
            repository.Pagos.Add(payment);
        }

        static void ApplyRenewal(Socio member, DateTime date)
        {
            DateTime start = member.Vencimiento.Date < date ? date : member.Vencimiento.Date;
            member.Vencimiento = start.AddMonths(1);
            member.UltimoPagoDeMembresia = date;
            member.ReactivadoEl = null;
        }

        public void ReactivateMember(Socio member)
        {
            var holder = member.TitularFamilia ?? member;
            if (holder.Desactivado) holder.ReactivadoEl = DateTime.Today;
        }

        public string RegisterAttendance(Socio member, DateTime when)
        {
            if (member.Desactivado) return "Reactiva la membresía antes de registrar la entrada.";
            repository.Entradas.Add(new Asistencia { Socio = member, Fecha = when });
            return null;
        }

        public string RegisterPayment(Pago payment)
        {
            if ((long)payment.Precio * payment.Cantidad + Pagos.Sum(p => (long)p.Total) > Int32.MaxValue)
                return "El monto excede el límite de registro.";

            if (!payment.Extra && payment.Socio != null && payment.Fecha.Date <= DateTime.Today)
            {
                var holder = payment.Socio.TitularFamilia ?? payment.Socio;
                DateTime date = payment.Fecha.Date;
                if (date.AddMonths(1) >= holder.Vencimiento.Date &&
                    (!holder.UltimoPagoDeMembresia.HasValue || date > holder.UltimoPagoDeMembresia.Value) &&
                    payment.Total >= GetRenewalPrice(holder))
                    ApplyRenewal(holder, date);
            }
            repository.Pagos.Add(payment);
            return null;
        }
    }
}
