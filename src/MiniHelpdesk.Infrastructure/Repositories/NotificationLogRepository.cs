using Dapper;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Domain.Entities;
using MiniHelpdesk.Infrastructure.Data;

namespace MiniHelpdesk.Infrastructure.Repositories;

public class NotificationLogRepository(ISqlConnectionFactory connectionFactory) : INotificationLogRepository
{
    public async Task LogAsync(NotificationLog entry, CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.NotificationLogs
                (TicketId, RecipientEmail, NotificationType, Provider, Subject, Status, ErrorMessage, CreatedAt)
            VALUES
                (@TicketId, @RecipientEmail, @NotificationType, @Provider, @Subject, @Status, @ErrorMessage, SYSUTCDATETIME());
            """;

        using var conn = connectionFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(sql, new
        {
            entry.TicketId,
            entry.RecipientEmail,
            entry.NotificationType,
            entry.Provider,
            entry.Subject,
            entry.Status,
            entry.ErrorMessage
        }, cancellationToken: cancellationToken));
    }
}
