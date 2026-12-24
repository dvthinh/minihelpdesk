using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Domain.Exceptions;

namespace MiniHelpdesk.Application.Services;

public class AuthService(
    IUserRepository userRepository,
    IPasswordHasher passwordHasher,
    IJwtTokenGenerator jwtTokenGenerator,
    ITokenSessionRepository tokenSessionRepository,
    ITokenRevocationService tokenRevocationService,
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

        var response = await IssueSessionTokensAsync(user, Guid.NewGuid(), cancellationToken);
        logger.LogInformation("User ID {UserId} authenticated with role {Role}", user.Id, user.Role);
        return response;
    }

    public async Task<LoginResponse> RefreshAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new UnauthorizedException("Refresh token is required.");
        }

        var now = DateTime.UtcNow;
        var tokenHash = ComputeSha256(refreshToken.Trim());
        var stored = await tokenSessionRepository.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);

        if (stored is null)
        {
            throw new UnauthorizedException("Invalid refresh token.");
        }

        if (stored.IsRevoked)
        {
            // Token reuse detected: revoke the entire token family to protect against replay/theft
            logger.LogWarning(
                "Refresh token reuse detected for User ID {UserId}, Family {FamilyId}; revoking entire family.",
                stored.UserId, stored.FamilyId);
            await tokenSessionRepository.RevokeRefreshTokenFamilyAsync(
                stored.FamilyId,
                now,
                "Refresh token reuse detected",
                cancellationToken);
            throw new UnauthorizedException("Session has been revoked due to suspicious token reuse. Please sign in again.");
        }

        if (stored.IsExpired(now))
        {
            throw new UnauthorizedException("Refresh token has expired. Please sign in again.");
        }

        var user = await userRepository.GetByIdAsync(stored.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            await tokenSessionRepository.RevokeAllUserRefreshTokensAsync(stored.UserId, now, "User inactive", cancellationToken);
            throw new ForbiddenException("Your account has been deactivated.");
        }

        // Rotate refresh token within the same family
        var (rawNewRefreshToken, newRefreshHash, refreshExpiresAt) = CreateRefreshTokenMaterial(now);
        await tokenSessionRepository.RevokeRefreshTokenAsync(
            stored.Id,
            now,
            "Rotated",
            replacedByHash: newRefreshHash,
            cancellationToken);

        await tokenSessionRepository.StoreRefreshTokenAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = newRefreshHash,
            FamilyId = stored.FamilyId,
            ExpiresAt = refreshExpiresAt,
            CreatedAt = now
        }, cancellationToken);

        var (accessToken, _, accessExpiresAt) = jwtTokenGenerator.GenerateToken(user);
        logger.LogInformation("Refreshed session for User ID {UserId}", user.Id);

        return BuildLoginResponse(user, accessToken, accessExpiresAt, rawNewRefreshToken, refreshExpiresAt);
    }

    public async Task LogoutAsync(
        int? userId,
        string? accessTokenJti,
        DateTime? accessTokenExpiresAtUtc,
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(accessTokenJti) && userId.HasValue)
        {
            var expiry = accessTokenExpiresAtUtc ?? now.AddHours(2);
            await tokenRevocationService.RevokeAccessTokenAsync(
                accessTokenJti,
                userId.Value,
                expiry,
                "User logout",
                cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var tokenHash = ComputeSha256(refreshToken.Trim());
            var stored = await tokenSessionRepository.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);
            if (stored is not null && !stored.IsRevoked)
            {
                await tokenSessionRepository.RevokeRefreshTokenAsync(stored.Id, now, "User logout", null, cancellationToken);
            }
        }
    }

    public async Task RevokeAllSessionsAsync(
        int userId,
        string? currentAccessTokenJti,
        DateTime? currentAccessTokenExpiresAtUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        await tokenSessionRepository.RevokeAllUserRefreshTokensAsync(userId, now, reason, cancellationToken);

        if (!string.IsNullOrWhiteSpace(currentAccessTokenJti))
        {
            await tokenRevocationService.RevokeAccessTokenAsync(
                currentAccessTokenJti,
                userId,
                currentAccessTokenExpiresAtUtc ?? now.AddHours(2),
                reason,
                cancellationToken);
        }

        logger.LogInformation("All sessions revoked for User ID {UserId}: {Reason}", userId, reason);
    }

    public async Task<LoginResponse> ChangePasswordAsync(
        int userId,
        ChangePasswordRequest request,
        string? currentAccessTokenJti,
        DateTime? currentAccessTokenExpiresAtUtc,
        CancellationToken cancellationToken = default)
    {
        RequestValidator.ValidateChangePassword(request);

        var user = await userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("User account was not found.");

        if (!user.IsActive)
        {
            throw new ForbiddenException("Your account has been deactivated.");
        }

        if (!passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw new ValidationException("currentPassword", "Current password is incorrect.");
        }

        var newHash = passwordHasher.Hash(request.NewPassword);
        await userRepository.UpdatePasswordHashAsync(user.Id, newHash, cancellationToken);

        // Enterprise session hygiene: invalidate all previous refresh sessions & prior JWT, then issue fresh session tokens
        var now = DateTime.UtcNow;
        await tokenSessionRepository.RevokeAllUserRefreshTokensAsync(user.Id, now, "Password changed", cancellationToken);
        if (!string.IsNullOrWhiteSpace(currentAccessTokenJti))
        {
            await tokenRevocationService.RevokeAccessTokenAsync(
                currentAccessTokenJti,
                user.Id,
                currentAccessTokenExpiresAtUtc ?? now.AddHours(2),
                "Password changed",
                cancellationToken);
        }

        var freshSession = await IssueSessionTokensAsync(user, Guid.NewGuid(), cancellationToken);
        logger.LogInformation("User ID {UserId} changed password and rotated active session.", user.Id);
        return freshSession;
    }

    public async Task<UserProfileDto> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("User account was not found.");

        if (!user.IsActive)
        {
            throw new ForbiddenException("Your account has been deactivated.");
        }

        return MapUserProfile(user);
    }

    private async Task<LoginResponse> IssueSessionTokensAsync(User user, Guid familyId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var (accessToken, _, accessExpiresAt) = jwtTokenGenerator.GenerateToken(user);
        var (rawRefreshToken, refreshHash, refreshExpiresAt) = CreateRefreshTokenMaterial(now);

        await tokenSessionRepository.StoreRefreshTokenAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            FamilyId = familyId,
            ExpiresAt = refreshExpiresAt,
            CreatedAt = now
        }, cancellationToken);

        return BuildLoginResponse(user, accessToken, accessExpiresAt, rawRefreshToken, refreshExpiresAt);
    }

    private (string RawToken, string TokenHash, DateTime ExpiresAtUtc) CreateRefreshTokenMaterial(DateTime utcNow)
    {
        var rawBytes = RandomNumberGenerator.GetBytes(48);
        var rawToken = Convert.ToBase64String(rawBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var hash = ComputeSha256(rawToken);
        var expiresAt = utcNow.AddDays(Math.Max(1, jwtTokenGenerator.RefreshTokenExpirationDays));
        return (rawToken, hash, expiresAt);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static LoginResponse BuildLoginResponse(
        User user,
        string accessToken,
        DateTime accessExpiresAt,
        string refreshToken,
        DateTime refreshExpiresAt) => new()
    {
        AccessToken = accessToken,
        TokenType = "Bearer",
        ExpiresAtUtc = accessExpiresAt,
        RefreshToken = refreshToken,
        RefreshTokenExpiresAtUtc = refreshExpiresAt,
        User = MapUserProfile(user)
    };

    private static UserProfileDto MapUserProfile(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };

    private static string ExtractDomain(string email)
    {
        var atIndex = email.IndexOf('@');
        return atIndex >= 0 && atIndex < email.Length - 1 ? email[(atIndex + 1)..] : "unknown";
    }
}
