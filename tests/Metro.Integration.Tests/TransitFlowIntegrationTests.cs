using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Metro.Domain.Network.Enums;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Transit;

[Collection("Integration")]
public class TransitFlowIntegrationTests : IClassFixture<MetroApiFactory>
{
    private readonly MetroApiFactory _factory;

    public TransitFlowIntegrationTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-01")]
    [Trait("Requirement", "FR-NET-01")]
    [Trait("Requirement", "FR-DIS-01")]
    [Trait("Requirement", "FR-TKT-03")]
    [Trait("Requirement", "FR-TKT-04")]
    [Trait("Requirement", "FR-VAL-01")]
    [Trait("Requirement", "FR-VAL-04")]
    [Trait("Requirement", "FR-OCC-01")]
    [Trait("Requirement", "FR-OCC-02")]
    [Trait("Requirement", "FR-HIS-01")]
    [Trait("Requirement", "NFR-AV-01")]
    [Trait("Requirement", "NFR-OBS-02")]
    public async Task EndToEndCoreTransitFlow_WorksWithRealPostgreSQL_AndWithoutRabbitMQ()
    {
        using var staffClient = _factory.CreateClient();
        using var passengerClient = _factory.CreateClient();
        using var otherPassengerClient = _factory.CreateClient();
        using var visitorClient = _factory.CreateClient();

        // 1. Authenticate Staff and two Passengers
        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffTokens.ShouldNotBeNull();
        staffClient.UseBearer(staffTokens.AccessToken);

        var p1Email = $"p1-{Guid.NewGuid():N}@example.com";
        var p2Email = $"p2-{Guid.NewGuid():N}@example.com";
        (await ApiTestClient.RegisterAsync(passengerClient, p1Email, "Password123!")).Response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ApiTestClient.RegisterAsync(otherPassengerClient, p2Email, "Password123!")).Response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var (_, p1Tokens) = await ApiTestClient.LoginAsync(passengerClient, p1Email, "Password123!");
        var (_, p2Tokens) = await ApiTestClient.LoginAsync(otherPassengerClient, p2Email, "Password123!");
        passengerClient.UseBearer(p1Tokens!.AccessToken);
        otherPassengerClient.UseBearer(p2Tokens!.AccessToken);

