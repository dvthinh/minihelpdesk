namespace MiniHelpdesk.Application.DTOs.Notifications;

public record EmailMessage(
    string ToEmail,
    string ToName,
    string Subject,
    string HtmlBody,
    string PlainTextBody);

public record EmailSendResult(bool Succeeded, string Provider, string? ErrorMessage = null);

public class SlaEscalationRunResult
{
    public int CheckedCount { get; set; }
    public int EscalatedCount { get; set; }
    public int NotificationsSent { get; set; }
    public DateTime ExecutedAtUtc { get; set; }
}
