using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniHelpdesk.API.Auth;
using MiniHelpdesk.Application.DTOs.Users;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.API.Controllers;

[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = UserRoles.Admin)]
public class UsersController(IUserService userService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<UserDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAll(
        [FromQuery] string? role,
        [FromQuery] bool? isActive,
        CancellationToken cancellationToken)
    {
        var users = await userService.GetAllAsync(role, isActive, User.GetCurrentUser(), cancellationToken);
        return Ok(users);
    }

    [HttpPost]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create(
        [FromBody] CreateUserRequest request,
        CancellationToken cancellationToken)
    {
        var created = await userService.CreateAsync(request, User.GetCurrentUser(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(UserDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> Update(
        int id,
        [FromBody] UpdateUserRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await userService.UpdateAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/active")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetActive(
        int id,
        [FromBody] SetUserActiveRequest request,
        CancellationToken cancellationToken)
    {
        await userService.SetActiveAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:int}/revoke-sessions")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RevokeSessions(int id, CancellationToken cancellationToken)
    {
        await userService.RevokeUserSessionsAsync(id, User.GetCurrentUser(), cancellationToken);
        return NoContent();
    }
}
