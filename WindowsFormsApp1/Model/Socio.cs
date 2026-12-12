using System;
using System.Collections.Generic;

namespace WindowsFormsApp1.Model
{
    public class Socio
    {
        public string Nombre, Cedula, Telefono, Correo, Descripcion, Plan, NombreFamilia;
        public DateTime Nacimiento;
        public DateTime? FechaIngreso;
        public Socio TitularFamilia;
        internal string PlanIndividualAnterior;
        internal DateTime? ReactivadoEl, UltimoPagoDeMembresia;
        public List<string> Integrantes = new List<string>();
        DateTime vencimiento;
        public DateTime Vencimiento
        {
            get { return TitularFamilia == null ? vencimiento : TitularFamilia.Vencimiento; }
            set { vencimiento = value; }
        }
        public string Estado
        {
            get
            {
                if (Desactivado) return "Desactivada";
                int dias = (Vencimiento.Date - DateTime.Today).Days;
                return dias < 0 ? "Vencida" : dias <= 7 ? "Por vencer" : "Activa";
            }
        }
        public bool Desactivado
        {
            get
            {
                var holder = TitularFamilia ?? this;
                DateTime inicio = holder.ReactivadoEl > holder.Vencimiento.Date
                    ? holder.ReactivadoEl.Value : holder.Vencimiento.Date;
                DateTime hoy = DateTime.Today;
                return inicio < hoy && inicio.AddMonths(2) <= hoy;
            }
        }
        public override string ToString() { return Nombre; }
    }
}
