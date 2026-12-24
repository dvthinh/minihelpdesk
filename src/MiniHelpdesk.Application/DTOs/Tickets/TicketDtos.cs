using System.Text.Json.Serialization;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Rules;

namespace MiniHelpdesk.Application.DTOs.Tickets;

public class TicketDto
{
    public long Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int CreatedByUserId { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public string CreatedByEmail { get; set; } = string.Empty;
    public int? AssignedUserId { get; set; }
    public string? AssignedUserName { get; set; }
    public string? AssignedUserEmail { get; set; }
    public TicketPriority Priority { get; set; }
    public string PriorityName => Priority.ToString();
    public TicketStatus Status { get; set; }
    public string StatusName => Status.ToString();
    public DateTime? SlaDueAt { get; set; }
    public DateTime? SlaEscalatedAt { get; set; }
    public bool IsSlaBreached => SlaPolicy.IsBreached(SlaDueAt, Status, DateTime.UtcNow);
    public string SlaStatus => SlaPolicy.GetSlaStatus(SlaDueAt, Status, DateTime.UtcNow);
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class TicketSearchRequest
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? Keyword { get; set; }
    public TicketStatus? Status { get; set; }
    public TicketPriority? Priority { get; set; }
    public int? CategoryId { get; set; }
    public int? AssignedUserId { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public bool? OnlyOverdue { get; set; }
    public string? SortBy { get; set; } = "createdAt";
    public string? SortDir { get; set; } = "desc";
}

public class CreateTicketRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public int? AssignedUserId { get; set; }
}

public class UpdateTicketRequest
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
}

public class ChangeTicketStatusRequest
{
    public TicketStatus Status { get; set; }
}

public class ChangeTicketPriorityRequest
{
    public TicketPriority Priority { get; set; }
}

public class AssignTicketRequest
{
    public int? AssignedUserId { get; set; }
}

public class TicketCommentDto
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public int UserId { get; set; }
    public string UserFullName { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public long? ParentCommentId { get; set; }
    public int? ParentUserId { get; set; }
    public string? ParentUserFullName { get; set; }
    [JsonIgnore]
    public string? ParentUserEmail { get; set; }
    public string? ParentContentPreview { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class AddCommentRequest
{
    public string Content { get; set; } = string.Empty;
    public long? ParentCommentId { get; set; }
}

public class TicketHistoryDto
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public int UserId { get; set; }
    public string UserFullName { get; set; } = string.Empty;
    public string UserRole { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime CreatedAt { get; set; }
}
