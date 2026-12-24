using Dapper;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class UserRepository(ISqlConnectionFactory connectionFactory) : IUserRepository
{
    public async Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT Id, FullName, Email, PasswordHash, Role, IsActive, CreatedAt
            FROM dbo.Users
            WHERE Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT Id, FullName, Email, PasswordHash, Role, IsActive, CreatedAt
            FROM dbo.Users
            WHERE LOWER(Email) = LOWER(@Email);
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition(sql, new { Email = email }, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<User>> GetAllAsync(
        string? role = null,
        bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT Id, FullName, Email, PasswordHash, Role, IsActive, CreatedAt
            FROM dbo.Users
            WHERE (@Role IS NULL OR Role = @Role)
              AND (@IsActive IS NULL OR IsActive = @IsActive)
            ORDER BY CreatedAt DESC, Id DESC;
            """;

        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<User>(
            new CommandDefinition(sql, new { Role = role, IsActive = isActive }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<bool> EmailExistsAsync(
        string email,
        int? excludeUserId = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.Users
                WHERE LOWER(Email) = LOWER(@Email)
                  AND (@ExcludeUserId IS NULL OR Id <> @ExcludeUserId)
            ) THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { Email = email, ExcludeUserId = excludeUserId }, cancellationToken: cancellationToken));
    }

    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt)
            VALUES (@FullName, @Email, @PasswordHash, @Role, @IsActive, SYSUTCDATETIME());

            SELECT Id, FullName, Email, PasswordHash, Role, IsActive, CreatedAt
            FROM dbo.Users
            WHERE Id = CAST(SCOPE_IDENTITY() AS INT);
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<User>(
            new CommandDefinition(sql, new
            {
                user.FullName,
                user.Email,
                user.PasswordHash,
                user.Role,
                user.IsActive
            }, cancellationToken: cancellationToken));
    }

    public async Task<User?> UpdateAsync(User user, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Users
            SET FullName = @FullName,
                Email = @Email,
                PasswordHash = @PasswordHash,
                Role = @Role
            WHERE Id = @Id;

            SELECT Id, FullName, Email, PasswordHash, Role, IsActive, CreatedAt
            FROM dbo.Users
            WHERE Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<User>(
            new CommandDefinition(sql, new
            {
                user.Id,
                user.FullName,
                user.Email,
                user.PasswordHash,
                user.Role
            }, cancellationToken: cancellationToken));
    }

    public async Task<bool> UpdatePasswordHashAsync(int id, string passwordHash, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Users
            SET PasswordHash = @PasswordHash
            WHERE Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        var affected = await conn.ExecuteAsync(
            new CommandDefinition(sql, new { Id = id, PasswordHash = passwordHash }, cancellationToken: cancellationToken));
        return affected > 0;
    }

    public async Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Users
            SET IsActive = @IsActive
            WHERE Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        var affected = await conn.ExecuteAsync(
            new CommandDefinition(sql, new { Id = id, IsActive = isActive }, cancellationToken: cancellationToken));
        return affected > 0;
    }
}
