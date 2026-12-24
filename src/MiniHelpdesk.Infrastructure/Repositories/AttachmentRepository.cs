using System.Data;
using Dapper;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class AttachmentRepository(ISqlConnectionFactory connectionFactory) : IAttachmentRepository
{
    public async Task<IReadOnlyList<TicketAttachmentRecord>> GetByTicketIdAsync(long ticketId, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<TicketAttachmentRecord>(
            new CommandDefinition(
                "dbo.sp_Attachment_GetByTicket",
                new { TicketId = ticketId },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<TicketAttachmentRecord?> GetByIdAsync(long attachmentId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                a.Id,
                a.TicketId,
                a.UploadedByUserId,
                u.FullName AS UploadedByName,
                a.OriginalFileName,
                a.StoredFileName,
                a.ContentType,
                a.FileSizeBytes,
                a.Sha256Hash,
                a.VirusScanStatus,
                a.CreatedAt
            FROM dbo.TicketAttachments AS a
            INNER JOIN dbo.Users AS u ON u.Id = a.UploadedByUserId
            WHERE a.Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<TicketAttachmentRecord>(
            new CommandDefinition(sql, new { Id = attachmentId }, cancellationToken: cancellationToken));
    }

    public async Task<TicketAttachmentRecord> CreateAsync(
        long ticketId,
        int uploadedByUserId,
        string originalFileName,
        string storedFileName,
        string contentType,
        long fileSizeBytes,
        string sha256Hash,
        string virusScanStatus,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketAttachmentRecord>(
            new CommandDefinition(
                "dbo.sp_Attachment_Create",
                new
                {
                    TicketId = ticketId,
                    UploadedByUserId = uploadedByUserId,
                    OriginalFileName = originalFileName,
                    StoredFileName = storedFileName,
                    ContentType = contentType,
                    FileSizeBytes = fileSizeBytes,
                    Sha256Hash = sha256Hash,
                    VirusScanStatus = virusScanStatus
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<string?> DeleteAsync(long attachmentId, int actorUserId, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<string>(
            new CommandDefinition(
                "dbo.sp_Attachment_Delete",
                new { AttachmentId = attachmentId, ActorUserId = actorUserId },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }
}
