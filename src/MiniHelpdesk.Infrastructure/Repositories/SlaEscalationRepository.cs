using System.Data;
using Dapper;
using MiniHelpdesk.Application.DTOs.Tickets;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class SlaEscalationRepository(ISqlConnectionFactory connectionFactory) : ISlaEscalationRepository
{
    public async Task<IReadOnlyList<TicketDto>> GetPendingOverdueTicketsAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        var rows = await conn.QueryAsync<TicketDto>(
            new CommandDefinition(
                "dbo.sp_Ticket_GetPendingSlaEscalations",
                new { NowUtc = utcNow },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public async Task<bool> MarkEscalatedAsync(long ticketId, int actorUserId, DateTime escalatedAtUtc, CancellationToken cancellationToken = default)
    {
        using var conn = connectionFactory.CreateConnection();
        return await conn.QuerySingleAsync<bool>(
            new CommandDefinition(
                "dbo.sp_Ticket_MarkSlaEscalated",
                new { TicketId = ticketId, ActorUserId = actorUserId, EscalatedAt = escalatedAtUtc },
                commandType: CommandType.StoredProcedure,
                cancellationToken: cancellationToken));
    }
}
