using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Metro.Messaging.Contracts;
using Metro.Notifications.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Shouldly;
using Testcontainers.PostgreSql;

namespace Metro.Notifications.Tests;

public sealed class NotificationsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string JwtIssuer = "metro-core";
    public const string JwtAudience = "metro-core-api";
    public const string JwtKey = "notifications-integration-test-jwt-secret-key-at-least-32-chars!";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .WithDatabase("metro_notifications_test")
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
            ["Authentication:JWT:Issuer"] = JwtIssuer,
            ["Authentication:JWT:Audience"] = JwtAudience,
            ["Authentication:JWT:Key"] = JwtKey,
            ["RabbitMQ:Enabled"] = "false",
            ["Email:Email"] = "noreply@metroisjustabus.local",
            ["Email:Host"] = "",
            ["Email:Port"] = "1025"
        };

        foreach (var (key, value) in testSettings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(testSettings);
        });
    }

    public static string CreateJwt(Guid userId, string role)
    {
        var securityKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(JwtKey));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.Name, userId.ToString()),
            new Claim(ClaimTypes.Role, role)
        };

        var token = new JwtSecurityToken(
            issuer: JwtIssuer,
            audience: JwtAudience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public class NotificationsApiIntegrationTests : IClassFixture<NotificationsApiFactory>
{
    private readonly NotificationsApiFactory _factory;

    public NotificationsApiIntegrationTests(NotificationsApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "CON-ARC-04")]
    [Trait("Requirement", "NFR-OBS-01")]
    [Trait("Requirement", "NFR-OBS-02")]
    public async Task HealthAndOpenApiEndpoints_WorkWithoutAuthentication_AndEchoCorrelationId()
    {
        using var client = _factory.CreateClient();
        using var healthReq = new HttpRequestMessage(HttpMethod.Get, "/health");
        healthReq.Headers.Add("X-Correlation-Id", "notif-corr-1");

        var healthResp = await client.SendAsync(healthReq);
        healthResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        healthResp.Headers.TryGetValues("X-Correlation-Id", out var corrVals).ShouldBeTrue();
        corrVals!.Single().ShouldBe("notif-corr-1");

        using var healthDoc = JsonDocument.Parse(await healthResp.Content.ReadAsStringAsync());
        healthDoc.RootElement.GetProperty("status").GetString().ShouldBe("Healthy");
        healthDoc.RootElement.GetProperty("service").GetString().ShouldBe("metro-notifications");

        var swaggerResp = await client.GetAsync("/swagger/v1/swagger.json");
        swaggerResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var swaggerDoc = JsonDocument.Parse(await swaggerResp.Content.ReadAsStringAsync());
        var paths = swaggerDoc.RootElement.GetProperty("paths");
        paths.TryGetProperty("/api/v1/subscriptions", out _).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/notifications", out _).ShouldBeTrue();
        paths.TryGetProperty("/api/v1/staff/history/notifications", out _).ShouldBeTrue();
        paths.TryGetProperty("/health", out _).ShouldBeTrue();
    }

    [Theory]
    [Trait("Requirement", "NFR-SEC-02")]
    [InlineData("GET", "/api/v1/subscriptions")]
    [InlineData("POST", "/api/v1/subscriptions")]
    [InlineData("PUT", "/api/v1/subscriptions/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/v1/subscriptions/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/v1/notifications")]
    [InlineData("POST", "/api/v1/notifications/00000000-0000-0000-0000-000000000001/read")]
    [InlineData("GET", "/api/v1/staff/history/notifications?from=2026-12-01&to=2026-12-10")]
    public async Task NotificationsProtectedEndpoints_WhenAnonymous_Return401Unauthorized(string method, string url)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    [Trait("Requirement", "FR-SUB-01")]
    [Trait("Requirement", "FR-SUB-02")]
    [Trait("Requirement", "FR-SUB-03")]
    [Trait("Requirement", "FR-SUB-04")]
    [Trait("Requirement", "FR-SUB-05")]
    [Trait("Requirement", "FR-ACC-03")]
    [Trait("Requirement", "FR-HIS-02")]
    [Trait("Requirement", "NFR-SEC-02")]
    public async Task Subscriptions_Notifications_Ownership_AndStaffHistory_WorkWithRealPostgreSQL()
    {
        var passenger1Id = Guid.NewGuid();
        var passenger2Id = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var lineId = Guid.NewGuid();

        using var p1Client = _factory.CreateClient();
        using var p2Client = _factory.CreateClient();
        using var staffClient = _factory.CreateClient();

        p1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", NotificationsApiFactory.CreateJwt(passenger1Id, "Passenger"));
        p2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", NotificationsApiFactory.CreateJwt(passenger2Id, "Passenger"));
        staffClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", NotificationsApiFactory.CreateJwt(staffId, "Staff"));

        // Staff cannot invoke Passenger subscription routes (403)
        var staffSubResp = await staffClient.GetAsync("/api/v1/subscriptions");
        staffSubResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Passenger cannot invoke Staff notification history route (403)
        var p1HistoryResp = await p1Client.GetAsync("/api/v1/staff/history/notifications?from=2026-12-01&to=2026-12-10");
        p1HistoryResp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 1. Create subscription, enforce 409 Conflict on duplicate, update preferences, verify isolation
        var createResp = await p1Client.PostAsJsonAsync("/api/v1/subscriptions", new
        {
            targetType = 1,
            targetId = lineId,
            emailEnabled = true,
            inAppEnabled = true,
            isMuted = false,
            subscriberEmail = "p1@example.com"
        });
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var createDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
        var subscriptionId = createDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        var duplicateResp = await p1Client.PostAsJsonAsync("/api/v1/subscriptions", new
        {
            targetType = 1,
            targetId = lineId,
            emailEnabled = true,
            inAppEnabled = true,
            isMuted = false,
            subscriberEmail = "p1@example.com"
        });
        duplicateResp.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Other passenger cannot update or delete p1's subscription (403 Forbidden)
        var p2Put = await p2Client.PutAsJsonAsync($"/api/v1/subscriptions/{subscriptionId}", new
        {
            emailEnabled = false,
            inAppEnabled = true,
            isMuted = true
        });
        p2Put.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var p1Put = await p1Client.PutAsJsonAsync($"/api/v1/subscriptions/{subscriptionId}", new
        {
            emailEnabled = false,
            inAppEnabled = true,
            isMuted = false
        });
        p1Put.StatusCode.ShouldBe(HttpStatusCode.OK);

        // 2. Process a real disruption event via EF-backed NotificationEventProcessor -> creates notification for p1
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var processor = scope.ServiceProvider.GetRequiredService<NotificationEventProcessor>();
            var processed = await processor.ProcessDisruptionEventAsync(new DisruptionChangedEventV1
            {
                MessageId = Guid.NewGuid(),
                OccurredAtUtc = DateTime.UtcNow,
                CorrelationId = "notif-e2e-corr",
                DisruptionId = Guid.NewGuid(),
                ChangeKind = "Created",
                DisruptionType = "Cancellation",
                Scope = "Line",
                LineId = lineId,
                StopIds = [],
                TripTemplateIds = [],
                StartsAtUtc = DateTime.UtcNow,
                EndsAtUtc = DateTime.UtcNow.AddHours(2),
                Summary = "Line suspended for maintenance"
            });
            processed.InAppNotificationsCreated.ShouldBe(1);
        }

        // 3. p1 sees notification; p2 sees none and gets 403 trying to mark p1's notification read
        var p1ListResp = await p1Client.GetAsync("/api/v1/notifications");
        p1ListResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var p1ListDoc = JsonDocument.Parse(await p1ListResp.Content.ReadAsStringAsync());
        var notifId = p1ListDoc.RootElement.GetProperty("data")[0].GetProperty("id").GetGuid();

        var p2ListResp = await p2Client.GetAsync("/api/v1/notifications");
        p2ListResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var p2ListDoc = JsonDocument.Parse(await p2ListResp.Content.ReadAsStringAsync());
        p2ListDoc.RootElement.GetProperty("data").GetArrayLength().ShouldBe(0);

        (await p2Client.PostAsync($"/api/v1/notifications/{notifId}/read", null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await p1Client.PostAsync($"/api/v1/notifications/{notifId}/read", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // 4. Staff notification history validation + query (HIS-D2, FR-HIS-02)
        (await staffClient.GetAsync("/api/v1/staff/history/notifications?from=2026-12-10&to=2026-12-01"))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var staffHistResp = await staffClient.GetAsync($"/api/v1/staff/history/notifications?from=2026-12-01&to={today}&page=1&pageSize=20");
        staffHistResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var staffHistDoc = JsonDocument.Parse(await staffHistResp.Content.ReadAsStringAsync());
        staffHistDoc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray()
            .Any(x => x.GetProperty("id").GetGuid() == notifId && x.GetProperty("readAtUtc").ValueKind != JsonValueKind.Null)
            .ShouldBeTrue();

        // 5. Cleanup delete subscription by owner succeeds
        (await p1Client.DeleteAsync($"/api/v1/subscriptions/{subscriptionId}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
