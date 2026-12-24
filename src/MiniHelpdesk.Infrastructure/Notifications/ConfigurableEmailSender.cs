using System.Net;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.Infrastructure.Notifications;

/// <summary>
/// Configurable enterprise email sender supporting:
/// - "Log" (default for local dev/testing): logs delivery metadata without external network calls.
/// - "Smtp": sends via SMTP with TLS and credentials.
/// - "SendGrid": sends via SendGrid v3 REST API (/v3/mail/send).
/// </summary>
public class ConfigurableEmailSender(
    IConfiguration configuration,
    ILogger<ConfigurableEmailSender> logger) : IEmailSender
{
    private static readonly HttpClient SharedHttpClient = new() { Timeout = TimeSpan.FromSeconds(15) };

    public string ProviderName => configuration["Notifications:Provider"] ?? "Log";

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var provider = ProviderName;

        if (string.Equals(provider, "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            return await SendViaSmtpAsync(message, cancellationToken);
        }

        if (string.Equals(provider, "SendGrid", StringComparison.OrdinalIgnoreCase))
        {
            return await SendViaSendGridAsync(message, cancellationToken);
        }

        logger.LogInformation(
            "[Email:Log] To={ToEmail} | Subject={Subject}",
            message.ToEmail, message.Subject);
        return new EmailSendResult(true, "Log");
    }

    private async Task<EmailSendResult> SendViaSmtpAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var host = configuration["Notifications:Smtp:Host"];
        if (string.IsNullOrWhiteSpace(host))
        {
            return new EmailSendResult(false, "Smtp", "SMTP Host is not configured.");
        }

        var port = int.TryParse(configuration["Notifications:Smtp:Port"], out var p) ? p : 587;
        var enableSsl = !string.Equals(configuration["Notifications:Smtp:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase);
        var username = configuration["Notifications:Smtp:Username"];
        var password = configuration["Notifications:Smtp:Password"];
        var fromEmail = configuration["Notifications:FromEmail"] ?? "noreply@minihelpdesk.local";
        var fromName = configuration["Notifications:FromName"] ?? "MiniHelpdesk";

        using var mail = new MailMessage
        {
            From = new MailAddress(fromEmail, fromName),
            Subject = message.Subject,
            Body = message.HtmlBody,
            IsBodyHtml = true
        };
        mail.To.Add(new MailAddress(message.ToEmail, message.ToName));

        using var client = new SmtpClient(host, port)
        {
            EnableSsl = enableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        if (!string.IsNullOrWhiteSpace(username))
        {
            client.Credentials = new NetworkCredential(username, password);
        }

        await client.SendMailAsync(mail, cancellationToken);
        return new EmailSendResult(true, "Smtp");
    }

    private async Task<EmailSendResult> SendViaSendGridAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var apiKey = configuration["Notifications:SendGrid:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new EmailSendResult(false, "SendGrid", "SendGrid ApiKey is not configured.");
        }

        var fromEmail = configuration["Notifications:FromEmail"] ?? "noreply@minihelpdesk.local";
        var fromName = configuration["Notifications:FromName"] ?? "MiniHelpdesk";

        var payload = new
        {
            personalizations = new[]
            {
                new
                {
                    to = new[] { new { email = message.ToEmail, name = message.ToName } },
                    subject = message.Subject
                }
            },
            from = new { email = fromEmail, name = fromName },
            content = new object[]
            {
                new { type = "text/plain", value = message.PlainTextBody },
                new { type = "text/html", value = message.HtmlBody }
            }
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "https://api.sendgrid.com/v3/mail/send")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var resp = await SharedHttpClient.SendAsync(req, cancellationToken);
        if (resp.IsSuccessStatusCode)
        {
            return new EmailSendResult(true, "SendGrid");
        }

        var body = await resp.Content.ReadAsStringAsync(cancellationToken);
        return new EmailSendResult(false, "SendGrid", $"SendGrid HTTP {(int)resp.StatusCode}: {body}");
    }
}
