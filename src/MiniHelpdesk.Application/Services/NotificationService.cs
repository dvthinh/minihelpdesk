using System.Net;
using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.Application.Services;

public class NotificationService(
    IEmailSender emailSender,
    INotificationLogRepository logRepository,
    IUserRepository userRepository,
    ILogger<NotificationService> logger) : INotificationService
{
    public async Task NotifyTicketAssignedAsync(TicketDto ticket, string actorName, CancellationToken cancellationToken = default)
    {
        if (!ticket.AssignedUserId.HasValue || string.IsNullOrWhiteSpace(ticket.AssignedUserEmail))
        {
            return;
        }

        var subject = $"[MiniHelpdesk] Ticket {ticket.TicketCode} assigned to you: {ticket.Title}";
        var dueText = ticket.SlaDueAt.HasValue ? $"{ticket.SlaDueAt:yyyy-MM-dd HH:mm} UTC" : "N/A";

        var plain =
            $"Hello {ticket.AssignedUserName},\n\n" +
            $"{actorName} assigned ticket {ticket.TicketCode} to you.\n" +
            $"Title: {ticket.Title}\n" +
            $"Priority: {ticket.PriorityName}\n" +
            $"Category: {ticket.CategoryName}\n" +
            $"SLA Due: {dueText}\n";

        var html =
            $"<p>Hello <strong>{WebUtility.HtmlEncode(ticket.AssignedUserName)}</strong>,</p>" +
            $"<p>{WebUtility.HtmlEncode(actorName)} assigned ticket <strong>{WebUtility.HtmlEncode(ticket.TicketCode)}</strong> to you.</p>" +
            $"<ul>" +
            $"<li><strong>Title:</strong> {WebUtility.HtmlEncode(ticket.Title)}</li>" +
            $"<li><strong>Priority:</strong> {WebUtility.HtmlEncode(ticket.PriorityName)}</li>" +
            $"<li><strong>Category:</strong> {WebUtility.HtmlEncode(ticket.CategoryName)}</li>" +
            $"<li><strong>SLA Due:</strong> {WebUtility.HtmlEncode(dueText)}</li>" +
            $"</ul>";

        await SendAndLogAsync(
            ticket.Id,
            "TicketAssigned",
            new EmailMessage(ticket.AssignedUserEmail, ticket.AssignedUserName ?? "Agent", subject, html, plain),
            cancellationToken);
    }

    public async Task NotifyCommentAddedAsync(TicketDto ticket, TicketCommentDto comment, CancellationToken cancellationToken = default)
    {
        var recipients = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (ticket.CreatedByUserId != comment.UserId && !string.IsNullOrWhiteSpace(ticket.CreatedByEmail))
        {
            recipients[ticket.CreatedByEmail] = ticket.CreatedByName;
        }

        if (ticket.AssignedUserId.HasValue &&
            ticket.AssignedUserId.Value != comment.UserId &&
            !string.IsNullOrWhiteSpace(ticket.AssignedUserEmail))
        {
            recipients[ticket.AssignedUserEmail] = ticket.AssignedUserName ?? "Agent";
        }

        if (comment.ParentUserId.HasValue &&
            comment.ParentUserId.Value != comment.UserId &&
            !string.IsNullOrWhiteSpace(comment.ParentUserEmail))
        {
            recipients[comment.ParentUserEmail] = comment.ParentUserFullName ?? "User";
        }

        if (recipients.Count == 0)
        {
            return;
        }

        var subject = $"[MiniHelpdesk] New comment on {ticket.TicketCode}: {ticket.Title}";
        var snippet = comment.Content.Length > 500 ? comment.Content[..500] + "..." : comment.Content;

        foreach (var (email, name) in recipients)
        {
            var plain =
                $"Hello {name},\n\n" +
                $"{comment.UserFullName} ({comment.UserRole}) posted a new comment on {ticket.TicketCode}:\n\n" +
                $"{snippet}\n";

            var html =
                $"<p>Hello <strong>{WebUtility.HtmlEncode(name)}</strong>,</p>" +
                $"<p><strong>{WebUtility.HtmlEncode(comment.UserFullName)}</strong> ({WebUtility.HtmlEncode(comment.UserRole)}) posted a new comment on <strong>{WebUtility.HtmlEncode(ticket.TicketCode)}</strong>:</p>" +
                $"<blockquote style=\"border-left:3px solid #2563eb;padding-left:12px;color:#334155;\">{WebUtility.HtmlEncode(snippet)}</blockquote>";

            await SendAndLogAsync(
                ticket.Id,
                "CommentAdded",
                new EmailMessage(email, name, subject, html, plain),
                cancellationToken);
        }
    }

    public async Task NotifySlaOverdueAsync(TicketDto ticket, CancellationToken cancellationToken = default)
    {
        var recipients = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(ticket.AssignedUserEmail))
        {
            recipients[ticket.AssignedUserEmail] = ticket.AssignedUserName ?? "Agent";
        }

        var activeAdmins = await userRepository.GetAllAsync(UserRoles.Admin, true, cancellationToken);
        foreach (var admin in activeAdmins)
        {
            if (!string.IsNullOrWhiteSpace(admin.Email))
            {
                recipients[admin.Email] = admin.FullName;
            }
        }

        var dueText = ticket.SlaDueAt.HasValue ? $"{ticket.SlaDueAt:yyyy-MM-dd HH:mm} UTC" : "Unknown";
        var subject = $"[SLA ESCALATION] Ticket {ticket.TicketCode} is overdue ({ticket.PriorityName})";

        foreach (var (email, name) in recipients)
        {
            var plain =
                $"SLA Breach Alert for {name},\n\n" +
                $"Ticket {ticket.TicketCode} ('{ticket.Title}') has exceeded its SLA target ({dueText}).\n" +
                $"Status: {ticket.StatusName} | Priority: {ticket.PriorityName} | Assigned: {ticket.AssignedUserName ?? "Unassigned"}\n";

            var html =
                $"<p><strong>SLA Breach Escalation</strong></p>" +
                $"<p>Ticket <strong>{WebUtility.HtmlEncode(ticket.TicketCode)}</strong> ({WebUtility.HtmlEncode(ticket.Title)}) exceeded its SLA due date (<strong>{WebUtility.HtmlEncode(dueText)}</strong>).</p>" +
                $"<ul>" +
                $"<li><strong>Status:</strong> {WebUtility.HtmlEncode(ticket.StatusName)}</li>" +
                $"<li><strong>Priority:</strong> {WebUtility.HtmlEncode(ticket.PriorityName)}</li>" +
                $"<li><strong>Assigned Agent:</strong> {WebUtility.HtmlEncode(ticket.AssignedUserName ?? "Unassigned")}</li>" +
                $"</ul>";

            await SendAndLogAsync(
                ticket.Id,
                "SlaOverdueEscalation",
                new EmailMessage(email, name, subject, html, plain),
                cancellationToken);
        }
    }

    private async Task SendAndLogAsync(
        long? ticketId,
        string notificationType,
        EmailMessage message,
        CancellationToken cancellationToken)
    {
        EmailSendResult result;
        try
        {
            result = await emailSender.SendAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Email delivery failed for {NotificationType} on Ticket {TicketId}", notificationType, ticketId);
            result = new EmailSendResult(false, emailSender.ProviderName, ex.Message);
        }

        try
        {
            await logRepository.LogAsync(new NotificationLog
            {
                TicketId = ticketId,
                RecipientEmail = message.ToEmail,
                NotificationType = notificationType,
                Provider = result.Provider,
                Subject = message.Subject,
                Status = result.Succeeded ? "Sent" : "Failed",
                ErrorMessage = result.ErrorMessage is { Length: > 1000 } err ? err[..1000] : result.ErrorMessage
            }, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unable to persist NotificationLog entry for {NotificationType}", notificationType);
        }
    }
}
