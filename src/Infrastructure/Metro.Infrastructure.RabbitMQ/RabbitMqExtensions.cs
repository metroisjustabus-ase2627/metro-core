using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Metro.Infrastructure.RabbitMQ
{
    public static class RabbitMqExtensions
    {
        public static IServiceCollection AddRabbitMqOutboxRelay(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.Configure<RabbitMqOptions>(configuration.GetSection(RabbitMqOptions.SectionName));
            services.AddSingleton<IRabbitMqEventPublisher, RabbitMqEventPublisher>();
            services.AddHostedService<OutboxRelayBackgroundService>();
            return services;
        }
    }
}
