namespace MiniHelpdesk.Domain.Entities;

public class TicketAttachment
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public int UploadedByUserId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public string VirusScanStatus { get; set; } = "Clean";
    public DateTime CreatedAt { get; set; }
}
