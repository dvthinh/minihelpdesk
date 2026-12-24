using System.Data;
using Dapper;
using MiniHelpdesk.Application.DTOs.Reports;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class ReportRepository(ISqlConnectionFactory connectionFactory) : IReportRepository
{
    public async Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByStatusAsync(
        DateTime? dateFrom,
        DateTime? dateTo,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<ReportCountItemDto>(
            new CommandDefinition(
                "dbo.sp_Report_TicketsByStatus",
                new { DateFrom = dateFrom, DateTo = dateTo },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByPriorityAsync(
        DateTime? dateFrom,
        DateTime? dateTo,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<ReportCountItemDto>(
            new CommandDefinition(
                "dbo.sp_Report_TicketsByPriority",
                new { DateFrom = dateFrom, DateTo = dateTo },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByCategoryAsync(
        DateTime? dateFrom,
        DateTime? dateTo,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<ReportCountItemDto>(
            new CommandDefinition(
                "dbo.sp_Report_TicketsByCategory",
                new { DateFrom = dateFrom, DateTo = dateTo },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<AgentPerformanceDto>> GetAgentPerformanceAsync(
        DateTime? dateFrom,
        DateTime? dateTo,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<AgentPerformanceDto>(
            new CommandDefinition(
                "dbo.sp_Report_AgentPerformance",
                new { DateFrom = dateFrom, DateTo = dateTo },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<TicketExportRowDto>> GetExportRowsAsync(
        ExportCsvFilterRequest filter,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<TicketExportRowDto>(
            new CommandDefinition(
                "dbo.sp_Report_ExportTickets",
                new
                {
                    filter.DateFrom,
                    filter.DateTo,
                    Status = filter.Status.HasValue ? (byte?)filter.Status.Value : null,
                    Priority = filter.Priority.HasValue ? (byte?)filter.Priority.Value : null,
                    filter.CategoryId,
                    filter.AssignedUserId
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }
}
