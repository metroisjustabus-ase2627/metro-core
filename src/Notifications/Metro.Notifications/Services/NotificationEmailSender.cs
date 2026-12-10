using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Metro.Notifications.Services
{
    public sealed class BoundedSmtpNotificationEmailSender : INotificationEmailSender
    {
        private const int MaxAttemptTimeoutMs = 5000;
        private readonly IConfiguration _configuration;
        private readonly ILogger<BoundedSmtpNotificationEmailSender> _logger;

        public BoundedSmtpNotificationEmailSender(
            IConfiguration configuration,
            ILogger<BoundedSmtpNotificationEmailSender> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<bool> SendAsync(
            string toEmail,
            string subject,
            string body,
            string correlationId,
            CancellationToken cancellationToken = default)
        {
            var host = _configuration["Email:Host"];
            var from = _configuration["Email:Email"];
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
            {
                _logger.LogInformation(
                    "SMTP not configured; skipping email dispatch to {Recipient} [CorrelationId={CorrelationId}].",
                    toEmail,
                    correlationId);
                return false;
            }

            var port = int.TryParse(_configuration["Email:Port"], out var parsedPort) ? parsedPort : 587;
            var user = _configuration["Email:User"];
            var pass = _configuration["Email:Pass"];

            var message = new MimeMessage();
            message.From.Add(MailboxAddress.Parse(from));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;
            message.Body = new TextPart(MimeKit.Text.TextFormat.Plain) { Text = body };

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(MaxAttemptTimeoutMs);

            using var smtp = new SmtpClient { Timeout = MaxAttemptTimeoutMs };
            await smtp.ConnectAsync(host, port, SecureSocketOptions.StartTlsWhenAvailable, timeoutCts.Token);
            if (!string.IsNullOrWhiteSpace(user) && !string.IsNullOrWhiteSpace(pass))
            {
                await smtp.AuthenticateAsync(user, pass, timeoutCts.Token);
            }

            await smtp.SendAsync(message, timeoutCts.Token);
            await smtp.DisconnectAsync(true, timeoutCts.Token);
            return true;
        }
    }
}
