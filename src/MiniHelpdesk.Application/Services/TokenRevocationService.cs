using System.Collections.Concurrent;
using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.Application.Services;

public class TokenRevocationService(ITokenSessionRepository sessionRepository) : ITokenRevocationService
{
    private static readonly ConcurrentDictionary<string, DateTime> RevokedCache = new(StringComparer.Ordinal);

    public async Task<bool> IsRevokedAsync(string jti, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return false;
        }

        if (RevokedCache.TryGetValue(jti, out var cachedExpiry))
        {
            if (cachedExpiry > DateTime.UtcNow)
            {
                return true;
            }

            RevokedCache.TryRemove(jti, out _);
        }

        var revokedInDb = await sessionRepository.IsAccessTokenRevokedAsync(jti, cancellationToken);
        if (revokedInDb)
        {
            RevokedCache[jti] = DateTime.UtcNow.AddHours(1);
        }

        return revokedInDb;
    }

    public async Task RevokeAccessTokenAsync(
        string jti,
        int userId,
        DateTime expiresAtUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(jti))
        {
            return;
        }

        RevokedCache[jti] = expiresAtUtc;
        await sessionRepository.RevokeAccessTokenJtiAsync(jti, userId, expiresAtUtc, reason, cancellationToken);
    }
}
