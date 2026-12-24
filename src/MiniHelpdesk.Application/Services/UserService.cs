using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Users;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Domain.Exceptions;
using MiniHelpdesk.Domain.Rules;

namespace MiniHelpdesk.Application.Services;

public class UserService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    ITokenSessionRepository tokenSessionRepository,
    ILogger<UserService> logger) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> GetAllAsync(
        string? role,
        bool? isActive,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);

        if (!string.IsNullOrWhiteSpace(role) && !UserRoles.IsValid(role))
        {
            throw new ValidationException("role", "Role filter must be Admin, Agent, or Requester.");
        }

        var normalizedRole = string.IsNullOrWhiteSpace(role) ? null : UserRoles.Normalize(role);
        var users = await userRepository.GetAllAsync(normalizedRole, isActive, cancellationToken);
        return users.Select(MapToDto).ToArray();
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);
        RequestValidator.ValidateCreateUser(request);

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await userRepository.EmailExistsAsync(normalizedEmail, null, cancellationToken))
        {
            throw new ConflictException($"A user with email '{normalizedEmail}' already exists.");
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = passwordHasher.Hash(request.Password),
            Role = UserRoles.Normalize(request.Role),
            IsActive = true
        };

        var created = await userRepository.CreateAsync(user, cancellationToken);
        logger.LogInformation("User ID {CreatedUserId} ({Role}) created by Admin ID {AdminId}", created.Id, created.Role, currentUser.UserId);
        return MapToDto(created);
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);
        RequestValidator.ValidateUpdateUser(request);

        var existing = await userRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"User with ID {id} was not found.");

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        if (await userRepository.EmailExistsAsync(normalizedEmail, existing.Id, cancellationToken))
        {
            throw new ConflictException($"A user with email '{normalizedEmail}' already exists.");
        }

        var normalizedRole = UserRoles.Normalize(request.Role);
        if (existing.Id == currentUser.UserId && !string.Equals(normalizedRole, UserRoles.Admin, StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("role", "Administrators cannot remove their own Admin role.");
        }

        existing.FullName = request.FullName.Trim();
        existing.Email = normalizedEmail;
        existing.Role = normalizedRole;

        if (!string.IsNullOrEmpty(request.NewPassword))
        {
            existing.PasswordHash = passwordHasher.Hash(request.NewPassword);
        }

        var updated = await userRepository.UpdateAsync(existing, cancellationToken)
            ?? throw new NotFoundException($"User with ID {id} was not found.");

        logger.LogInformation("User ID {UpdatedUserId} updated by Admin ID {AdminId}", updated.Id, currentUser.UserId);
        return MapToDto(updated);
    }

    public async Task SetActiveAsync(int id, SetUserActiveRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);

        if (id == currentUser.UserId && !request.IsActive)
        {
            throw new ValidationException("isActive", "You cannot deactivate your own administrator account.");
        }

        var updated = await userRepository.SetActiveAsync(id, request.IsActive, cancellationToken);
        if (!updated)
        {
            throw new NotFoundException($"User with ID {id} was not found.");
        }

        if (!request.IsActive)
        {
            await tokenSessionRepository.RevokeAllUserRefreshTokensAsync(
                id,
                DateTime.UtcNow,
                $"Account deactivated by Admin ID {currentUser.UserId}",
                cancellationToken);
        }

        logger.LogInformation("User ID {TargetUserId} active state set to {IsActive} by Admin ID {AdminId}", id, request.IsActive, currentUser.UserId);
    }

    public async Task RevokeUserSessionsAsync(int id, CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        EnsureAdmin(currentUser);

        var target = await userRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException($"User with ID {id} was not found.");

        await tokenSessionRepository.RevokeAllUserRefreshTokensAsync(
            target.Id,
            DateTime.UtcNow,
            $"Sessions revoked by Admin ID {currentUser.UserId}",
            cancellationToken);

        logger.LogInformation("All refresh sessions revoked for User ID {TargetUserId} by Admin ID {AdminId}", target.Id, currentUser.UserId);
    }

    private static void EnsureAdmin(CurrentUserContext currentUser)
    {
        if (!TicketAuthorizationRules.CanManageUsers(currentUser.Role))
        {
            throw new ForbiddenException("Only administrators can manage users.");
        }
    }

    private static UserDto MapToDto(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
