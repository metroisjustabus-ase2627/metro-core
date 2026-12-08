using System.Net;
using System.Net.Http.Json;
using Metro.Domain.Users;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Accounts;

[Collection("Integration")]
public class AccountsAccessScenariosTests : IClassFixture<MetroApiFactory>
{
    private readonly MetroApiFactory _factory;

    public AccountsAccessScenariosTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    public async Task ACC_S2_DuplicateEmailRegistration_Returns409Conflict()
    {
        using var client = _factory.CreateClient();
        var email = $"dup-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        var (firstResponse, _) = await ApiTestClient.RegisterAsync(client, email, password);
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var (secondResponse, _) = await ApiTestClient.RegisterAsync(client, email, password);
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var body = await secondResponse.Content.ReadAsStringAsync();
        body.ShouldContain("Email is already registered.");
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    public async Task ACC_S5_DuplicateEmailDifferentCase_Returns409Conflict()
    {
        using var client = _factory.CreateClient();
        var lowerEmail = $"case-{Guid.NewGuid():N}@example.com";
        var mixedCaseEmail = lowerEmail.ToUpperInvariant();
        const string password = "Password123!";

        var (firstResponse, _) = await ApiTestClient.RegisterAsync(client, lowerEmail, password);
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var (secondResponse, _) = await ApiTestClient.RegisterAsync(client, mixedCaseEmail, password);
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var body = await secondResponse.Content.ReadAsStringAsync();
        body.ShouldContain("Email is already registered.");
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    public async Task ACC_S6_FailedLogins_ReturnIndistinguishable401Responses()
    {
        using var client = _factory.CreateClient();
        var activeEmail = $"active-{Guid.NewGuid():N}@example.com";
        var inactiveEmail = $"inactive-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        (await ApiTestClient.RegisterAsync(client, activeEmail, password)).Response.StatusCode
            .ShouldBe(HttpStatusCode.Created);
        var (inactiveReg, inactiveId) = await ApiTestClient.RegisterAsync(client, inactiveEmail, password);
        inactiveReg.StatusCode.ShouldBe(HttpStatusCode.Created);
        inactiveId.ShouldNotBeNull();

        // Deactivate second user via Staff PUT
        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            client,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffTokens.ShouldNotBeNull();
        client.UseBearer(staffTokens.AccessToken);

        var deactivateResponse = await client.PutAsJsonAsync(
            $"/api/v1/users/{inactiveId}",
            new { email = inactiveEmail, role = UserRoles.Passenger, isActive = false });
        deactivateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        client.ClearBearer();

        var (unknownResp, _) = await ApiTestClient.LoginAsync(client, $"missing-{Guid.NewGuid():N}@example.com", password);
        var (wrongPwResp, _) = await ApiTestClient.LoginAsync(client, activeEmail, "WrongPassword123!");
        var (inactiveResp, _) = await ApiTestClient.LoginAsync(client, inactiveEmail, password);

        unknownResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        wrongPwResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        inactiveResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var unknownBody = await unknownResp.Content.ReadAsStringAsync();
        var wrongPwBody = await wrongPwResp.Content.ReadAsStringAsync();
        var inactiveBody = await inactiveResp.Content.ReadAsStringAsync();

        wrongPwBody.ShouldBe(unknownBody);
        inactiveBody.ShouldBe(unknownBody);
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    public async Task ACC_S7_RefreshTokenRotation_InvalidatesPreviousToken()
    {
        using var client = _factory.CreateClient();
        var email = $"refresh-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        (await ApiTestClient.RegisterAsync(client, email, password)).Response.StatusCode
            .ShouldBe(HttpStatusCode.Created);

        var (loginResponse, firstTokens) = await ApiTestClient.LoginAsync(client, email, password);
        loginResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        firstTokens.ShouldNotBeNull();

        var refreshResponse = await client.PostAsJsonAsync(
            "/api/v1/login/refresh",
            new { refreshToken = firstTokens.RefreshToken });
        refreshResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var secondEnvelope = await refreshResponse.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.LoginDto>>(
            ApiTestClient.JsonOptions);
        secondEnvelope?.Data.ShouldNotBeNull();
        secondEnvelope!.Data!.RefreshToken.ShouldNotBe(firstTokens.RefreshToken);

        var replayResponse = await client.PostAsJsonAsync(
            "/api/v1/login/refresh",
            new { refreshToken = firstTokens.RefreshToken });
        replayResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
