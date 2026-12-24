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
    [RequestSizeLimit(12_582_912)] // 12 MB request ceiling for 10 MB max file payload + multipart overhead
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
