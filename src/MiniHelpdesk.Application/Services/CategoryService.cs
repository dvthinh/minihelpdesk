using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Exceptions;
using MiniHelpdesk.Domain.Rules;

namespace MiniHelpdesk.Application.Services;

public class CategoryService(
    ICategoryRepository categoryRepository,
    ILogger<CategoryService> logger) : ICategoryService
{
    public Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool? onlyActive = null, CancellationToken cancellationToken = default)
    {
        return categoryRepository.GetAllAsync(onlyActive, cancellationToken);
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);
        RequestValidator.ValidateCategory(request.Name, request.Description);

        var name = request.Name.Trim();
        if (await categoryRepository.NameExistsAsync(name, null, cancellationToken))
        {
            throw new ConflictException($"A category named '{name}' already exists.");
        }

        var created = await categoryRepository.CreateAsync(name, request.Description?.Trim(), cancellationToken);
        logger.LogInformation("Category ID {CategoryId} created by Admin ID {UserId}", created.Id, currentUser.UserId);
        return created;
    }

    public async Task<CategoryDto> UpdateAsync(int id, UpdateCategoryRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);
        RequestValidator.ValidateCategory(request.Name, request.Description);

        var existing = await categoryRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Category with ID {id} was not found.");

        var name = request.Name.Trim();
        if (await categoryRepository.NameExistsAsync(name, existing.Id, cancellationToken))
        {
            throw new ConflictException($"A category named '{name}' already exists.");
        }

        var updated = await categoryRepository.UpdateAsync(id, name, request.Description?.Trim(), cancellationToken)
            ?? throw new NotFoundException($"Category with ID {id} was not found.");

        logger.LogInformation("Category ID {CategoryId} updated by Admin ID {UserId}", updated.Id, currentUser.UserId);
        return updated;
    }

    public async Task SetActiveAsync(int id, SetCategoryActiveRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);

        var updated = await categoryRepository.SetActiveAsync(id, request.IsActive, cancellationToken);
        if (!updated)
        {
            throw new NotFoundException($"Category with ID {id} was not found.");
        }

        logger.LogInformation("Category ID {CategoryId} active state set to {IsActive} by Admin ID {UserId}", id, request.IsActive, currentUser.UserId);
    }

    private static void EnsureAdmin(CurrentUserContext currentUser)
    {
        if (!TicketAuthorizationRules.CanManageCategories(currentUser.Role))
        {
            throw new ForbiddenException("Only administrators can manage categories.");
        }
    }
}
