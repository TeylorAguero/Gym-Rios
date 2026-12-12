using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using WindowsFormsApp1.Model;
using WindowsFormsApp1.Properties;

namespace WindowsFormsApp1.Services
{
    internal sealed class PaymentReminderService
    {
        readonly Action<string> openChat;
        readonly HashSet<Socio> sending = new HashSet<Socio>();

        public PaymentReminderService() : this(OpenInBrowser) { }

        public PaymentReminderService(Action<string> openChat)
        {
            this.openChat = openChat;
        }

        public ReminderMessages GetMessages()
        {
            try
            {
                string data = Settings.Default.ReminderMessagesJson;
                if (!String.IsNullOrWhiteSpace(data))
                {
                    var serializer = new JavaScriptSerializer();
                    var messages = serializer.Deserialize<ReminderMessages>(data) ?? new ReminderMessages();
                    var saved = serializer.Deserialize<Dictionary<string, object>>(data);
                    object note;
                    if (saved != null && !saved.ContainsKey("WhatsAppBody") && saved.TryGetValue("WhatsAppNote", out note) &&
                        !String.IsNullOrWhiteSpace(note as string))
                        messages.WhatsAppBody += Environment.NewLine + note;
                    return messages;
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (ConfigurationErrorsException) { }
            return new ReminderMessages();
        }

        static string ValidateEmail(ReminderMessages messages)
        {
            if (String.IsNullOrWhiteSpace(messages.EmailSubject) || String.IsNullOrWhiteSpace(messages.EmailBody))
                return "Escribe el asunto y el mensaje del correo.";
            if (messages.EmailSubject.IndexOfAny(new[] { '\r', '\n' }) >= 0)
                return "El asunto del correo debe estar en una sola línea.";
            return null;
        }

        public string SaveMessages(ReminderMessages messages)
        {
            string error = ValidateEmail(messages);
            if (error != null) return error;
            if (String.IsNullOrWhiteSpace(messages.WhatsAppBody)) return "Escribe el mensaje de WhatsApp.";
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

        public async Task<string> SendEmailAsync(Socio member, string due, string amount, ReminderMessages messages)
        {
            string error = ValidateEmail(messages);
            if (error != null) return error;
            member = member.TitularFamilia ?? member;
            lock (sending)
            {
                if (!sending.Add(member))
                    return "Ya hay un correo en curso para este socio.";
            }

            try
            {
                string name = member.Nombre;
                string subject = ReminderMessages.Render(messages.EmailSubject, name, due, amount);
                string body = ReminderMessages.Render(messages.EmailBody, name, due, amount);
                return await SendEmailAsync(member.Correo, subject, body);
            }
            finally { lock (sending) sending.Remove(member); }
        }

        static string Setting(string key)
        {
            return Environment.GetEnvironmentVariable("GYMRIOS_" + key) ?? "";
        }

        public string OpenWhatsApp(Socio member, string due, string amount, ReminderMessages messages)
        {
            member = member.TitularFamilia ?? member;
            string number = WhatsAppNumber(member.Telefono);
            if (number == null) return "El socio necesita un número de WhatsApp válido.";
            string body = ReminderMessages.Render(messages.WhatsAppBody, member.Nombre, due, amount);
            if (String.IsNullOrWhiteSpace(body)) return "Escribe el mensaje de WhatsApp.";
            try
            {
                openChat("https://wa.me/" + number + "?text=" + Uri.EscapeDataString(body));
                return null;
            }
            catch (UriFormatException) { return "Acorta el mensaje de WhatsApp e inténtalo de nuevo."; }
            catch (Win32Exception) { return "Windows no pudo abrir el enlace de WhatsApp."; }
        }

        static void OpenInBrowser(string link)
        {
            using (Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })) { }
        }

        static Task<string> SendEmailAsync(string recipient, string subject, string body)
        {
            if (String.IsNullOrWhiteSpace(recipient))
                return Task.FromResult("Correo sin enviar. El socio no tiene correo registrado.");
            string server = Setting("SMTP_HOST").Trim();
            string sender = Setting("SMTP_FROM").Trim();
            string user = Setting("SMTP_USER").Trim();
            string password = Setting("SMTP_PASSWORD");
            string portSetting = Setting("SMTP_PORT").Trim();
            int port = 587;
            if (String.IsNullOrWhiteSpace(server) || String.IsNullOrWhiteSpace(sender) ||
                (String.IsNullOrWhiteSpace(user) != String.IsNullOrEmpty(password)) ||
                (portSetting.Length != 0 && (!Int32.TryParse(portSetting, out port) || port <= 0 || port > 65535)))
                return Task.FromResult("Correo sin enviar. Revisa la configuración SMTP.");

            return Task.Run<string>(() => {
                try
                {
                    using (var mail = new MailMessage(sender, recipient, subject, body))
                    using (var client = new SmtpClient(server, port) { EnableSsl = true, Timeout = 15000 })
                    {
                        if (user.Length != 0) client.Credentials = new NetworkCredential(user, password);
                        client.Send(mail);
                    }
                    return null;
                }
                catch (FormatException) { return "Correo sin enviar. Revisa la dirección del socio y del remitente."; }
                catch (SmtpException error) { return DescribeSmtpFailure(error); }
                catch (ArgumentException) { return "Correo sin enviar. Revisa la configuración SMTP."; }
            });
        }

        static string DescribeSmtpFailure(SmtpException error)
        {
            int status = (int)error.StatusCode;
            if (status == 534 || status == 535)
                return "Correo sin enviar. El servidor rechazó el usuario o la contraseña de aplicación (SMTP " + status + ").";
            if (error is SmtpFailedRecipientException)
                return "Correo sin enviar. El servidor rechazó la dirección del destinatario (SMTP " + status + ").";
            if (status == 530)
                return "Correo sin enviar. El servidor exige autenticación o una conexión STARTTLS (SMTP 530).";

            for (Exception cause = error.InnerException; cause != null; cause = cause.InnerException)
            {
                if (cause is AuthenticationException)
                    return "Correo sin enviar. No se pudo establecer la conexión segura STARTTLS.";
                if (cause is TimeoutException)
                    return "Correo sin confirmar. El servidor SMTP tardó demasiado en responder.";
                if (cause is SocketException socket)
                    return "Correo sin enviar. No se pudo conectar con el servidor SMTP (" + socket.SocketErrorCode + ").";
            }

            return status >= 400
                ? "Correo sin enviar. El servidor rechazó el envío (SMTP " + status + ")."
                : "Correo sin confirmar. El servidor SMTP no confirmó el envío.";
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

    }
}
