using System.Security.Claims;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Domain.Exceptions;

namespace MiniHelpdesk.API.Auth;

public static class ClaimsPrincipalExtensions
{
    public static CurrentUserContext GetCurrentUser(this ClaimsPrincipal principal)
    {
        var userIdRaw = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? principal.FindFirstValue("sub");

        if (!int.TryParse(userIdRaw, out var userId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        var email = principal.FindFirstValue(ClaimTypes.Email)
                    ?? principal.FindFirstValue("email")
                    ?? string.Empty;
        var fullName = principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
        var role = principal.FindFirstValue(ClaimTypes.Role)
                   ?? throw new UnauthorizedException("User role claim is missing.");

        return new CurrentUserContext(userId, email, fullName, role);
    }
}
