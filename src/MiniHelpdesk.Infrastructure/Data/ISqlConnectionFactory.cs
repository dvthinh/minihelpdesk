using System.Data;

namespace MiniHelpdesk.Infrastructure.Data;

public interface ISqlConnectionFactory
{
    IDbConnection CreateConnection();
}
