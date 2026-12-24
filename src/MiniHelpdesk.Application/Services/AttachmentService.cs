using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;
using MiniHelpdesk.Domain.Rules;

namespace MiniHelpdesk.Application.Services;

public class AttachmentService(
    ITicketRepository ticketRepository,
    IAttachmentRepository attachmentRepository,
    IFileStorageService fileStorageService,
    IVirusScanner virusScanner,
    ILogger<AttachmentService> logger) : IAttachmentService
{
    public async Task<IReadOnlyList<TicketAttachmentDto>> GetByTicketIdAsync(
        long ticketId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        await EnsureCanAccessTicketAsync(ticketId, currentUser, cancellationToken);
        var records = await attachmentRepository.GetByTicketIdAsync(ticketId, cancellationToken);
        return records.Select(MapToPublicDto).ToArray();
    }

    public async Task<TicketAttachmentDto> UploadAsync(
        long ticketId,
        UploadAttachmentInput input,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        var ticket = await EnsureCanAccessTicketAsync(ticketId, currentUser, cancellationToken);

        var safeFileName = AttachmentValidationRules.SanitizeFileName(input.FileName);

        // Buffer into memory (bounded by max 10 MB size check first) to inspect signature, hash, and virus scan cleanly
        if (input.FileSizeBytes <= 0 || input.FileSizeBytes > AttachmentValidationRules.DefaultMaxFileSizeBytes)
        {
            AttachmentValidationRules.ValidateMetadataAndSignature(safeFileName, input.ContentType, input.FileSizeBytes, ReadOnlySpan<byte>.Empty);
        }

        await using var buffer = new MemoryStream((int)Math.Min(input.FileSizeBytes, AttachmentValidationRules.DefaultMaxFileSizeBytes));
        await input.Content.CopyToAsync(buffer, cancellationToken);
        var actualSize = buffer.Length;

        var headerLength = (int)Math.Min(32, actualSize);
        var headerBytes = new byte[headerLength];
        buffer.Position = 0;
        if (headerLength > 0)
        {
            await buffer.ReadExactlyAsync(headerBytes.AsMemory(0, headerLength), cancellationToken);
        }

        AttachmentValidationRules.ValidateMetadataAndSignature(
            safeFileName,
            input.ContentType,
            actualSize,
            headerBytes);

        // Run pluggable virus-scan hook before persisting anything to disk or database
        buffer.Position = 0;
        var scanResult = await virusScanner.ScanAsync(buffer, safeFileName, cancellationToken);
        if (!scanResult.IsClean)
        {
            logger.LogWarning(
                "Rejected attachment upload on Ticket {TicketCode} by User ID {UserId}: scanner {Scanner} detected threat {Threat}",
                ticket.TicketCode, currentUser.UserId, scanResult.ScannerName, scanResult.ThreatName ?? "Unknown");
            throw new ValidationException("file", $"Upload rejected by security scan ({scanResult.ThreatName ?? "malware detected"}).");
        }

        // Compute SHA-256 digest
        buffer.Position = 0;
        var hashBytes = await SHA256.HashDataAsync(buffer, cancellationToken);
        var sha256 = Convert.ToHexString(hashBytes).ToLowerInvariant();

        // Persist outside wwwroot under a randomized storage filename
        buffer.Position = 0;
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = await fileStorageService.SaveAsync(buffer, extension, cancellationToken);

        try
        {
            var scanLabel = $"Clean ({scanResult.ScannerName})";
            if (scanLabel.Length > 30) scanLabel = scanLabel[..30];

            var created = await attachmentRepository.CreateAsync(
                ticketId,
                currentUser.UserId,
                safeFileName,
                storedFileName,
                input.ContentType.Split(';')[0].Trim(),
                actualSize,
                sha256,
                scanLabel,
                cancellationToken);

            logger.LogInformation(
                "Attachment ID {AttachmentId} ({Size} bytes) uploaded to Ticket {TicketCode} by User ID {UserId}",
                created.Id, actualSize, ticket.TicketCode, currentUser.UserId);

            return MapToPublicDto(created);
        }
        catch
        {
            await fileStorageService.DeleteAsync(storedFileName, CancellationToken.None);
            throw;
        }
    }

    public async Task<AttachmentDownloadResult> DownloadAsync(
        long ticketId,
        long attachmentId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        await EnsureCanAccessTicketAsync(ticketId, currentUser, cancellationToken);

        var attachment = await attachmentRepository.GetByIdAsync(attachmentId, cancellationToken);
        if (attachment is null || attachment.TicketId != ticketId)
        {
            throw new NotFoundException($"Attachment with ID {attachmentId} was not found for this ticket.");
        }

        var stream = await fileStorageService.OpenReadAsync(attachment.StoredFileName, cancellationToken)
            ?? throw new NotFoundException("Attachment file content could not be located in storage.");

        return new AttachmentDownloadResult
        {
            OriginalFileName = attachment.OriginalFileName,
            ContentType = attachment.ContentType,
            Content = stream
        };
    }

    public async Task DeleteAsync(
        long ticketId,
        long attachmentId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        await EnsureCanAccessTicketAsync(ticketId, currentUser, cancellationToken);

        var attachment = await attachmentRepository.GetByIdAsync(attachmentId, cancellationToken);
        if (attachment is null || attachment.TicketId != ticketId)
        {
            throw new NotFoundException($"Attachment with ID {attachmentId} was not found for this ticket.");
        }

        var isAdmin = string.Equals(currentUser.Role, UserRoles.Admin, StringComparison.OrdinalIgnoreCase);
        if (!isAdmin && attachment.UploadedByUserId != currentUser.UserId)
        {
            throw new ForbiddenException("Only administrators or the original uploader can delete an attachment.");
        }

        var storedName = await attachmentRepository.DeleteAsync(attachmentId, currentUser.UserId, cancellationToken);
        if (!string.IsNullOrWhiteSpace(storedName))
        {
            await fileStorageService.DeleteAsync(storedName, cancellationToken);
        }

        logger.LogInformation("Attachment ID {AttachmentId} deleted by User ID {UserId}", attachmentId, currentUser.UserId);
    }

    private async Task<DTOs.Tickets.TicketDto> EnsureCanAccessTicketAsync(
        long ticketId,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken)
    {
        var ticket = await ticketRepository.GetByIdAsync(ticketId, cancellationToken)
            ?? throw new NotFoundException($"Ticket with ID {ticketId} was not found.");

        if (!TicketAuthorizationRules.CanViewTicket(
                currentUser.UserId,
                currentUser.Role,
                ticket.CreatedByUserId,
                ticket.AssignedUserId))
        {
            throw new ForbiddenException("You do not have permission to access attachments on this ticket.");
        }

        return ticket;
    }

    private static TicketAttachmentDto MapToPublicDto(TicketAttachmentRecord record) => new()
    {
        Id = record.Id,
        TicketId = record.TicketId,
        UploadedByUserId = record.UploadedByUserId,
        UploadedByName = record.UploadedByName,
        OriginalFileName = record.OriginalFileName,
        ContentType = record.ContentType,
        FileSizeBytes = record.FileSizeBytes,
        Sha256Hash = record.Sha256Hash,
        VirusScanStatus = record.VirusScanStatus,
        CreatedAt = record.CreatedAt
    };
}
