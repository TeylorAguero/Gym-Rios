using System;

namespace WindowsFormsApp1.Model
{
    public class Pago
    {
        public Socio Socio;
        public string Concepto, Metodo;
        public DateTime Fecha;
        public int Cantidad = 1, Precio;
        public bool Extra;
        public int Total { get { return Cantidad * Precio; } }
    }
}
