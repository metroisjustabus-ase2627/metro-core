using Metro.Infrastructure.PostgreSQL.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Metro.Infrastructure.PostgreSQL.Context
{
    public sealed class DesignTimePostgreSQLContextFactory : IDesignTimeDbContextFactory<PostgreSQLContext>
    {
        public PostgreSQLContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<PostgreSQLContext>();
            var connection = Environment.GetEnvironmentVariable("POSTGRESQL_DESIGN_CONNECTION")
                ?? "Host=localhost;Port=5432;Database=metro";
            optionsBuilder.UseNpgsql(connection);
            return new PostgreSQLContext(optionsBuilder.Options);
        }
    }
}
