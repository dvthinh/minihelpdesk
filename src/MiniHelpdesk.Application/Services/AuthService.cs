using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Exceptions;

namespace MiniHelpdesk.Application.Services;

public class AuthService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateLogin(request);

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);

        if (user is null || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            logger.LogWarning("Failed login attempt for email domain {Domain}", ExtractDomain(normalizedEmail));
            throw new UnauthorizedException("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            logger.LogWarning("Blocked login for inactive user ID {UserId}", user.Id);
            throw new ForbiddenException("Your account has been deactivated. Contact an administrator.");
        }

        var (token, expiresAtUtc) = jwtTokenGenerator.GenerateToken(user);
        logger.LogInformation("User ID {UserId} authenticated with role {Role}", user.Id, user.Role);

        return new LoginResponse
        {
            AccessToken = token,
            TokenType = "Bearer",
            ExpiresAtUtc = expiresAtUtc,
            User = new UserProfileDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Role = user.Role,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            }
        };
    }

    public async Task<UserProfileDto> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("User account was not found.");

        if (!user.IsActive)
        {
            throw new ForbiddenException("Your account has been deactivated.");
        }

        return new UserProfileDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        };
    }

    private static string ExtractDomain(string email)
    {
        var atIndex = email.IndexOf('@');
        return atIndex >= 0 && atIndex < email.Length - 1 ? email[(atIndex + 1)..] : "unknown";
    }
}
