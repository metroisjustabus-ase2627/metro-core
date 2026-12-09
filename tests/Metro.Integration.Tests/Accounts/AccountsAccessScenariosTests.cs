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

    [Fact]
    [Trait("Requirement", "FR-ACC-01")]
    public async Task ACC_T10_ConcurrentDuplicateEmailRegistration_ReturnsCreatedAndConflictWithout500()
    {
        var email = $"race-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";

        using var client1 = _factory.CreateClient();
        using var client2 = _factory.CreateClient();

        var results = await Task.WhenAll(
            ApiTestClient.RegisterAsync(client1, email, password),
            ApiTestClient.RegisterAsync(client2, email, password));

        var statuses = results.Select(r => r.Response.StatusCode).OrderBy(s => (int)s).ToList();
        statuses.ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict]);
    }

    [Fact]
    [Trait("Requirement", "FR-ACC-02")]
    [Trait("Requirement", "FR-HIS-02")]
    public async Task ACC_T11_DeleteUser_SoftDeactivatesAccount_AndBlocksLogin()
    {
        using var staffClient = _factory.CreateClient();
        using var userClient = _factory.CreateClient();

        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffTokens.ShouldNotBeNull();
        staffClient.UseBearer(staffTokens.AccessToken);

        var email = $"softdel-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";
        var (regResp, userId) = await ApiTestClient.RegisterAsync(userClient, email, password);
        regResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        userId.ShouldNotBeNull();

        var deleteResp = await staffClient.DeleteAsync($"/api/v1/users/{userId}");
        deleteResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var getResp = await staffClient.GetAsync($"/api/v1/users/{userId}");
        getResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var userBody = await getResp.Content.ReadAsStringAsync();
        userBody.ShouldContain("\"isActive\":false");

        var (loginAfterDelete, _) = await ApiTestClient.LoginAsync(userClient, email, password);
        loginAfterDelete.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
