namespace MiniHelpdesk.Domain.Entities;

public class TicketHistory
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public int UserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime CreatedAt { get; set; }
}
