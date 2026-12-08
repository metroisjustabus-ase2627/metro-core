using Dapper;
using Metro.Application.Disruptions.Repositories;
using Metro.Application.History;
using Metro.Application.Network.Repositories;
using Metro.Application.Tickets.Repositories;
using Metro.Application.Users.Repositories;
using Metro.Infrastructure.PostgreSQL.Dapper.Repositories;
using Metro.Infrastructure.PostgreSQL.Dapper.Sessions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Metro.Infrastructure.PostgreSQL.Dapper.Extensions
{
    public static class PostgreSQLDapperExtensions
    {
        private static int _typeHandlersRegistered;

        public static IServiceCollection AddPostgreSQLDapper(this IServiceCollection services, IConfiguration configuration)
        {
            if (Interlocked.Exchange(ref _typeHandlersRegistered, 1) == 0)
            {
                SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
                SqlMapper.AddTypeHandler(new NullableDateOnlyTypeHandler());
                SqlMapper.AddTypeHandler(new TimeOnlyTypeHandler());
            }

            services.AddScoped<PostgreSQLSession>();
            services.AddScoped<IUserQueryRepository, UserQueryRepository>();
            services.AddScoped<INetworkQueryRepository, NetworkQueryRepository>();
            services.AddScoped<IDisruptionQueryRepository, DisruptionQueryRepository>();
            services.AddScoped<ITicketQueryRepository, TicketQueryRepository>();
            services.AddScoped<IHistoryQueryRepository, HistoryQueryRepository>();
            return services;
        }
    }
}
