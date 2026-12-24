using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Domain.Entities;

namespace MiniHelpdesk.Application.Interfaces;

public interface IVirusScanner
{
    Task<VirusScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken = default);
}

public interface IFileStorageService
{
    Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken = default);
    Task<Stream?> OpenReadAsync(string storedFileName, CancellationToken cancellationToken = default);
    Task DeleteAsync(string storedFileName, CancellationToken cancellationToken = default);
}

public interface IAttachmentRepository
{
    Task<IReadOnlyList<TicketAttachmentRecord>> GetByTicketIdAsync(long ticketId, CancellationToken cancellationToken = default);
    Task<TicketAttachmentRecord?> GetByIdAsync(long attachmentId, CancellationToken cancellationToken = default);
    Task<TicketAttachmentRecord> CreateAsync(
        long ticketId,
        int uploadedByUserId,
        string originalFileName,
        string storedFileName,
        string contentType,
        long fileSizeBytes,
        string sha256Hash,
        string virusScanStatus,
        CancellationToken cancellationToken = default);
    Task<string?> DeleteAsync(long attachmentId, int actorUserId, CancellationToken cancellationToken = default);
}

public interface IAttachmentService
{
    Task<IReadOnlyList<TicketAttachmentDto>> GetByTicketIdAsync(long ticketId, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketAttachmentDto> UploadAsync(long ticketId, UploadAttachmentInput input, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<AttachmentDownloadResult> DownloadAsync(long ticketId, long attachmentId, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task DeleteAsync(long ticketId, long attachmentId, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
}

public interface IEmailSender
{
    string ProviderName { get; }
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public interface INotificationLogRepository
{
    Task LogAsync(NotificationLog entry, CancellationToken cancellationToken = default);
}

public interface INotificationService
{
    Task NotifyTicketAssignedAsync(TicketDto ticket, string actorName, CancellationToken cancellationToken = default);
    Task NotifyCommentAddedAsync(TicketDto ticket, TicketCommentDto comment, CancellationToken cancellationToken = default);
    Task NotifySlaOverdueAsync(TicketDto ticket, CancellationToken cancellationToken = default);
}

public interface ISlaEscalationRepository
{
    Task<IReadOnlyList<TicketDto>> GetPendingOverdueTicketsAsync(DateTime utcNow, CancellationToken cancellationToken = default);
    Task<bool> MarkEscalatedAsync(long ticketId, int actorUserId, DateTime escalatedAtUtc, CancellationToken cancellationToken = default);
}

public interface ISlaEscalationService
{
    Task<SlaEscalationRunResult> ProcessOverdueTicketsAsync(CancellationToken cancellationToken = default);
}

public interface ITokenSessionRepository
{
    Task StoreRefreshTokenAsync(RefreshToken token, CancellationToken cancellationToken = default);
    Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task RevokeRefreshTokenAsync(long id, DateTime revokedAtUtc, string reason, string? replacedByHash = null, CancellationToken cancellationToken = default);
    Task RevokeRefreshTokenFamilyAsync(Guid familyId, DateTime revokedAtUtc, string reason, CancellationToken cancellationToken = default);
    Task RevokeAllUserRefreshTokensAsync(int userId, DateTime revokedAtUtc, string reason, CancellationToken cancellationToken = default);
    Task RevokeAccessTokenJtiAsync(string jti, int userId, DateTime expiresAtUtc, string reason, CancellationToken cancellationToken = default);
    Task<bool> IsAccessTokenRevokedAsync(string jti, CancellationToken cancellationToken = default);
    Task PurgeExpiredTokensAsync(DateTime utcNow, CancellationToken cancellationToken = default);
}

public interface ITokenRevocationService
{
    Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default);
    Task RevokeAccessTokenAsync(string jti, int userId, DateTime expiresAtUtc, string reason, CancellationToken cancellationToken = default);
}
