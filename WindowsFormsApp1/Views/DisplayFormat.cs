using System.Globalization;

namespace WindowsFormsApp1.Views
{
    internal static class DisplayFormat
    {
        public static string Moneda(long monto)
        {
            return "₡" + monto.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', '.');
        }
    }
}
