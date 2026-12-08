using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using StockApp.Data;
using StockApp.Data.Entities;

namespace StockApp.Api.Services
{
    public class EmailOptions
    {
        public string Host { get; set; } = "";
        public int Port { get; set; } = 587;
        public bool UseSsl { get; set; } = true;

        /// <summary>Connect over IPv4 only. Some networks break the IPv6 route to the mail server.</summary>
        public bool ForceIpv4 { get; set; } = true;
        public string User { get; set; } = "";
        public string Password { get; set; } = "";
        public string From { get; set; } = "";
        public string FromName { get; set; } = "StockApp";

        /// <summary>Address of the web app, used to build the link in the email, e.g. https://localhost:7103</summary>
        public string ResetBaseUrl { get; set; } = "";
    }

    public interface IEmailSender
    {
        /// <summary>Sends the email and writes the result to the Email Log. Throws when sending fails.</summary>
        Task SendAsync(string to, string subject, string htmlBody, string purpose = "General");
    }

    public sealed class SmtpEmailSender(
        IOptions<EmailOptions> options,
        IServiceScopeFactory scopes,
        ILogger<SmtpEmailSender> logger) : IEmailSender
    {
        private readonly EmailOptions _o = options.Value;

        public async Task SendAsync(string to, string subject, string htmlBody, string purpose = "General")
        {
            if (string.IsNullOrWhiteSpace(_o.Host) || string.IsNullOrWhiteSpace(_o.From))
            {
                // Development fallback: no SMTP server configured, so the message is only written to the log.
                logger.LogWarning("Email is not configured (Email:Host / Email:From). Message to {To}, subject \"{Subject}\":\n{Body}",
                    to, subject, htmlBody);
                await WriteLogAsync(to, subject, purpose, "Not configured", "Email:Host or Email:From is empty, so nothing was sent.");
                return;
            }

            using var trace = new MemoryStream();
            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(_o.FromName, _o.From));
                message.To.Add(MailboxAddress.Parse(to));
                message.Subject = subject;
                message.Body = new TextPart("html") { Text = htmlBody };

                // Port 465 = TLS from the first byte; port 587 (and others) = STARTTLS when UseSsl is true.
                var security = _o.Port == 465 ? SecureSocketOptions.SslOnConnect
                    : _o.UseSsl ? SecureSocketOptions.StartTls
                    : SecureSocketOptions.None;

                using var client = new SmtpClient(new ProtocolLogger(trace, true)) { Timeout = 20_000 };
                if (_o.ForceIpv4)
                {
                    var addresses = await Dns.GetHostAddressesAsync(_o.Host);
                    var ipv4 = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                               ?? throw new InvalidOperationException($"No IPv4 address found for {_o.Host}.");

                    var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    await socket.ConnectAsync(ipv4, _o.Port);
                    await client.ConnectAsync(socket, _o.Host, _o.Port, security);
                }
                else
                {
                    await client.ConnectAsync(_o.Host, _o.Port, security);
                }
                if (!string.IsNullOrWhiteSpace(_o.User))
                    await client.AuthenticateAsync(_o.User, _o.Password);

                await client.SendAsync(message);
                await client.DisconnectAsync(true);
            }
            catch (Exception ex)
            {
                await WriteLogAsync(to, subject, purpose, "Failed", Describe(ex, trace));
                throw;
            }

            await WriteLogAsync(to, subject, purpose, "Sent", null);
        }

        // The real reason (e.g. "5.7.8 Username and Password not accepted") is often in the inner exception.
        // The end of the SMTP conversation is added, so you can see at which step the server said no.
        private static string Describe(Exception ex, MemoryStream trace)
        {
            var text = ex.Message;
            var inner = ex.GetBaseException();
            if (!ReferenceEquals(inner, ex) && !text.Contains(inner.Message, StringComparison.Ordinal))
                text += " | " + inner.Message;

            var log = Encoding.UTF8.GetString(trace.ToArray());
            log = Regex.Replace(log, @"^C: AUTH .*$", "C: AUTH ***", RegexOptions.Multiline);          // credentials
            log = Regex.Replace(log, @"^C: [A-Za-z0-9+/=]{16,}\s*$", "C: ***", RegexOptions.Multiline); // credentials (LOGIN)
            log = log.Replace("\r", "").Replace("\n", " / ").Trim();
            if (log.Length > 0)
            {
                if (log.Length > 600) log = "..." + log[^600..];
                text += " | SMTP: " + log;
            }
            return text;
        }

        private async Task WriteLogAsync(string to, string subject, string purpose, string status, string? error)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.EmailLogs.Add(new EmailLog
                {
                    CreatedAt = DateTime.UtcNow,
                    ToAddress = Shorten(to, 256),
                    Subject = Shorten(subject, 200),
                    Purpose = Shorten(purpose, 50),
                    Status = status,
                    ErrorMessage = error is null ? null : Shorten(error, 1000),
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Email log could not be written.");   // never break the caller
            }
        }

        private static string Shorten(string text, int max) => text.Length <= max ? text : text[..max];
    }
}