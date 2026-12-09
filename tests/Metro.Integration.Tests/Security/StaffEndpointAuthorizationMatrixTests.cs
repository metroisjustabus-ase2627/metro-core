using System.Net;
using System.Net.Http.Json;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Security;

[Collection("Integration")]
public class StaffEndpointAuthorizationMatrixTests : IClassFixture<MetroApiFactory>
{
    private const string DummyGuid = "00000000-0000-0000-0000-000000000001";
    private readonly MetroApiFactory _factory;

    public StaffEndpointAuthorizationMatrixTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [Trait("Requirement", "NFR-SEC-02")]
    [InlineData("POST", "/api/v1/stops")]
    [InlineData("PUT", $"/api/v1/stops/{DummyGuid}")]
    [InlineData("DELETE", $"/api/v1/stops/{DummyGuid}")]
    [InlineData("POST", "/api/v1/lines")]
    [InlineData("PUT", $"/api/v1/lines/{DummyGuid}")]
    [InlineData("DELETE", $"/api/v1/lines/{DummyGuid}")]
    [InlineData("PUT", $"/api/v1/lines/{DummyGuid}/schedules")]
    [InlineData("PUT", $"/api/v1/trips/{DummyGuid}/capacity")]
    [InlineData("POST", "/api/v1/disruptions")]
    [InlineData("PUT", $"/api/v1/disruptions/{DummyGuid}")]
    [InlineData("POST", $"/api/v1/disruptions/{DummyGuid}/close")]
    [InlineData("GET", "/api/v1/ticket-types")]
    [InlineData("POST", "/api/v1/ticket-types")]
    [InlineData("PUT", $"/api/v1/ticket-types/{DummyGuid}")]
    [InlineData("POST", $"/api/v1/ticket-types/{DummyGuid}/withdraw")]
    [InlineData("POST", "/api/v1/tickets/acquire")]
    [InlineData("GET", "/api/v1/tickets/mine")]
    [InlineData("GET", $"/api/v1/tickets/{DummyGuid}")]
    [InlineData("POST", "/api/v1/validations")]
    [InlineData("GET", $"/api/v1/staff/trips/{DummyGuid}/2026-12-07/occupancy")]
    [InlineData("GET", "/api/v1/staff/history/validations?from=2026-12-01&to=2026-12-07")]
    [InlineData("GET", "/api/v1/staff/history/disruptions?from=2026-12-01&to=2026-12-07")]
    [InlineData("GET", "/api/v1/staff/history/tickets?from=2026-12-01&to=2026-12-07")]
    public async Task ProtectedDomainEndpoints_WhenAnonymous_Return401Unauthorized(string method, string url)
    {
        using var client = _factory.CreateClient();
        using var request = CreateRequest(method, url);

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [Trait("Requirement", "NFR-SEC-02")]
    [Trait("Requirement", "FR-ACC-02")]
    [InlineData("POST", "/api/v1/stops")]
    [InlineData("PUT", $"/api/v1/stops/{DummyGuid}")]
    [InlineData("DELETE", $"/api/v1/stops/{DummyGuid}")]
    [InlineData("POST", "/api/v1/lines")]
    [InlineData("PUT", $"/api/v1/lines/{DummyGuid}")]
    [InlineData("DELETE", $"/api/v1/lines/{DummyGuid}")]
    [InlineData("PUT", $"/api/v1/lines/{DummyGuid}/schedules")]
    [InlineData("PUT", $"/api/v1/trips/{DummyGuid}/capacity")]
    [InlineData("POST", "/api/v1/disruptions")]
    [InlineData("PUT", $"/api/v1/disruptions/{DummyGuid}")]
    [InlineData("POST", $"/api/v1/disruptions/{DummyGuid}/close")]
    [InlineData("POST", "/api/v1/ticket-types")]
    [InlineData("PUT", $"/api/v1/ticket-types/{DummyGuid}")]
    [InlineData("POST", $"/api/v1/ticket-types/{DummyGuid}/withdraw")]
    [InlineData("POST", "/api/v1/validations")]
    [InlineData("GET", $"/api/v1/staff/trips/{DummyGuid}/2026-12-07/occupancy")]
    [InlineData("GET", "/api/v1/staff/history/validations?from=2026-12-01&to=2026-12-07")]
    [InlineData("GET", "/api/v1/staff/history/disruptions?from=2026-12-01&to=2026-12-07")]
    [InlineData("GET", "/api/v1/staff/history/tickets?from=2026-12-01&to=2026-12-07")]
    public async Task StaffEndpoints_WithPassengerJwt_Return403Forbidden(string method, string url)
    {
        using var client = _factory.CreateClient();
        var email = $"sec-passenger-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        (await ApiTestClient.RegisterAsync(client, email, password)).Response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var (loginResponse, tokens) = await ApiTestClient.LoginAsync(client, email, password);
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        tokens.ShouldNotBeNull();
        client.UseBearer(tokens.AccessToken);

        using var request = CreateRequest(method, url);
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [Trait("Requirement", "NFR-SEC-02")]
    [InlineData("POST", "/api/v1/tickets/acquire")]
    [InlineData("GET", "/api/v1/tickets/mine")]
    public async Task PassengerOnlyEndpoints_WithStaffJwt_Return403Forbidden(string method, string url)
    {
        using var client = _factory.CreateClient();
        var (loginResponse, tokens) = await ApiTestClient.LoginAsync(
            client,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        tokens.ShouldNotBeNull();
        client.UseBearer(tokens.AccessToken);

        using var request = CreateRequest(method, url);
        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static HttpRequestMessage CreateRequest(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is "POST" or "PUT")
        {
            request.Content = JsonContent.Create(new { });
        }

        return request;
    }
}
