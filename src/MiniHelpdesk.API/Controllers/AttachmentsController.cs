using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniHelpdesk.API.Auth;
using MiniHelpdesk.Application.DTOs.Attachments;
using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.API.Controllers;

[ApiController]
[Route("api/v1/tickets/{ticketId:long}/attachments")]
[Authorize]
public class AttachmentsController(IAttachmentService attachmentService) : ControllerBase
{
    private const int MaxBatchFileCount = 10;

    private static readonly HashSet<string> SafeInlineImageMimes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/png",
        "image/jpeg",
        "image/gif",
        "image/webp"
    };

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<TicketAttachmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TicketAttachmentDto>>> GetByTicket(
        long ticketId,
        CancellationToken cancellationToken)
    {
        var items = await attachmentService.GetByTicketIdAsync(ticketId, User.GetCurrentUser(), cancellationToken);
        return Ok(items);
    }

    [HttpPost]
    [RequestSizeLimit(12_582_912)] // 12 MB ceiling for single 10 MB file + multipart overhead
    [ProducesResponseType(typeof(TicketAttachmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketAttachmentDto>> Upload(
        long ticketId,
        IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["file"] = ["A file must be uploaded in the 'file' form field."]
            }));
        }

        await using var stream = file.OpenReadStream();
        var input = new UploadAttachmentInput
        {
            FileName = file.FileName,
            ContentType = file.ContentType,
            FileSizeBytes = file.Length,
            Content = stream
        };

        var created = await attachmentService.UploadAsync(ticketId, input, User.GetCurrentUser(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPost("batch")]
    [RequestSizeLimit(52_428_800)] // 50 MB total ceiling for multi-image/file batch uploads
    [ProducesResponseType(typeof(IReadOnlyList<TicketAttachmentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<TicketAttachmentDto>>> UploadBatch(
        long ticketId,
        [FromForm] List<IFormFile>? files,
        CancellationToken cancellationToken)
    {
        if (files is null || files.Count == 0)
        {
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["files"] = ["At least one file must be uploaded in the 'files' form field."]
            }));
        }

        if (files.Count > MaxBatchFileCount)
        {
            return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["files"] = [$"You can upload at most {MaxBatchFileCount} files per request."]
            }));
        }

        var currentUser = User.GetCurrentUser();
        var uploaded = new List<TicketAttachmentDto>(files.Count);

        foreach (var file in files)
        {
            await using var stream = file.OpenReadStream();
            var input = new UploadAttachmentInput
            {
                FileName = file.FileName,
                ContentType = file.ContentType,
                FileSizeBytes = file.Length,
                Content = stream
            };

            var item = await attachmentService.UploadAsync(ticketId, input, currentUser, cancellationToken);
            uploaded.Add(item);
        }

        return StatusCode(StatusCodes.Status201Created, uploaded);
    }

    [HttpGet("{attachmentId:long}/preview")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PreviewImage(
        long ticketId,
        long attachmentId,
        CancellationToken cancellationToken)
    {
        var result = await attachmentService.DownloadAsync(ticketId, attachmentId, User.GetCurrentUser(), cancellationToken);
        if (!SafeInlineImageMimes.Contains(result.ContentType))
        {
            result.Dispose();
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Preview Not Supported",
                Detail = "Inline preview is only supported for PNG, JPEG, GIF, and WEBP images."
            });
        }

        Response.Headers["Cache-Control"] = "private, max-age=300";
        return File(result.Content, result.ContentType);
    }

    [HttpGet("{attachmentId:long}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        long ticketId,
        long attachmentId,
        CancellationToken cancellationToken)
    {
        var result = await attachmentService.DownloadAsync(ticketId, attachmentId, User.GetCurrentUser(), cancellationToken);
        return File(result.Content, result.ContentType, result.OriginalFileName);
    }

    [HttpDelete("{attachmentId:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(
        long ticketId,
        long attachmentId,
        CancellationToken cancellationToken)
    {
        await attachmentService.DeleteAsync(ticketId, attachmentId, User.GetCurrentUser(), cancellationToken);
        return NoContent();
    }
}
