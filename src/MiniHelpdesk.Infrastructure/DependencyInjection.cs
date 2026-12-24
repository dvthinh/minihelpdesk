using Microsoft.Extensions.DependencyInjection;
using MiniHelpdesk.Application.Interfaces;
using MiniHelpdesk.Infrastructure.Data;
using MiniHelpdesk.Infrastructure.Notifications;
using MiniHelpdesk.Infrastructure.Repositories;
using MiniHelpdesk.Infrastructure.Security;
using MiniHelpdesk.Infrastructure.Storage;

namespace MiniHelpdesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddSingleton<IVirusScanner, ConfigurableVirusScanner>();
        services.AddSingleton<IEmailSender, ConfigurableEmailSender>();

        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IDashboardRepository, DashboardRepository>();
        services.AddScoped<IReportRepository, ReportRepository>();
        services.AddScoped<IAttachmentRepository, AttachmentRepository>();
        services.AddScoped<ISlaEscalationRepository, SlaEscalationRepository>();
        services.AddScoped<ITokenSessionRepository, TokenSessionRepository>();
        services.AddScoped<INotificationLogRepository, NotificationLogRepository>();
        return services;
    }
}
