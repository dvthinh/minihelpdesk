using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniHelpdesk.API.Auth;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.API.Controllers;

[ApiController]
[Route("api/v1/categories")]
[Authorize]
public class CategoriesController(ICategoryService categoryService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<CategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoryDto>>> GetAll(
        [FromQuery] bool? onlyActive,
        CancellationToken cancellationToken)
    {
        var categories = await categoryService.GetAllAsync(onlyActive, cancellationToken);
        return Ok(categories);
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryDto>> Create(
        [FromBody] CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var created = await categoryService.CreateAsync(request, User.GetCurrentUser(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(typeof(CategoryDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<CategoryDto>> Update(
        int id,
        [FromBody] UpdateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await categoryService.UpdateAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{id:int}/active")]
    [Authorize(Roles = UserRoles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> SetActive(
        int id,
        [FromBody] SetCategoryActiveRequest request,
        CancellationToken cancellationToken)
    {
        await categoryService.SetActiveAsync(id, request, User.GetCurrentUser(), cancellationToken);
        return NoContent();
    }
}
