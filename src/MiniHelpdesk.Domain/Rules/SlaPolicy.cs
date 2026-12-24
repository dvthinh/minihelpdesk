using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.Domain.Rules;

public static class SlaPolicy
{
    public static TimeSpan GetTargetDuration(TicketPriority priority) => priority switch
    {
        TicketPriority.Urgent => TimeSpan.FromHours(4),
        TicketPriority.High => TimeSpan.FromHours(8),
        TicketPriority.Normal => TimeSpan.FromHours(24),
        TicketPriority.Low => TimeSpan.FromHours(72),
        _ => TimeSpan.FromHours(24)
    };

    public static DateTime CalculateDueAtUtc(DateTime createdAtUtc, TicketPriority priority)
    {
        return createdAtUtc.Add(GetTargetDuration(priority));
    }

    public static bool IsBreached(DateTime? slaDueAtUtc, TicketStatus status, DateTime utcNow)
    {
        if (!slaDueAtUtc.HasValue)
        {
            return false;
        }

        if (status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            return false;
        }

        return slaDueAtUtc.Value < utcNow;
    }

    public static string GetSlaStatus(DateTime? slaDueAtUtc, TicketStatus status, DateTime utcNow)
    {
        if (status is TicketStatus.Resolved or TicketStatus.Closed)
        {
            return "Completed";
        }

        if (!slaDueAtUtc.HasValue)
        {
            return "OnTrack";
        }

        var remaining = slaDueAtUtc.Value - utcNow;
        if (remaining < TimeSpan.Zero)
        {
            return "Breached";
        }

        if (remaining <= TimeSpan.FromHours(2))
        {
            return "AtRisk";
        }

        return "OnTrack";
    }
}
