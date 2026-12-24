using System.Data;
using Dapper;
using MiniHelpdesk.Application.Common;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Enums;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class TicketRepository(ISqlConnectionFactory connectionFactory) : ITicketRepository
{
    public async Task<PagedResult<TicketDto>> SearchAsync(
        TicketSearchRequest request,
        int? scopeUserId,
        string? scopeRole,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var parameters = new
        {
            request.PageNumber,
            request.PageSize,
            request.Keyword,
            Status = request.Status.HasValue ? (byte?)request.Status.Value : null,
            Priority = request.Priority.HasValue ? (byte?)request.Priority.Value : null,
            request.CategoryId,
            request.AssignedUserId,
            request.DateFrom,
            request.DateTo,
            request.OnlyOverdue,
            request.SortBy,
            request.SortDir,
            ScopeUserId = scopeUserId,
            ScopeRole = scopeRole
        };

        using var multi = await conn.QueryMultipleAsync(
            new CommandDefinition(
                "dbo.sp_Ticket_Search",
                parameters,
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));

        var totalCount = await multi.ReadSingleAsync<int>();
        var items = (await multi.ReadAsync<TicketDto>()).AsList();

        return new PagedResult<TicketDto>
        {
            Items = items,
            PageNumber = request.PageNumber,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }

    public async Task<TicketDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleOrDefaultAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_GetById",
                new { Id = id },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<TicketDto> CreateAsync(
        string title,
        string description,
        int categoryId,
        int createdByUserId,
        int? assignedUserId,
        TicketPriority priority,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_Create",
                new
                {
                    Title = title,
                    Description = description,
                    CategoryId = categoryId,
                    CreatedByUserId = createdByUserId,
                    AssignedUserId = assignedUserId,
                    Priority = (byte)priority
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<TicketDto> UpdateAsync(
        long id,
        string title,
        string description,
        int categoryId,
        TicketPriority priority,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_Update",
                new
                {
                    Id = id,
                    Title = title,
                    Description = description,
                    CategoryId = categoryId,
                    Priority = (byte)priority,
                    ActorUserId = actorUserId
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<TicketDto> ChangeStatusAsync(
        long id,
        TicketStatus newStatus,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_ChangeStatus",
                new
                {
                    Id = id,
                    NewStatus = (byte)newStatus,
                    ActorUserId = actorUserId
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<TicketDto> ChangePriorityAsync(
        long id,
        TicketPriority newPriority,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_ChangePriority",
                new
                {
                    Id = id,
                    NewPriority = (byte)newPriority,
                    ActorUserId = actorUserId
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<TicketDto> AssignAsync(
        long id,
        int? assignedUserId,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_Assign",
                new
                {
                    Id = id,
                    AssignedUserId = assignedUserId,
                    ActorUserId = actorUserId
                },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<TicketHistoryDto>> GetHistoryAsync(long ticketId, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<TicketHistoryDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_GetHistory",
                new { TicketId = ticketId },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<TicketCommentDto>> GetCommentsAsync(long ticketId, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<TicketCommentDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_GetComments",
                new { TicketId = ticketId },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<TicketCommentDto> AddCommentAsync(
        long ticketId,
        int userId,
        string content,
        long? parentCommentId = null,
        CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<TicketCommentDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_AddComment",
                new { TicketId = ticketId, UserId = userId, Content = content, ParentCommentId = parentCommentId },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }
}
