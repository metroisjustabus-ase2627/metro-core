using System.Net;
using System.Net.Http.Json;
using Metro.Domain.Users;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Accounts;

[Collection("Integration")]
public class AccountsAuthorizationTests : IClassFixture<MetroApiFactory>
{
    private readonly MetroApiFactory _factory;

    public AccountsAuthorizationTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Theory]
    [Trait("Requirement", "NFR-SEC-02")]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("GET", "/api/v1/users/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", "/api/v1/users/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/v1/users/00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/v1/users/me")]
    public async Task ProtectedEndpoints_WhenAnonymous_Return401Unauthorized(string method, string url)
    {
        using var client = _factory.CreateClient();
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "PUT")
        {
            request.Content = JsonContent.Create(new { email = "x@example.com", role = UserRoles.Passenger });
        }

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [Trait("Requirement", "NFR-SEC-02")]
    [InlineData("GET", "/api/v1/users")]
    [InlineData("GET", "/api/v1/users/00000000-0000-0000-0000-000000000001")]
    [InlineData("PUT", "/api/v1/users/00000000-0000-0000-0000-000000000001")]
    [InlineData("DELETE", "/api/v1/users/00000000-0000-0000-0000-000000000001")]
    public async Task StaffEndpoints_WithPassengerJwt_Return403Forbidden(string method, string url)
    {
        using var client = _factory.CreateClient();
        var email = $"passenger-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        var (regResponse, _) = await ApiTestClient.RegisterAsync(client, email, password);
        regResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var (loginResponse, tokens) = await ApiTestClient.LoginAsync(client, email, password);
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        tokens.ShouldNotBeNull();

        client.UseBearer(tokens.AccessToken);

        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method == "PUT")
        {
            request.Content = JsonContent.Create(new { email, role = UserRoles.Passenger });
        }

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    [Trait("Requirement", "NFR-SEC-02")]
    public async Task StaffEndpoints_WithStaffJwt_AllowListingAndStaffCreation()
    {
        using var client = _factory.CreateClient();
        var (loginResponse, tokens) = await ApiTestClient.LoginAsync(
            client,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);

        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        tokens.ShouldNotBeNull();

        client.UseBearer(tokens.AccessToken);

        var listResponse = await client.GetAsync("/api/v1/users");
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var newStaffEmail = $"staff-{Guid.NewGuid():N}@example.com";
        var (createResponse, newStaffId) = await ApiTestClient.RegisterAsync(
            client,
            newStaffEmail,
            "StaffSecret123!",
            UserRoles.Staff);

        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        newStaffId.ShouldNotBeNull();

        var getResponse = await client.GetAsync($"/api/v1/users/{newStaffId}");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        var envelope = await getResponse.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.UserDto>>(
            ApiTestClient.JsonOptions);
        envelope?.Data?.Role.ShouldBe(UserRoles.Staff);
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    [Trait("Requirement", "FR-ACC-03")]
    public async Task SelfRegistration_WithStaffRolePayload_ForcesPassengerAndAllowsMe()
    {
        using var client = _factory.CreateClient();
        var email = $"escalation-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        var (regResponse, userId) = await ApiTestClient.RegisterAsync(client, email, password, UserRoles.Staff);
        regResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        userId.ShouldNotBeNull();

        var (loginResponse, tokens) = await ApiTestClient.LoginAsync(client, email, password);
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        tokens.ShouldNotBeNull();

        client.UseBearer(tokens.AccessToken);

        var meResponse = await client.GetAsync("/api/v1/users/me");
        meResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var envelope = await meResponse.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.UserDto>>(
            ApiTestClient.JsonOptions);
        envelope?.Data?.Id.ShouldBe(userId.Value);
        envelope?.Data?.Role.ShouldBe(UserRoles.Passenger);
    }
}
