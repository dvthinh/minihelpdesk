namespace MiniHelpdesk.Domain.Entities;

public class TicketComment
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public int UserId { get; set; }
    public long? ParentCommentId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
