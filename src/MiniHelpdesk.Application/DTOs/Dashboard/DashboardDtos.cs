namespace MiniHelpdesk.Application.DTOs.Dashboard;

public class DashboardSummaryDto
{
    public int TotalTickets { get; set; }
    public int OpenTickets { get; set; }
    public int InProgressTickets { get; set; }
    public int ResolvedTickets { get; set; }
    public int ClosedTickets { get; set; }
    public int HighPriorityTickets { get; set; }
    public int TicketsLast7Days { get; set; }
    public int OverdueTickets { get; set; }
}

public class DailyTicketPointDto
{
    public string DateLabel { get; set; } = string.Empty;
    public int TicketCount { get; set; }
}

public class StatusDistributionDto
{
    public byte StatusId { get; set; }
    public string StatusName { get; set; } = string.Empty;
    public int TicketCount { get; set; }
}

public class PriorityDistributionDto
{
    public byte PriorityId { get; set; }
    public string PriorityName { get; set; } = string.Empty;
    public int TicketCount { get; set; }
}

public class DashboardChartsDto
{
    public IReadOnlyList<DailyTicketPointDto> TicketsLast7Days { get; init; } = [];
    public IReadOnlyList<StatusDistributionDto> ByStatus { get; init; } = [];
    public IReadOnlyList<PriorityDistributionDto> ByPriority { get; init; } = [];
}
