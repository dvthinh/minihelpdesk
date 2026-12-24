using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Dashboard;
using MiniHelpdesk.Application.Interfaces;

namespace MiniHelpdesk.Application.Services;

public class DashboardService(IDashboardRepository dashboardRepository) : IDashboardService
{
    public Task<DashboardSummaryDto> GetSummaryAsync(CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        return dashboardRepository.GetSummaryAsync(currentUser.UserId, currentUser.Role, cancellationToken);
    }

    public Task<DashboardChartsDto> GetChartsAsync(CurrentUserContext currentUser, CancellationToken cancellationToken = default)
    {
        return dashboardRepository.GetChartsAsync(currentUser.UserId, currentUser.Role, cancellationToken);
    }
}
