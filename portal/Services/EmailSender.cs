using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;

namespace AspnetCoreMvcFull.Services;

public interface IEmailSender
{
    Task SendEmailAsync(string toEmail, string subject, string htmlMessage, CancellationToken cancellationToken = default);
}

public sealed class EmailSettings
{
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 25;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "Astra Portal";
    public bool EnableSsl { get; set; }
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public int TimeoutSeconds { get; set; } = 15;
}

public sealed class SmtpEmailSender : IEmailSender
{
    private readonly EmailSettings _settings;

    public SmtpEmailSender(IOptions<EmailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendEmailAsync(string toEmail, string subject, string htmlMessage, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings.SmtpHost))
        {
            throw new InvalidOperationException("EmailSettings:SmtpHost must be configured to send email.");
        }

        if (string.IsNullOrWhiteSpace(_settings.FromEmail))
        {
            throw new InvalidOperationException("EmailSettings:FromEmail must be configured to send email.");
        }

        if (_settings.SmtpPort is < 1 or > 65535 || _settings.TimeoutSeconds < 1)
        {
            throw new InvalidOperationException("EmailSettings:SmtpPort and TimeoutSeconds must be valid positive values.");
        }

        var hasUserName = !string.IsNullOrWhiteSpace(_settings.UserName);
        var hasPassword = !string.IsNullOrWhiteSpace(_settings.Password);
        if (hasUserName != hasPassword)
        {
            throw new InvalidOperationException("EmailSettings:UserName and Password must be configured together.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(_settings.FromEmail, _settings.FromName, Encoding.UTF8),
            Subject = subject,
            Body = htmlMessage,
            IsBodyHtml = true,
            SubjectEncoding = Encoding.UTF8,
            BodyEncoding = Encoding.UTF8
        };
        message.To.Add(new MailAddress(toEmail));

        using var client = new SmtpClient(_settings.SmtpHost, _settings.SmtpPort)
        {
            EnableSsl = _settings.EnableSsl,
            UseDefaultCredentials = false,
            Timeout = checked(_settings.TimeoutSeconds * 1000)
        };

        if (hasUserName)
        {
            client.Credentials = new NetworkCredential(_settings.UserName, _settings.Password);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_settings.TimeoutSeconds));
        await client.SendMailAsync(message, timeoutCts.Token);
    }
}
