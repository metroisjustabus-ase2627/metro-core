using Metro.Domain.Auth.Repositories;
using Metro.Domain.Disruptions.Repositories;
using Metro.Domain.Messaging;
using Metro.Domain.Network.Repositories;
using Metro.Domain.Tickets.Repositories;
using Metro.Domain.Users.Repositories;
using Metro.Domain.Validations.Repositories;
using Metro.Infrastructure.PostgreSQL.Contexts;
using Metro.Infrastructure.PostgreSQL.Data;
using Metro.Infrastructure.PostgreSQL.Repositories.Auth;
using Metro.Infrastructure.PostgreSQL.Repositories.Disruptions;
using Metro.Infrastructure.PostgreSQL.Repositories.Network;
using Metro.Infrastructure.PostgreSQL.Repositories.Tickets;
using Metro.Infrastructure.PostgreSQL.Repositories.User;
using Metro.Shared.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Metro.Infrastructure.PostgreSQL.Extensions
{
    public static class PostgreSQLExtensions
    {
        public static IServiceCollection AddPostgreSQL(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddNpgsql<PostgreSQLContext>(configuration["PostgreSQL:Connection"]);
            services.AddScoped<IUnityOfWork, UnityOfWork>();

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
            services.AddScoped<IPasswordRecoveryCodeRepository, PasswordRecoveryCodeRepository>();

            services.AddScoped<IStopRepository, StopRepository>();
            services.AddScoped<ILineRepository, LineRepository>();
            services.AddScoped<IScheduleRepository, ScheduleRepository>();

            services.AddScoped<IDisruptionRepository, DisruptionRepository>();
            services.AddScoped<IOutboxRepository, OutboxRepository>();

            services.AddScoped<ITicketTypeRepository, TicketTypeRepository>();
            services.AddScoped<ITicketRepository, TicketRepository>();
            services.AddScoped<IValidationRepository, ValidationRepository>();
            return services;
        }
    }
}
