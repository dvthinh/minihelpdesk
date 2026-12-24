using Dapper;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class CategoryRepository(ISqlConnectionFactory connectionFactory) : ICategoryRepository
{
    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool? onlyActive = null, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                c.Id,
                c.Name,
                c.Description,
                c.IsActive,
                COUNT(t.Id) AS TicketCount,
                c.CreatedAt
            FROM dbo.Categories AS c
            LEFT JOIN dbo.Tickets AS t ON t.CategoryId = c.Id
            WHERE (@OnlyActive IS NULL OR c.IsActive = @OnlyActive)
            GROUP BY c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt
            ORDER BY c.Name ASC;
            """;

        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<CategoryDto>(
            new CommandDefinition(sql, new { OnlyActive = onlyActive }, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<Category?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT Id, Name, Description, IsActive, CreatedAt
            FROM dbo.Categories
            WHERE Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<Category>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<bool> NameExistsAsync(string name, int? excludeCategoryId = null, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.Categories
                WHERE LOWER(Name) = LOWER(@Name)
                  AND (@ExcludeCategoryId IS NULL OR Id <> @ExcludeCategoryId)
            ) THEN CAST(1 AS BIT) ELSE CAST(0 AS BIT) END;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition(sql, new { Name = name, ExcludeCategoryId = excludeCategoryId }, cancellationToken: cancellationToken));
    }

    public async Task<int> GetTicketCountAsync(int categoryId, CancellationToken cancellationToken = default)
    {
        const string sql = "SELECT COUNT(1) FROM dbo.Tickets WHERE CategoryId = @CategoryId;";
        using var conn = connectionFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<int>(
            new CommandDefinition(sql, new { CategoryId = categoryId }, cancellationToken: cancellationToken));
    }

    public async Task<CategoryDto> CreateAsync(string name, string? description, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.Categories (Name, Description, IsActive, CreatedAt)
            VALUES (@Name, @Description, 1, SYSUTCDATETIME());

            DECLARE @NewId INT = CAST(SCOPE_IDENTITY() AS INT);

            SELECT
                c.Id,
                c.Name,
                c.Description,
                c.IsActive,
                0 AS TicketCount,
                c.CreatedAt
            FROM dbo.Categories AS c
            WHERE c.Id = @NewId;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<CategoryDto>(
            new CommandDefinition(sql, new { Name = name, Description = description }, cancellationToken: cancellationToken));
    }

    public async Task<CategoryDto?> UpdateAsync(int id, string name, string? description, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Categories
            SET Name = @Name,
                Description = @Description
            WHERE Id = @Id;

            SELECT
                c.Id,
                c.Name,
                c.Description,
                c.IsActive,
                COUNT(t.Id) AS TicketCount,
                c.CreatedAt
            FROM dbo.Categories AS c
            LEFT JOIN dbo.Tickets AS t ON t.CategoryId = c.Id
            WHERE c.Id = @Id
            GROUP BY c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt;
            """;

        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<CategoryDto>(
            new CommandDefinition(sql, new { Id = id, Name = name, Description = description }, cancellationToken: cancellationToken));
    }

    public async Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Categories
            SET IsActive = @IsActive
            WHERE Id = @Id;
            """;

        using var conn = connectionFactory.CreateConnection();
        var affected = await conn.ExecuteAsync(
            new CommandDefinition(sql, new { Id = id, IsActive = isActive }, cancellationToken: cancellationToken));
        return affected > 0;
    }
}
