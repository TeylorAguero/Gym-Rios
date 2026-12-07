using System;
using System.Collections.Generic;
using System.Globalization;

namespace WindowsFormsApp1
{
    public class Socio
    {
        public string Nombre, Cedula, Telefono, Correo, Descripcion, Plan;
        public DateTime Nacimiento, Vencimiento;
        public List<string> Integrantes = new List<string>();
        public string Estado
        {
            get
            {
                int dias = (Vencimiento.Date - DateTime.Today).Days;
                return dias < 0 ? "Vencida" : dias <= 7 ? "Por vencer" : "Activa";
            }
        }
        public override string ToString() { return Nombre; }
    }

    public class Pago
    {
        public Socio Socio;
        public string Concepto, Metodo;
        public DateTime Fecha;
        public int Cantidad = 1, Precio;
        public bool Extra;
        public int Total { get { return Cantidad * Precio; } }
    }

    public class Asistencia { public Socio Socio; public DateTime Fecha; }

    public class Demo
    {
        public readonly List<Socio> Socios = new List<Socio>();
        public readonly List<Pago> Pagos = new List<Pago>();
        public readonly List<Asistencia> Entradas = new List<Asistencia>();
        public readonly Dictionary<string,int> Precios = new Dictionary<string,int>
        {
            {"Cliente normal",16000},{"Cliente fiel",15000},{"Estudiante",14000},{"Plan familiar",14000}
        };
        public static string Moneda(int monto)
        {
            return "₡" + monto.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');
        }
        public Demo()
        {
            string[] nombres = {"Valeria Méndez","Adriana Vega","Diego Solís","Sofía Vargas","Daniel Rojas","Camila Mora","Emilio Soto","Lucía Salas","Gabriel Ruiz","Andrea Castro","Mateo Ríos","Ana Jiménez","Sebastián Cruz","María León","David Araya","Paula Cordero","Andrés Brenes","Laura Chaves","Luis Hidalgo","Isabel Núñez","Pablo Arias","Elena Alvarado","Carlos Molina","Natalia Acuña","Marco Villalobos"};
            string[] planes = {"Cliente normal","Plan familiar","Estudiante","Cliente fiel","Estudiante","Estudiante"};
            DateTime hoy = DateTime.Today;
            for (int i = 0; i < nombres.Length; i++)
                Socios.Add(new Socio { Nombre=nombres[i], Plan=i < planes.Length ? planes[i] : planes[2+i%4], Vencimiento=hoy.AddDays(i==0 ? 2 : i==1 ? 80 : i>=21 ? -(i-20) : 12+i), Nacimiento=new DateTime(1998,1,1) });
            for (int i=0; i<5; i++)
            {
                Socio socio = Socios[new[]{0,2,3,4,5}[i]];
                Pagos.Add(new Pago { Socio=socio, Concepto=socio.Plan, Metodo=i%2==0?"SINPE Móvil":"Efectivo", Precio=Precios[socio.Plan], Fecha=hoy.AddDays(-Math.Min(i,hoy.Day-1)) });
            }
            string[] extras={"Scoop de creatina","Camiseta","Gorra"};
            for (int i=0;i<3;i++) Pagos.Add(new Pago { Extra=true, Concepto=extras[i], Cantidad=i==0?2:1, Precio=new[]{1500,10000,6000}[i], Metodo="Efectivo", Fecha=hoy.AddDays(-Math.Min(i,hoy.Day-1)) });
            for (int i=0;i<19;i++) Entradas.Add(new Asistencia { Socio=Socios[i], Fecha=hoy.AddDays(i==0?-4:-3).AddHours(7+i/2) });
        }
    }
}
