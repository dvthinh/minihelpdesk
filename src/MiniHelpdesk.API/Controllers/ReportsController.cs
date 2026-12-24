using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniHelpdesk.API.Auth;
using MiniHelpdesk.Application.DTOs.Reports;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.API.Controllers;

[ApiController]
[Route("api/v1/reports")]
[Authorize(Roles = UserRoles.Admin)]
public class ReportsController(IReportService reportService) : ControllerBase
{
    [HttpGet("tickets-by-status")]
    [ProducesResponseType(typeof(IReadOnlyList<ReportCountItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReportCountItemDto>>> TicketsByStatus(
        [FromQuery] ReportFilterRequest filter,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetTicketsByStatusAsync(filter, User.GetCurrentUser(), cancellationToken);
        return Ok(data);
    }

    [HttpGet("tickets-by-priority")]
    [ProducesResponseType(typeof(IReadOnlyList<ReportCountItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReportCountItemDto>>> TicketsByPriority(
        [FromQuery] ReportFilterRequest filter,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetTicketsByPriorityAsync(filter, User.GetCurrentUser(), cancellationToken);
        return Ok(data);
    }

    [HttpGet("tickets-by-category")]
    [ProducesResponseType(typeof(IReadOnlyList<ReportCountItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ReportCountItemDto>>> TicketsByCategory(
        [FromQuery] ReportFilterRequest filter,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetTicketsByCategoryAsync(filter, User.GetCurrentUser(), cancellationToken);
        return Ok(data);
    }

    [HttpGet("agent-performance")]
    [ProducesResponseType(typeof(IReadOnlyList<AgentPerformanceDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AgentPerformanceDto>>> AgentPerformance(
        [FromQuery] ReportFilterRequest filter,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetAgentPerformanceAsync(filter, User.GetCurrentUser(), cancellationToken);
        return Ok(data);
    }

    [HttpGet("export-csv")]
    [Produces("text/csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] ExportCsvFilterRequest filter,
        CancellationToken cancellationToken)
    {
        var csvBytes = await reportService.ExportTicketsCsvAsync(filter, User.GetCurrentUser(), cancellationToken);
        var fileName = $"minihelpdesk-tickets-{DateTime.UtcNow:yyyyMMdd-HHmmss}.csv";
        return File(csvBytes, "text/csv; charset=utf-8", fileName);
    }
}
