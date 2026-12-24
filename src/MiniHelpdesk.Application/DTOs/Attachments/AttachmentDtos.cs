namespace MiniHelpdesk.Application.DTOs.Attachments;

public class TicketAttachmentDto
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public int UploadedByUserId { get; set; }
    public string UploadedByName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string Sha256Hash { get; set; } = string.Empty;
    public string VirusScanStatus { get; set; } = "Clean";
    public bool IsImage => ContentType is "image/png" or "image/jpeg" or "image/gif" or "image/webp";
    public DateTime CreatedAt { get; set; }
}

public class TicketAttachmentRecord : TicketAttachmentDto
{
    public string StoredFileName { get; set; } = string.Empty;
}

public class UploadAttachmentInput
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public Stream Content { get; set; } = Stream.Null;
}

public class AttachmentDownloadResult : IDisposable
{
    public string OriginalFileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = "application/octet-stream";
    public Stream Content { get; init; } = Stream.Null;

    public void Dispose() => Content.Dispose();
}

public record VirusScanResult(bool IsClean, string ScannerName, string? ThreatName = null);
