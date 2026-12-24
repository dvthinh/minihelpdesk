using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Dashboard;
using MiniHelpdesk.Application.DTOs.Reports;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Domain.Enums;

namespace MiniHelpdesk.Application.Interfaces;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface IJwtTokenGenerator
{
    (string Token, string Jti, DateTime ExpiresAtUtc) GenerateToken(User user);
    int RefreshTokenExpirationDays { get; }
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> GetAllAsync(string? role = null, bool? isActive = null, CancellationToken cancellationToken = default);
    Task<bool> EmailExistsAsync(string email, int? excludeUserId = null, CancellationToken cancellationToken = default);
    Task<User> CreateAsync(User user, CancellationToken cancellationToken = default);
    Task<User?> UpdateAsync(User user, CancellationToken cancellationToken = default);
    Task<bool> UpdatePasswordHashAsync(int id, string passwordHash, CancellationToken cancellationToken = default);
    Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default);
}

public interface ICategoryRepository
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool? onlyActive = null, CancellationToken cancellationToken = default);
    Task<Category?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> NameExistsAsync(string name, int? excludeCategoryId = null, CancellationToken cancellationToken = default);
    Task<int> GetTicketCountAsync(int categoryId, CancellationToken cancellationToken = default);
    Task<CategoryDto> CreateAsync(string name, string? description, CancellationToken cancellationToken = default);
    Task<CategoryDto?> UpdateAsync(int id, string name, string? description, CancellationToken cancellationToken = default);
    Task<bool> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken = default);
}

public interface ITicketRepository
{
    Task<PagedResult<TicketDto>> SearchAsync(
        TicketSearchRequest request,
        int? scopeUserId,
        string? scopeRole,
        CancellationToken cancellationToken = default);

    Task<TicketDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default);

    Task<TicketDto> CreateAsync(
        string title,
        string description,
        int categoryId,
        int createdByUserId,
        int? assignedUserId,
        TicketPriority priority,
        CancellationToken cancellationToken = default);

    Task<TicketDto> UpdateAsync(
        long id,
        string title,
        string description,
        int categoryId,
        TicketPriority priority,
        int actorUserId,
        CancellationToken cancellationToken = default);

    Task<TicketDto> ChangeStatusAsync(
        long id,
        TicketStatus newStatus,
        int actorUserId,
        CancellationToken cancellationToken = default);

    Task<TicketDto> ChangePriorityAsync(
        long id,
        TicketPriority newPriority,
        int actorUserId,
        CancellationToken cancellationToken = default);

    Task<TicketDto> AssignAsync(
        long id,
        int? assignedUserId,
        int actorUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TicketHistoryDto>> GetHistoryAsync(long ticketId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketCommentDto>> GetCommentsAsync(long ticketId, CancellationToken cancellationToken = default);
    Task<TicketCommentDto> AddCommentAsync(long ticketId, int userId, string content, long? parentCommentId = null, CancellationToken cancellationToken = default);
}

public interface IDashboardRepository
{
    Task<DashboardSummaryDto> GetSummaryAsync(int? scopeUserId, string? scopeRole, CancellationToken cancellationToken = default);
    Task<DashboardChartsDto> GetChartsAsync(int? scopeUserId, string? scopeRole, CancellationToken cancellationToken = default);
}

public interface IReportRepository
{
    Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByStatusAsync(DateTime? dateFrom, DateTime? dateTo, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByPriorityAsync(DateTime? dateFrom, DateTime? dateTo, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByCategoryAsync(DateTime? dateFrom, DateTime? dateTo, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentPerformanceDto>> GetAgentPerformanceAsync(DateTime? dateFrom, DateTime? dateTo, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketExportRowDto>> GetExportRowsAsync(ExportCsvFilterRequest filter, CancellationToken cancellationToken = default);
}
