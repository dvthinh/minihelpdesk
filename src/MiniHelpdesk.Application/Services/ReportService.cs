using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Reports;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Application.Validation;
using MiniHelpdesk.Domain.Exceptions;
using MiniHelpdesk.Domain.Rules;

namespace MiniHelpdesk.Application.Services;

public class ReportService(IReportRepository reportRepository) : IReportService
{
    public Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByStatusAsync(
        ReportFilterRequest filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        EnsureCanViewReports(currentUser);
        RequestValidator.ValidateDateRange(filter);

        return reportRepository.GetTicketsByStatusAsync(
            filter.DateFrom,
            RequestValidator.NormalizeEndDate(filter.DateTo),
            cancellationToken);
    }

    public Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByPriorityAsync(
        ReportFilterRequest filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        EnsureCanViewReports(currentUser);
        RequestValidator.ValidateDateRange(filter);

        return reportRepository.GetTicketsByPriorityAsync(
            filter.DateFrom,
            RequestValidator.NormalizeEndDate(filter.DateTo),
            cancellationToken);
    }

    public Task<IReadOnlyList<ReportCountItemDto>> GetTicketsByCategoryAsync(
        ReportFilterRequest filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        EnsureCanViewReports(currentUser);
        RequestValidator.ValidateDateRange(filter);

        return reportRepository.GetTicketsByCategoryAsync(
            filter.DateFrom,
            RequestValidator.NormalizeEndDate(filter.DateTo),
            cancellationToken);
    }

    public Task<IReadOnlyList<AgentPerformanceDto>> GetAgentPerformanceAsync(
        ReportFilterRequest filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        EnsureCanViewReports(currentUser);
        RequestValidator.ValidateDateRange(filter);

        return reportRepository.GetAgentPerformanceAsync(
            filter.DateFrom,
            RequestValidator.NormalizeEndDate(filter.DateTo),
            cancellationToken);
    }

    public async Task<byte[]> ExportTicketsCsvAsync(
        ExportCsvFilterRequest filter,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        EnsureCanViewReports(currentUser);
        RequestValidator.ValidateDateRange(filter);

        if (filter.Status.HasValue)
        {
            RequestValidator.ValidateStatus(filter.Status.Value);
        }

        if (filter.Priority.HasValue)
        {
            RequestValidator.ValidatePriority(filter.Priority.Value);
        }

        var normalizedFilter = new ExportCsvFilterRequest
        {
            DateFrom = filter.DateFrom,
            DateTo = RequestValidator.NormalizeEndDate(filter.DateTo),
            Status = filter.Status,
            Priority = filter.Priority,
            CategoryId = filter.CategoryId,
            AssignedUserId = filter.AssignedUserId
        };

        var rows = await reportRepository.GetExportRowsAsync(normalizedFilter, cancellationToken);

        string[] headers =
        [
            "TicketCode",
            "Title",
            "Category",
            "Priority",
            "Status",
            "CreatedBy",
            "AssignedAgent",
            "CreatedAtUtc",
            "UpdatedAtUtc"
        ];

        return CsvExporter.BuildCsv(headers, rows, row =>
        [
            row.TicketCode,
            row.Title,
            row.CategoryName,
            row.PriorityName,
            row.StatusName,
            row.CreatedByName,
            row.AssignedUserName,
            row.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"),
            row.UpdatedAt.ToString("yyyy-MM-dd HH:mm:ss")
        ]);
    }

    private static void EnsureCanViewReports(CurrentUserContext currentUser)
    {
        if (!TicketAuthorizationRules.CanViewReports(currentUser.Role))
        {
            throw new ForbiddenException("Only administrators can access reports.");
        }
    }
}
