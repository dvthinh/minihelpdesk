using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniHelpdesk.Application.DTOs.Notifications;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.API.Controllers;

[ApiController]
[Route("api/v1/sla")]
[Authorize(Roles = UserRoles.Admin)]
public class SlaController(ISlaEscalationService slaEscalationService) : ControllerBase
{
    [HttpPost("run-escalations")]
    [ProducesResponseType(typeof(SlaEscalationRunResult), StatusCodes.Status200OK)]
    public async Task<ActionResult<SlaEscalationRunResult>> RunEscalations(CancellationToken cancellationToken)
    {
        var result = await slaEscalationService.ProcessOverdueTicketsAsync(cancellationToken);
        return Ok(result);
    }
}
