using System.Text.RegularExpressions;

namespace WindowsFormsApp1.Model
{
    internal sealed class ReminderMessages
    {
        internal const string DefaultBody = "Hola, {nombre}. El vencimiento de tu membresía de GymRios es el {vencimiento} y el monto de renovación es {monto}.";
        public string EmailSubject { get; set; } = "Recordatorio de membresía · GymRios";
        public string EmailBody { get; set; } = DefaultBody;
        public string WhatsAppBody { get; set; } = DefaultBody;

        public static string Render(string text, string name, string due, string amount)
        {
            return Regex.Replace(text ?? "", @"\{(nombre|vencimiento|monto)\}", match => {
                switch (match.Groups[1].Value)
                {
                    case "nombre": return name;
                    case "vencimiento": return due;
                    default: return amount;
                }
            });
        }
    }
}
