using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniHelpdesk.API.Auth;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.API.Controllers;

[ApiController]
[Route("api/v1/tickets")]
[Authorize]
public class TicketsController(ITicketService ticketService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TicketDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResult<TicketDto>>> Search(
        [FromQuery] TicketSearchRequest request,
        CancellationToken cancellationToken)
    {
        var result = await ticketService.SearchAsync(request, User.GetCurrentUser(), cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TicketDto>> GetById(long id, CancellationToken cancellationToken)
    {
        var ticket = await ticketService.GetByIdAsync(id, User.GetCurrentUser(), cancellationToken);
        return Ok(ticket);
    }

    [HttpPost]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TicketDto>> Create(
        [FromBody] CreateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var created = await ticketService.CreateAsync(request, User.GetCurrentUser(), cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketDto>> Update(
        long id,
        [FromBody] UpdateTicketRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await ticketService.UpdateAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:long}/status")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Agent}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketDto>> ChangeStatus(
        long id,
        [FromBody] ChangeTicketStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await ticketService.ChangeStatusAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:long}/priority")]
    [Authorize(Roles = $"{UserRoles.Admin},{UserRoles.Agent}")]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketDto>> ChangePriority(
        long id,
        [FromBody] ChangeTicketPriorityRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await ticketService.ChangePriorityAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:long}/assign")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(typeof(TicketDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TicketDto>> Assign(
        long id,
        [FromBody] AssignTicketRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await ticketService.AssignAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return Ok(updated);
    }

    [HttpGet("{id:long}/history")]
    [ProducesResponseType(typeof(IReadOnlyList<TicketHistoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TicketHistoryDto>>> GetHistory(long id, CancellationToken cancellationToken)
    {
        var history = await ticketService.GetHistoryAsync(id, User.GetCurrentUser(), cancellationToken);
        return Ok(history);
    }

    [HttpGet("{id:long}/comments")]
    [ProducesResponseType(typeof(IReadOnlyList<TicketCommentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<TicketCommentDto>>> GetComments(long id, CancellationToken cancellationToken)
    {
        var comments = await ticketService.GetCommentsAsync(id, User.GetCurrentUser(), cancellationToken);
        return Ok(comments);
    }

    [HttpPost("{id:long}/comments")]
    [ProducesResponseType(typeof(TicketCommentDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<TicketCommentDto>> AddComment(
        long id,
        [FromBody] AddCommentRequest request,
        CancellationToken cancellationToken)
    {
        var comment = await ticketService.AddCommentAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, comment);
    }
}
