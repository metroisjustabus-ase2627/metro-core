using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace Metro.Integration.Tests.Infrastructure;

public sealed class MetroApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SeedStaffEmail = "staff@metroisjustabus.local";
    public const string SeedStaffPassword = "StaffPass123!";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("metro_test")
        .WithUsername("metro")
        .WithPassword("metro_test_pw")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        var testSettings = new Dictionary<string, string?>
        {
            ["PostgreSQL:Connection"] = _postgres.GetConnectionString(),
            ["DeveloperEnvironments"] = "true",
            ["Authentication:JWT:Issuer"] = "metro-core",
            ["Authentication:JWT:Audience"] = "metro-core-api",
            ["Authentication:JWT:Key"] = "integration-test-super-secret-jwt-key-at-least-32-chars!",
            ["Authentication:JWT:AccessTokenExpiresInMinutes"] = "60",
            ["Authentication:JWT:RefreshTokenExpiresInDays"] = "7",
            ["Seed:StaffEmail"] = SeedStaffEmail,
            ["Seed:StaffPassword"] = SeedStaffPassword,
            ["RateLimit:CreateUser:PermitLimit"] = "1000",
            ["RateLimit:Login:PermitLimit"] = "1000",
            ["RateLimit:PasswordRecovery:PermitLimit"] = "1000",
            ["Email:Email"] = "noreply@metroisjustabus.local",
            ["Email:Host"] = "localhost",
            ["Email:Port"] = "1025",
            ["Email:User"] = "noreply@metroisjustabus.local",
            ["Email:Pass"] = "unused"
        };

        // UseSetting applies before minimal-hosting Program.cs reads builder.Configuration.
        foreach (var (key, value) in testSettings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(testSettings);
        });
    }
}
