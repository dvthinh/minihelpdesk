using System.Data;
using Dapper;
using MiniHelpdesk.Application.DTOs.Dashboard;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class DashboardRepository(ISqlConnectionFactory connectionFactory) : IDashboardRepository
{
    public async Task<DashboardSummaryDto> GetSummaryAsync(
        int? scopeUserId,
        string? scopeRole,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var result = await conn.QuerySingleOrDefaultAsync<DashboardSummaryDto>(
            new CommandDefinition(
                "dbo.sp_Dashboard_GetSummary",
                new { ScopeUserId = scopeUserId, ScopeRole = scopeRole },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));

        return result ?? new DashboardSummaryDto();
    }

    public async Task<DashboardChartsDto> GetChartsAsync(
        int? scopeUserId,
        string? scopeRole,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        using var multi = await conn.QueryMultipleAsync(
            new CommandDefinition(
                "dbo.sp_Dashboard_GetCharts",
                new { ScopeUserId = scopeUserId, ScopeRole = scopeRole },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));

        var last7Days = (await multi.ReadAsync<DailyTicketPointDto>()).AsList();
        var byStatus = (await multi.ReadAsync<StatusDistributionDto>()).AsList();
        var byPriority = (await multi.ReadAsync<PriorityDistributionDto>()).AsList();

        return new DashboardChartsDto
        {
            TicketsLast7Days = last7Days,
            ByStatus = byStatus,
            ByPriority = byPriority
        };
    }
}
