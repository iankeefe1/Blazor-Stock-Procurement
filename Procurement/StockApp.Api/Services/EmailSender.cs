using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace StockApp.Api.Services
{
    public class EmailOptions
    {
        public string Host { get; set; } = "";
        public int Port { get; set; } = 587;
        public bool UseSsl { get; set; } = true;
        public string User { get; set; } = "";
        public string Password { get; set; } = "";
        public string From { get; set; } = "";
        public string FromName { get; set; } = "StockApp";

        /// <summary>Address of the web app, used to build the link in the email, e.g. https://localhost:7103</summary>
        public string ResetBaseUrl { get; set; } = "";
    }

    public interface IEmailSender
    {
        Task SendAsync(string to, string subject, string htmlBody);
    }

    public sealed class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
    {
        private readonly EmailOptions _o = options.Value;

        public async Task SendAsync(string to, string subject, string htmlBody)
        {
            if (string.IsNullOrWhiteSpace(_o.Host) || string.IsNullOrWhiteSpace(_o.From))
            {
                // Development fallback: no SMTP server configured, so the message is only written to the log.
                logger.LogWarning("Email is not configured (Email:Host / Email:From). Message to {To}, subject \"{Subject}\":\n{Body}",
                    to, subject, htmlBody);
                return;
            }

            using var message = new MailMessage
            {
                From = new MailAddress(_o.From, _o.FromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true,
            };
            message.To.Add(to);

            using var client = new SmtpClient(_o.Host, _o.Port) { EnableSsl = _o.UseSsl };
            if (!string.IsNullOrWhiteSpace(_o.User))
                client.Credentials = new NetworkCredential(_o.User, _o.Password);

            await client.SendMailAsync(message);
        }
    }
}