        // 2. Staff creates 2 stops, 1 line, and a weekday schedule (with Correlation-Id header check)
        var s1Resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code = $"S1{Guid.NewGuid():N}"[..10], name = "Central" });
        s1Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        s1Resp.Headers.Contains("X-Correlation-Id").ShouldBeTrue();
        var s1Id = (await s1Resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var s2Resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code = $"S2{Guid.NewGuid():N}"[..10], name = "University" });
        s2Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var s2Id = (await s2Resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var lineResp = await staffClient.PostAsJsonAsync("/api/v1/lines", new
        {
            code = $"L{Guid.NewGuid():N}"[..8],
            name = "Campus Express",
            defaultCapacity = 40,
            stopIds = new[] { s1Id, s2Id }
        });
        lineResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var lineId = (await lineResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var schedResp = await staffClient.PutAsJsonAsync($"/api/v1/lines/{lineId}/schedules", new
        {
            serviceDayType = ServiceDayType.Weekday,
            effectiveFrom = "2026-12-01",
            trips = new[]
            {
                new
                {
                    stopTimes = new[]
                    {
                        new { stopId = s1Id, expectedTime = "09:00:00" },
                        new { stopId = s2Id, expectedTime = "09:20:00" }
                    }
                }
            }
        });
        schedResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        // 3. Visitor consults line trips anonymously (FR-NET-01..03, D-04)
        var tripsResp = await visitorClient.GetAsync($"/api/v1/lines/{lineId}/trips?date=2026-12-07");
        tripsResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var tripsDoc = JsonDocument.Parse(await tripsResp.Content.ReadAsStringAsync());
        var firstTrip = tripsDoc.RootElement.GetProperty("data")[0];
        var tripTemplateId = firstTrip.GetProperty("tripTemplateId").GetGuid();

        // 4. Staff creates a 10-minute delay disruption using string enum names (FR-DIS-01, FR-DIS-03, FR-NET-04)
        var disResp = await staffClient.PostAsJsonAsync("/api/v1/disruptions", new
        {
            type = "Delay",
            scope = "Line",
            targetLineId = lineId,
            startsAtUtc = "2026-12-07T08:00:00Z",
            endsAtUtc = "2026-12-07T12:00:00Z",
            delayMinutes = 10,
            description = "Morning traffic delay"
        });
        disResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Weekday trip queried on Sunday returns 404 (ServiceDayType mismatch guard)
        (await visitorClient.GetAsync($"/api/v1/trips/{tripTemplateId}/2026-12-13")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var delayedResp = await visitorClient.GetAsync($"/api/v1/trips/{tripTemplateId}/2026-12-07");
        delayedResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var delayedDoc = JsonDocument.Parse(await delayedResp.Content.ReadAsStringAsync());
        delayedDoc.RootElement.GetProperty("data").GetProperty("effectiveDelayMinutes").GetInt32().ShouldBe(10);

        // 5. Staff creates TicketType; Passenger acquires idempotently (FR-TKT-01..04)
        var ttResp = await staffClient.PostAsJsonAsync("/api/v1/ticket-types", new
        {
            name = "10-Trip Pack",
            price = 12.50m,
            validityDurationMinutes = 43200,
            conditionsOfUse = "Valid 30 days",
            permittedJourneys = 10
        });
        ttResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var ticketTypeId = (await ttResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var idemKey = $"idem-{Guid.NewGuid():N}";
        using var acqReq1 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/acquire")
        {
            Content = JsonContent.Create(new { ticketTypeId })
        };
        acqReq1.Headers.Add("Idempotency-Key", idemKey);
        var acqResp1 = await passengerClient.SendAsync(acqReq1);
        acqResp1.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var acqDoc1 = JsonDocument.Parse(await acqResp1.Content.ReadAsStringAsync());
        var ticketId = acqDoc1.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        using var acqReq2 = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/acquire")
        {
            Content = JsonContent.Create(new { ticketTypeId })
        };
        acqReq2.Headers.Add("Idempotency-Key", idemKey);
        var acqResp2 = await passengerClient.SendAsync(acqReq2);
        acqResp2.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var acqDoc2 = JsonDocument.Parse(await acqResp2.Content.ReadAsStringAsync());
        acqDoc2.RootElement.GetProperty("data").GetProperty("id").GetGuid().ShouldBe(ticketId);

        // Ownership isolation: other passenger gets 403 Forbidden (TKT-D3, FR-ACC-03)
        var forbiddenTicket = await otherPassengerClient.GetAsync($"/api/v1/tickets/{ticketId}");
        forbiddenTicket.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // 6. Staff validates ticket twice on same trip -> 1 validation, 9 remaining, occupancy = 1 (FR-VAL-01..04, FR-OCC-01..02)
        var valPayload = new
        {
            ticketId,
            tripTemplateId,
            tripDate = "2026-12-07",
            timestampUtc = DateTime.UtcNow.AddMinutes(1)
        };
        var val1 = await staffClient.PostAsJsonAsync("/api/v1/validations", valPayload);
        val1.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var valDoc1 = JsonDocument.Parse(await val1.Content.ReadAsStringAsync());
        valDoc1.RootElement.GetProperty("data").GetProperty("accepted").GetBoolean().ShouldBeTrue();
        valDoc1.RootElement.GetProperty("data").GetProperty("duplicate").GetBoolean().ShouldBeFalse();
        valDoc1.RootElement.GetProperty("data").GetProperty("remainingJourneys").GetInt32().ShouldBe(9);
        valDoc1.RootElement.GetProperty("data").GetProperty("occupancy").GetInt32().ShouldBe(1);

        var val2 = await staffClient.PostAsJsonAsync("/api/v1/validations", valPayload);
        val2.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var valDoc2 = JsonDocument.Parse(await val2.Content.ReadAsStringAsync());
        valDoc2.RootElement.GetProperty("data").GetProperty("duplicate").GetBoolean().ShouldBeTrue();
        valDoc2.RootElement.GetProperty("data").GetProperty("remainingJourneys").GetInt32().ShouldBe(9);
        valDoc2.RootElement.GetProperty("data").GetProperty("occupancy").GetInt32().ShouldBe(1);

        // 7. Staff checks occupancy and history reports (FR-OCC-02, FR-HIS-01..02)
        var occResp = await staffClient.GetAsync($"/api/v1/staff/trips/{tripTemplateId}/2026-12-07/occupancy");
        occResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var occDoc = JsonDocument.Parse(await occResp.Content.ReadAsStringAsync());
        occDoc.RootElement.GetProperty("data").GetProperty("occupancy").GetInt32().ShouldBe(1);
        occDoc.RootElement.GetProperty("data").GetProperty("availableCapacity").GetInt32().ShouldBe(39);

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var reportResp = await staffClient.GetAsync($"/api/v1/staff/history/validations?from={today}&to={today}&lineId={lineId}");
        reportResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var repDoc = JsonDocument.Parse(await reportResp.Content.ReadAsStringAsync());
        repDoc.RootElement.GetProperty("data").GetProperty("acceptedCount").GetInt32().ShouldBe(1);

        // 8. Passenger RBAC enforcement (NFR-SEC-02)
        (await passengerClient.PostAsJsonAsync("/api/v1/stops", new { code = "BAD", name = "Bad" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await passengerClient.PostAsJsonAsync("/api/v1/validations", valPayload)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await passengerClient.GetAsync($"/api/v1/staff/trips/{tripTemplateId}/2026-12-07/occupancy")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await passengerClient.GetAsync($"/api/v1/staff/history/validations?from={today}&to={today}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
