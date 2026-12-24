using Microsoft.Extensions.DependencyInjection;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Infrastructure.Data;
using MiniHelpdesk.Infrastructure.Repositories;

namespace MiniHelpdesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        return services;
    }
}
