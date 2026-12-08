using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using WindowsFormsApp1.Model;
using WindowsFormsApp1.Properties;

namespace WindowsFormsApp1.Services
{
    internal sealed class PaymentReminderService
    {
        static readonly HttpClient DefaultHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        readonly HttpClient http;
        readonly HashSet<Socio> sending = new HashSet<Socio>();

        public PaymentReminderService() : this(DefaultHttp) { }

        public PaymentReminderService(HttpClient http)
        {
            this.http = http;
        }

        public ReminderMessages GetMessages()
        {
            try
            {
                string data = Settings.Default.ReminderMessagesJson;
                if (!String.IsNullOrWhiteSpace(data))
                    return new JavaScriptSerializer().Deserialize<ReminderMessages>(data) ?? new ReminderMessages();
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (ConfigurationErrorsException) { }
            return new ReminderMessages();
        }

        public static string ValidateMessages(ReminderMessages messages)
        {
            if (String.IsNullOrWhiteSpace(messages.EmailSubject) || String.IsNullOrWhiteSpace(messages.EmailBody))
                return "Escribe el asunto y el mensaje del correo.";
            if (messages.EmailSubject.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                return "El asunto del correo debe estar en una sola línea.";
            if (!String.IsNullOrWhiteSpace(messages.WhatsAppTemplate) && !IsTemplateName(messages.WhatsAppTemplate))
                return "El nombre de la plantilla de WhatsApp debe usar minúsculas, números y guiones bajos.";
            if (!String.IsNullOrWhiteSpace(messages.WhatsAppNote) && String.IsNullOrWhiteSpace(messages.WhatsAppTemplate))
                return "Para añadir una nota de WhatsApp, indica una plantilla aprobada con cuatro parámetros.";
            return null;
        }

        public string SaveMessages(ReminderMessages messages)
        {
            string error = ValidateMessages(messages);
            if (error != null) return error;
            string previous = null;
            try
            {
                previous = Settings.Default.ReminderMessagesJson;
                Settings.Default.ReminderMessagesJson = new JavaScriptSerializer().Serialize(messages);
                Settings.Default.Save();
                return null;
            }
            catch (ConfigurationErrorsException)
            {
                if (previous != null) Settings.Default.ReminderMessagesJson = previous;
                return "No se pudieron guardar los mensajes en este perfil de Windows.";
            }
        }

        static bool IsTemplateName(string value)
        {
            return Regex.IsMatch(value, @"^[a-z0-9_]+$");
        }

        internal sealed class Result
        {
            public bool AcceptedByBoth { get; }
            public string Message { get; }

            public Result(bool acceptedByBoth, string message)
            {
                AcceptedByBoth = acceptedByBoth;
                Message = message;
            }
        }

        public async Task<Result> SendAsync(Socio member, string due, string amount, ReminderMessages messages)
        {
            member = member.TitularFamilia ?? member;
            lock (sending)
            {
                if (!sending.Add(member))
                    return new Result(false, "Ya hay un recordatorio en curso para este socio.");
            }

            try
            {
                string name = member.Nombre;
                string subject = ReminderMessages.Render(messages.EmailSubject, name, due, amount);
                string body = ReminderMessages.Render(messages.EmailBody, name, due, amount);
                var outcomes = await Task.WhenAll(SendEmailAsync(member.Correo, subject, body),
                    SendWhatsAppAsync(member.Telefono, messages.WhatsAppTemplate, WhatsAppValues(messages, name, due, amount)));
                return new Result(outcomes.All(error => error == null),
                    (outcomes[0] ?? "Correo aceptado para envío.") + " " +
                    (outcomes[1] ?? "WhatsApp aceptado para envío."));
            }
            finally { lock (sending) sending.Remove(member); }
        }

        static string Setting(string key)
        {
            return Environment.GetEnvironmentVariable("GYMRIOS_" + key) ?? "";
        }

        static string ResolveWhatsAppTemplate(string template)
        {
            return String.IsNullOrWhiteSpace(template) ? Setting("WHATSAPP_TEMPLATE") : template;
        }

        static string[] WhatsAppValues(ReminderMessages messages, string name, string due, string amount)
        {
            string note = Regex.Replace(ReminderMessages.Render(messages.WhatsAppNote, name, due, amount), @"\s+", " ").Trim();
            return note.Length == 0 ? new[] { name, due, amount } : new[] { name, due, amount, note };
        }

        public static string PreviewWhatsApp(ReminderMessages messages, string name, string due, string amount)
        {
            string template = ResolveWhatsAppTemplate(messages.WhatsAppTemplate);
            string[] values = WhatsAppValues(messages, name, due, amount);
            string body = Setting("WHATSAPP_TEMPLATE_BODY");
            if (template.Length != 0 && template == Setting("WHATSAPP_TEMPLATE") && !String.IsNullOrWhiteSpace(body))
            {
                return Regex.Replace(body, @"\{\{([1-4])\}\}", match => {
                    int index = match.Groups[1].Value[0] - '1';
                    return index < values.Length ? values[index] : match.Value;
                });
            }
            return (template.Length == 0
                ? "Falta configurar la plantilla de WhatsApp."
                : "Plantilla " + template + ". El texto completo se define en Meta.") +
                Environment.NewLine + "Nombre " + values[0] +
                Environment.NewLine + "Vencimiento " + values[1] +
                Environment.NewLine + "Monto " + values[2] +
                (values.Length == 4 ? Environment.NewLine + "Nota " + values[3] : "");
        }

        static async Task<string> SendEmailAsync(string recipient, string subject, string body)
        {
            if (String.IsNullOrWhiteSpace(recipient)) return "Correo sin enviar. El socio no tiene correo registrado.";
            string server = Setting("SMTP_HOST");
            string sender = Setting("SMTP_FROM");
            string user = Setting("SMTP_USER");
            string password = Setting("SMTP_PASSWORD");
            string portSetting = Setting("SMTP_PORT");
            int port = 587;
            if (String.IsNullOrWhiteSpace(server) || String.IsNullOrWhiteSpace(sender) ||
                (String.IsNullOrWhiteSpace(user) != String.IsNullOrEmpty(password)) ||
                (portSetting.Length != 0 && (!Int32.TryParse(portSetting, out port) || port <= 0 || port > 65535)))
                return "Correo sin enviar. Revisa la configuración SMTP.";

            try
            {
                using (var mail = new MailMessage(sender, recipient, subject, body))
                using (var client = new SmtpClient(server, port) { EnableSsl = true, Timeout = 15000 })
                {
                    if (user.Length != 0) client.Credentials = new NetworkCredential(user, password);
                    await Task.Run(() => client.Send(mail));
                }
                return null;
            }
            catch (FormatException) { return "Correo sin enviar. Revisa la dirección del socio y del remitente."; }
            catch (SmtpException) { return "Correo sin enviar. El servidor SMTP no aceptó el envío."; }
            catch (ArgumentException) { return "Correo sin enviar. Revisa la configuración SMTP."; }
        }

        internal static string WhatsAppNumber(string phone)
        {
            if (String.IsNullOrWhiteSpace(phone) || !Regex.IsMatch(phone.Trim(), @"^\+?[0-9 ().-]+$")) return null;
            string digits = new string(phone.Where(c => c >= '0' && c <= '9').ToArray());
            if (phone.TrimStart().StartsWith("+", StringComparison.Ordinal))
                return Regex.IsMatch(digits, @"^[1-9][0-9]{7,14}$") ? digits : null;
            if (digits.Length == 8) return "506" + digits;
            return Regex.IsMatch(digits, @"^[1-9][0-9]{8,14}$") ? digits : null;
        }

        async Task<string> SendWhatsAppAsync(string phone, string template, string[] values)
        {
            string number = WhatsAppNumber(phone);
            if (number == null) return "WhatsApp sin enviar. Falta un número válido.";
            string phoneId = Setting("WHATSAPP_PHONE_ID");
            string token = Setting("WHATSAPP_TOKEN");
            template = ResolveWhatsAppTemplate(template);
            string language = Setting("WHATSAPP_LANGUAGE");
            string version = Setting("WHATSAPP_API_VERSION");
            if (String.IsNullOrWhiteSpace(version)) version = "v27.0";
            if (!Regex.IsMatch(phoneId, @"^[0-9]+$") || String.IsNullOrWhiteSpace(token) ||
                !IsTemplateName(template) || !Regex.IsMatch(language, @"^[a-z]{2,3}(_[A-Z]{2})?$") ||
                !Regex.IsMatch(version, @"^v[0-9]+\.[0-9]+$"))
                return "WhatsApp sin enviar. Revisa la configuración de WhatsApp Business.";

            var message = new {
                messaging_product = "whatsapp", recipient_type = "individual", to = number, type = "template",
                template = new {
                    name = template, language = new { code = language }, components = new[] {
                        new { type = "body", parameters = values.Select(text => new { type = "text", text }).ToArray() }
                    }
                }
            };
            string url = "https://graph.facebook.com/" + version + "/" + phoneId + "/messages";
            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    request.Content = new StringContent(new JavaScriptSerializer().Serialize(message), Encoding.UTF8, "application/json");
                    using (var response = await http.SendAsync(request))
                        return response.IsSuccessStatusCode ? null : "WhatsApp sin enviar. Meta rechazó el envío (" + (int)response.StatusCode + ").";
                }
            }
            catch (FormatException) { return "WhatsApp sin enviar. Revisa el token de acceso."; }
            catch (HttpRequestException) { return "WhatsApp sin enviar. No se pudo conectar con Meta."; }
            catch (TaskCanceledException) { return "WhatsApp sin confirmar. Meta no respondió a tiempo."; }
        }
    }
}
