using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Metro.Notifications.Data
{
    public sealed class DesignTimeNotificationsDbContextFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
    {
        public NotificationsDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<NotificationsDbContext>();
            var connection = Environment.GetEnvironmentVariable("POSTGRESQL_DESIGN_CONNECTION")
                ?? "Host=localhost;Port=5432;Database=metro";
            optionsBuilder.UseNpgsql(connection, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.SchemaName));
            return new NotificationsDbContext(optionsBuilder.Options);
        }
    }
}
