using Dapper;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class TokenSessionRepository(ISqlConnectionFactory connectionFactory) : ITokenSessionRepository
{
    public async Task StoreRefreshTokenAsync(RefreshToken token, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.RefreshTokens (UserId, TokenHash, FamilyId, ExpiresAt, CreatedAt)
            VALUES (@UserId, @TokenHash, @FamilyId, @ExpiresAt, @CreatedAt);
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            token.UserId,
            token.TokenHash,
            token.FamilyId,
            token.ExpiresAt,
            token.CreatedAt
        }, cancellationToken: cancellationToken));
    }

    public async Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT Id, UserId, TokenHash, FamilyId, ExpiresAt, CreatedAt, RevokedAt, ReplacedByTokenHash, RevokedReason
            FROM dbo.RefreshTokens
            WHERE TokenHash = @TokenHash;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<RefreshToken>(
            new CommandDefinition(sql, new { TokenHash = tokenHash }, cancellationToken: cancellationToken));
    }

    public async Task RevokeRefreshTokenAsync(
        long id,
        DateTime revokedAtUtc,
        string reason,
        string? replacedByHash = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.RefreshTokens
            SET RevokedAt = @RevokedAt,
                RevokedReason = @Reason,
                ReplacedByTokenHash = ISNULL(@ReplacedByHash, ReplacedByTokenHash)
            WHERE Id = @Id AND RevokedAt IS NULL;
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            RevokedAt = revokedAtUtc,
            Reason = reason,
            ReplacedByHash = replacedByHash
        }, cancellationToken: cancellationToken));
    }

    public async Task RevokeRefreshTokenFamilyAsync(
        Guid familyId,
        DateTime revokedAtUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.RefreshTokens
            SET RevokedAt = @RevokedAt,
                RevokedReason = @Reason
            WHERE FamilyId = @FamilyId AND RevokedAt IS NULL;
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            FamilyId = familyId,
            RevokedAt = revokedAtUtc,
            Reason = reason
        }, cancellationToken: cancellationToken));
    }

    public async Task RevokeAllUserRefreshTokensAsync(
        int userId,
        DateTime revokedAtUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.RefreshTokens
            SET RevokedAt = @RevokedAt,
                RevokedReason = @Reason
            WHERE UserId = @UserId AND RevokedAt IS NULL;
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            UserId = userId,
            RevokedAt = revokedAtUtc,
            Reason = reason
        }, cancellationToken: cancellationToken));
    }

    public async Task RevokeAccessTokenJtiAsync(
        string jti,
        int userId,
        DateTime expiresAtUtc,
        string reason,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            IF NOT EXISTS (SELECT 1 FROM dbo.RevokedAccessTokens WHERE Jti = @Jti)
            BEGIN
                INSERT INTO dbo.RevokedAccessTokens (Jti, UserId, ExpiresAt, RevokedAt, Reason)
                VALUES (@Jti, @UserId, @ExpiresAt, SYSUTCDATETIME(), @Reason);
            END
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            Jti = jti,
            UserId = userId,
            ExpiresAt = expiresAtUtc,
            Reason = reason
        }, cancellationToken: cancellationToken));
    }

    public async Task<bool> IsAccessTokenRevokedAsync(string jti, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM dbo.RevokedAccessTokens
                WHERE Jti = @Jti AND ExpiresAt > SYSUTCDATETIME()
            ) THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { Jti = jti }, cancellationToken: cancellationToken));
    }

    public async Task PurgeExpiredTokensAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        const string sql = """
            DELETE FROM dbo.RevokedAccessTokens WHERE ExpiresAt <= @Now;
            DELETE FROM dbo.RefreshTokens WHERE ExpiresAt <= DATEADD(DAY, -7, @Now);
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new { Now = utcNow }, cancellationToken: cancellationToken));
    }
}
