using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Network.Enums;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Network;

[Collection("Integration")]
public class NetworkIntegrationTests : IClassFixture<MetroApiFactory>
{
    private readonly MetroApiFactory _factory;

    public NetworkIntegrationTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-03")]
    [Trait("Requirement", "FR-NET-01")]
    [Trait("Requirement", "FR-NET-02")]
    public async Task OPS_S3_InvalidCommandsAndBadQueries_Return400Or404Cleanly()
    {
        using var staffClient = _factory.CreateClient();
        using var visitorClient = _factory.CreateClient();

        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffClient.UseBearer(staffTokens!.AccessToken);

        // Fewer than 2 stops -> 400 BadRequest (FR-OPS-03)
        var s1Resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code = $"INV1{Guid.NewGuid():N}"[..10], name = "Only Stop" });
        s1Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var s1Id = (await s1Resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var badLineResp = await staffClient.PostAsJsonAsync("/api/v1/lines", new
        {
            code = $"BL{Guid.NewGuid():N}"[..8],
            name = "Invalid One Stop Line",
            defaultCapacity = 25,
            stopIds = new[] { s1Id }
        });
        badLineResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Create valid 2-stop line, then reject non-increasing stop times (FR-OPS-03)
        var s2Resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code = $"INV2{Guid.NewGuid():N}"[..10], name = "Second Stop" });
        s2Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var s2Id = (await s2Resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var lineResp = await staffClient.PostAsJsonAsync("/api/v1/lines", new
        {
            code = $"VL{Guid.NewGuid():N}"[..8],
            name = "Valid Line",
            defaultCapacity = 30,
            stopIds = new[] { s1Id, s2Id }
        });
        lineResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var lineId = (await lineResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var badScheduleResp = await staffClient.PutAsJsonAsync($"/api/v1/lines/{lineId}/schedules", new
        {
            serviceDayType = ServiceDayType.Weekday,
            effectiveFrom = "2026-12-01",
            trips = new[]
            {
                new
                {
                    stopTimes = new[]
                    {
                        new { stopId = s1Id, expectedTime = "10:00:00" },
                        new { stopId = s2Id, expectedTime = "09:45:00" }
                    }
                }
            }
        });
        badScheduleResp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Anonymous query validation and 404 checks (FR-NET-02)
        (await visitorClient.GetAsync($"/api/v1/lines/{lineId}/trips?date=not-a-date")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await visitorClient.GetAsync($"/api/v1/lines/{Guid.NewGuid()}/trips?date=2026-12-07")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    [Trait("Requirement", "FR-OPS-01")]
    [Trait("Requirement", "FR-OPS-02")]
    [Trait("Requirement", "FR-NET-01")]
    [Trait("Requirement", "FR-NET-02")]
    [Trait("Requirement", "FR-NET-03")]
    [Trait("Requirement", "FR-NET-04")]
    [Trait("Requirement", "FR-DIS-01")]
    [Trait("Requirement", "FR-DIS-02")]
    [Trait("Requirement", "FR-DIS-03")]
    [Trait("Requirement", "FR-HIS-03")]
    public async Task NET_HIS_DIS_ScheduleVersioning_StopTimetable_DiversionClose_AndLineDeactivation_WorkEndToEnd()
    {
        using var staffClient = _factory.CreateClient();
        using var visitorClient = _factory.CreateClient();

        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffClient.UseBearer(staffTokens!.AccessToken);

        var s1Id = await CreateStopAsync(staffClient, $"N1{Guid.NewGuid():N}"[..10], "North Hub");
        var s2Id = await CreateStopAsync(staffClient, $"N2{Guid.NewGuid():N}"[..10], "Midtown");
        var s3Id = await CreateStopAsync(staffClient, $"N3{Guid.NewGuid():N}"[..10], "South Gate");

        var lineResp = await staffClient.PostAsJsonAsync("/api/v1/lines", new
        {
            code = $"NV{Guid.NewGuid():N}"[..8],
            name = "Versioning Line",
            defaultCapacity = 35,
            stopIds = new[] { s1Id, s2Id, s3Id }
        });
        lineResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var lineId = (await lineResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        // Schedule v1 effective 2026-12-01 (08:00 -> 08:15 -> 08:30)
        var schedV1 = await staffClient.PutAsJsonAsync($"/api/v1/lines/{lineId}/schedules", new
        {
            serviceDayType = ServiceDayType.Weekday,
            effectiveFrom = "2026-12-01",
            trips = new[]
            {
                new
                {
                    stopTimes = new[]
                    {
                        new { stopId = s1Id, expectedTime = "08:00:00" },
                        new { stopId = s2Id, expectedTime = "08:15:00" },
                        new { stopId = s3Id, expectedTime = "08:30:00" }
                    }
                }
            }
        });
        schedV1.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Schedule v2 effective 2026-12-10 (09:00 -> 09:20 -> 09:40) (FR-HIS-03)
        var schedV2 = await staffClient.PutAsJsonAsync($"/api/v1/lines/{lineId}/schedules", new
        {
            serviceDayType = ServiceDayType.Weekday,
            effectiveFrom = "2026-12-10",
            trips = new[]
            {
                new
                {
                    stopTimes = new[]
                    {
                        new { stopId = s1Id, expectedTime = "09:00:00" },
                        new { stopId = s2Id, expectedTime = "09:20:00" },
                        new { stopId = s3Id, expectedTime = "09:40:00" }
                    }
                }
            }
        });
        schedV2.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Past weekday 2026-12-07 preserves v1 schedule (FR-HIS-03 + FR-NET-02 stop timetable)
        var stopTripsResp = await visitorClient.GetAsync($"/api/v1/stops/{s2Id}/trips?date=2026-12-07");
        stopTripsResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var stopDoc = JsonDocument.Parse(await stopTripsResp.Content.ReadAsStringAsync()))
        {
            var match = stopDoc.RootElement.GetProperty("data").EnumerateArray().Single(t => t.GetProperty("lineId").GetGuid() == lineId);
            match.GetProperty("scheduledTime").GetString().ShouldBe("08:15:00");
        }

        // Future weekday 2026-12-10 resolves v2 schedule
        var lineTripsV2 = await visitorClient.GetAsync($"/api/v1/lines/{lineId}/trips?date=2026-12-10");
        lineTripsV2.StatusCode.ShouldBe(HttpStatusCode.OK);
        Guid tripV2Id;
        using (var v2Doc = JsonDocument.Parse(await lineTripsV2.Content.ReadAsStringAsync()))
        {
            var trip = v2Doc.RootElement.GetProperty("data")[0];
            tripV2Id = trip.GetProperty("tripTemplateId").GetGuid();
            trip.GetProperty("stopTimes")[0].GetProperty("scheduledTime").GetString().ShouldBe("09:00:00");
        }

        // Create diversion skipping s2Id (FR-DIS-01, FR-DIS-03, FR-NET-04)
        var divResp = await staffClient.PostAsJsonAsync("/api/v1/disruptions", new
        {
            type = DisruptionType.Diversion,
            scope = DisruptionScope.Line,
            targetLineId = lineId,
            startsAtUtc = "2026-12-10T08:00:00Z",
            endsAtUtc = "2026-12-10T12:00:00Z",
            delayMinutes = 5,
            description = "Roadworks bypassing Midtown",
            affectedStopIds = new[] { s2Id }
        });
        divResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var disruptionId = (await divResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var detailAfterDiv = await visitorClient.GetAsync($"/api/v1/trips/{tripV2Id}/2026-12-10");
        detailAfterDiv.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var detailDoc = JsonDocument.Parse(await detailAfterDiv.Content.ReadAsStringAsync()))
        {
            var stopTimes = detailDoc.RootElement.GetProperty("data").GetProperty("stopTimes");
            stopTimes[0].GetProperty("isSkipped").GetBoolean().ShouldBeFalse();
            stopTimes[1].GetProperty("isSkipped").GetBoolean().ShouldBeTrue();
            stopTimes[2].GetProperty("isSkipped").GetBoolean().ShouldBeFalse();
        }

        // Close disruption -> removed from /active, preserved in staff history (FR-DIS-02, FR-HIS-02)
        var closeResp = await staffClient.PostAsync($"/api/v1/disruptions/{disruptionId}/close", null);
        closeResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var activeResp = await visitorClient.GetAsync("/api/v1/disruptions/active");
        activeResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var activeDoc = JsonDocument.Parse(await activeResp.Content.ReadAsStringAsync()))
        {
            var stillActive = activeDoc.RootElement.GetProperty("data").EnumerateArray()
                .Any(x => x.GetProperty("id").GetGuid() == disruptionId);
            stillActive.ShouldBeFalse();
        }

        var disHistoryResp = await staffClient.GetAsync("/api/v1/staff/history/disruptions?from=2026-12-01&to=2026-12-31&page=1&pageSize=50");
        disHistoryResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var disHistoryDoc = JsonDocument.Parse(await disHistoryResp.Content.ReadAsStringAsync()))
        {
            var foundInHistory = disHistoryDoc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray()
                .Any(x => x.GetProperty("id").GetGuid() == disruptionId);
            foundInHistory.ShouldBeTrue();
        }

        // Deactivate line -> subsequent trips query returns 404 (FR-OPS-01)
        var deactivateResp = await staffClient.DeleteAsync($"/api/v1/lines/{lineId}");
        deactivateResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await visitorClient.GetAsync($"/api/v1/lines/{lineId}/trips?date=2026-12-10")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private static async Task<Guid> CreateStopAsync(HttpClient staffClient, string code, string name)
    {
        var resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code, name });
        resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;
    }
}
