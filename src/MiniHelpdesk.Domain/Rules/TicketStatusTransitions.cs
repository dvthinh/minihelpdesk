using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.Domain.Rules;

public static class TicketStatusTransitions
{
    private static readonly Dictionary<TicketStatus, TicketStatus[]> AllowedTransitions = new()
    {
        [TicketStatus.Open] = [TicketStatus.InProgress, TicketStatus.Resolved, TicketStatus.Closed],
        [TicketStatus.InProgress] = [TicketStatus.Open, TicketStatus.Resolved, TicketStatus.Closed],
        [TicketStatus.Resolved] = [TicketStatus.InProgress, TicketStatus.Closed],
        [TicketStatus.Closed] = [TicketStatus.Open]
    };

    public static bool CanTransition(TicketStatus currentStatus, TicketStatus targetStatus, string actorRole)
    {
        if (currentStatus == targetStatus)
        {
            return false;
        }

        if (!AllowedTransitions.TryGetValue(currentStatus, out var validTargets) ||
            !validTargets.Contains(targetStatus))
        {
            return false;
        }

        // Only Admin can reopen a Closed ticket
        if (currentStatus == TicketStatus.Closed &&
            !string.Equals(actorRole, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return string.Equals(actorRole, UserRoles.Admin, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(actorRole, UserRoles.Agent, StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<TicketStatus> GetAllowedTargets(TicketStatus currentStatus, string actorRole)
    {
        if (!AllowedTransitions.TryGetValue(currentStatus, out var validTargets))
        {
            return [];
        }

        return validTargets
            .Where(target => CanTransition(currentStatus, target, actorRole))
            .ToArray();
    }
}
