using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.Application.Services;

public class SlaEscalationService(
    ISlaEscalationRepository escalationRepository,
    IUserRepository userRepository,
    INotificationService notificationService,
    ILogger<SlaEscalationService> logger) : ISlaEscalationService
{
    public async Task<SlaEscalationRunResult> ProcessOverdueTicketsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var overdueTickets = await escalationRepository.GetPendingOverdueTicketsAsync(now, cancellationToken);

        var result = new SlaEscalationRunResult
        {
            CheckedCount = overdueTickets.Count,
            ExecutedAtUtc = now
        };

        if (overdueTickets.Count == 0)
        {
            return result;
        }

        var admins = await userRepository.GetAllAsync(UserRoles.Admin, true, cancellationToken);
        var systemActorId = admins.FirstOrDefault()?.Id ?? overdueTickets[0].CreatedByUserId;

        foreach (var ticket in overdueTickets)
        {
            var actorId = ticket.AssignedUserId ?? systemActorId;
            var marked = await escalationRepository.MarkEscalatedAsync(ticket.Id, actorId, now, cancellationToken);
            if (!marked)
            {
                continue;
            }

            result.EscalatedCount++;
            logger.LogWarning(
                "SLA escalation triggered for overdue ticket {TicketCode} (Priority: {Priority}, Due: {SlaDueAt})",
                ticket.TicketCode, ticket.PriorityName, ticket.SlaDueAt);

            await notificationService.NotifySlaOverdueAsync(ticket, cancellationToken);
            result.NotificationsSent++;
        }

        return result;
    }
}
