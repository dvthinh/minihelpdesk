using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Auth;
using MiniHelpdesk.Application.DTOs.Categories;
using MiniHelpdesk.Application.DTOs.Dashboard;
using MiniHelpdesk.Application.DTOs.Reports;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.DTOs.Users;

namespace MiniHelpdesk.Application.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<LoginResponse> RefreshAsync(string? refreshToken, CancellationToken cancellationToken = default);
    Task LogoutAsync(int? userId, string? accessTokenJti, DateTime? accessTokenExpiresAtUtc, string? refreshToken, CancellationToken cancellationToken = default);
    Task RevokeAllSessionsAsync(int userId, string? currentAccessTokenJti, DateTime? currentAccessTokenExpiresAtUtc, string reason, CancellationToken cancellationToken = default);
    Task<LoginResponse> ChangePasswordAsync(int userId, ChangePasswordRequest request, string? currentAccessTokenJti, DateTime? currentAccessTokenExpiresAtUtc, CancellationToken cancellationToken = default);
    Task<UserProfileDto> GetCurrentUserAsync(int userId, CancellationToken cancellationToken = default);
}

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<DashboardChartsDto> GetChartsAsync(CurrentUserContext currentUser, CancellationToken cancellationToken = default);
}

public interface ITicketService
{
    Task<PagedResult<TicketDto>> SearchAsync(TicketSearchRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketDto> GetByIdAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketDto> CreateAsync(CreateTicketRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketDto> UpdateAsync(long id, UpdateTicketRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketDto> ChangeStatusAsync(long id, ChangeTicketStatusRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketDto> ChangePriorityAsync(long id, ChangeTicketPriorityRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketDto> AssignAsync(long id, AssignTicketRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketHistoryDto>> GetHistoryAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TicketCommentDto>> GetCommentsAsync(long id, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<TicketCommentDto> AddCommentAsync(long id, AddCommentRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
}

public interface ICategoryService
{
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(bool? onlyActive = null, CancellationToken cancellationToken = default);
    Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<CategoryDto> UpdateAsync(int id, UpdateCategoryRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task SetActiveAsync(int id, SetCategoryActiveRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
}

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> GetAllAsync(string? role, bool? isActive, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<UserDto> CreateAsync(CreateUserRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task SetActiveAsync(int id, SetUserActiveRequest request, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task RevokeUserSessionsAsync(int id, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
}

public interface IReportService
{
    Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByStatusAsync(ReportFilterRequest filter, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByPriorityAsync(ReportFilterRequest filter, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByCategoryAsync(ReportFilterRequest filter, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AgentPerformanceDto>> GetAgentPerformanceAsync(ReportFilterRequest filter, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
    Task<byte[]> ExportTicketsCsvAsync(ExportCsvFilterRequest filter, CurrentUserContext currentUser, CancellationToken cancellationToken = default);
}
