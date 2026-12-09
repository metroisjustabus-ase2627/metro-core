using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Network.Enums;
using Metro.Domain.Validations;
using Metro.Integration.Tests.Infrastructure;
using Shouldly;

namespace Metro.Integration.Tests.Tickets;

[Collection("Integration")]
public class TicketValidationAndHistoryIntegrationTests : IClassFixture<MetroApiFactory>
{
    private readonly MetroApiFactory _factory;

    public TicketValidationAndHistoryIntegrationTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "FR-TKT-01")]
    [Trait("Requirement", "FR-TKT-02")]
    [Trait("Requirement", "FR-TKT-05")]
    [Trait("Requirement", "FR-TKT-06")]
    public async Task TKT_WithdrawTicketType_HidesFromPassengerCatalog_AndPreservesExistingTicket()
    {
        using var staffClient = _factory.CreateClient();
        using var passengerClient = _factory.CreateClient();

        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffClient.UseBearer(staffTokens!.AccessToken);

        var pEmail = $"tkt-p-{Guid.NewGuid():N}@example.com";
        (await ApiTestClient.RegisterAsync(passengerClient, pEmail, "Password123!")).Response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var (_, pTokens) = await ApiTestClient.LoginAsync(passengerClient, pEmail, "Password123!");
        passengerClient.UseBearer(pTokens!.AccessToken);

        var typeName = $"Promo-{Guid.NewGuid():N}"[..16];
        var createTtResp = await staffClient.PostAsJsonAsync("/api/v1/ticket-types", new
        {
            name = typeName,
            price = 2.00m,
            validityDurationMinutes = 120,
            conditionsOfUse = "Single journey",
            permittedJourneys = 1
        });
        createTtResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var ticketTypeId = (await createTtResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        // Passenger buys a ticket before withdrawal
        using var acqReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/acquire")
        {
            Content = JsonContent.Create(new { ticketTypeId })
        };
        acqReq.Headers.Add("Idempotency-Key", $"wd-{Guid.NewGuid():N}");
        var acqResp = await passengerClient.SendAsync(acqReq);
        acqResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var acqDoc = JsonDocument.Parse(await acqResp.Content.ReadAsStringAsync());
        var ticketId = acqDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        // Staff withdraws ticket type (FR-TKT-01)
        var withdrawResp = await staffClient.PostAsync($"/api/v1/ticket-types/{ticketTypeId}/withdraw", null);
        withdrawResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Passenger catalog hides withdrawn type, even if passenger passes includeWithdrawn=true (FR-TKT-02)
        var passengerCatalog = await passengerClient.GetAsync("/api/v1/ticket-types?includeWithdrawn=true");
        passengerCatalog.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var pCatDoc = JsonDocument.Parse(await passengerCatalog.Content.ReadAsStringAsync()))
        {
            pCatDoc.RootElement.GetProperty("data").EnumerateArray()
                .Any(x => x.GetProperty("id").GetGuid() == ticketTypeId)
                .ShouldBeFalse();
        }

        // Buying withdrawn type fails with 409 Conflict ("Ticket type is no longer on sale.")
        using var acqWithdrawnReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/acquire")
        {
            Content = JsonContent.Create(new { ticketTypeId })
        };
        acqWithdrawnReq.Headers.Add("Idempotency-Key", $"wd-after-{Guid.NewGuid():N}");
        (await passengerClient.SendAsync(acqWithdrawnReq)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Staff catalog with includeWithdrawn=true shows it with isOnSale == false
        var staffCatalog = await staffClient.GetAsync("/api/v1/ticket-types?includeWithdrawn=true");
        staffCatalog.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var sCatDoc = JsonDocument.Parse(await staffCatalog.Content.ReadAsStringAsync()))
        {
            var item = sCatDoc.RootElement.GetProperty("data").EnumerateArray()
                .Single(x => x.GetProperty("id").GetGuid() == ticketTypeId);
            item.GetProperty("isOnSale").GetBoolean().ShouldBeFalse();
        }

        // Passenger wallet still retains previously acquired ticket (FR-TKT-05)
        var mineResp = await passengerClient.GetAsync("/api/v1/tickets/mine");
        mineResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var mineDoc = JsonDocument.Parse(await mineResp.Content.ReadAsStringAsync()))
        {
            mineDoc.RootElement.GetProperty("data").EnumerateArray()
                .Any(x => x.GetProperty("id").GetGuid() == ticketId)
                .ShouldBeTrue();
        }
    }

    [Fact]
    [Trait("Requirement", "FR-VAL-01")]
    [Trait("Requirement", "FR-VAL-02")]
    [Trait("Requirement", "FR-VAL-03")]
    [Trait("Requirement", "FR-OCC-01")]
    [Trait("Requirement", "FR-OCC-03")]
    [Trait("Requirement", "FR-HIS-01")]
    [Trait("Requirement", "FR-HIS-02")]
    public async Task VAL_Rejections_Exhaustion_And_HistoryReport_WorkAgainstRealPostgreSQL()
    {
        using var staffClient = _factory.CreateClient();
        using var passengerClient = _factory.CreateClient();

        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffClient.UseBearer(staffTokens!.AccessToken);

        var pEmail = $"val-p-{Guid.NewGuid():N}@example.com";
        (await ApiTestClient.RegisterAsync(passengerClient, pEmail, "Password123!")).Response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var (_, pTokens) = await ApiTestClient.LoginAsync(passengerClient, pEmail, "Password123!");
        passengerClient.UseBearer(pTokens!.AccessToken);

        var s1Id = await CreateStopAsync(staffClient, $"V1{Guid.NewGuid():N}"[..10], "Origin");
        var s2Id = await CreateStopAsync(staffClient, $"V2{Guid.NewGuid():N}"[..10], "Terminal");

        var lineResp = await staffClient.PostAsJsonAsync("/api/v1/lines", new
        {
            code = $"VL{Guid.NewGuid():N}"[..8],
            name = "Validation Line",
            defaultCapacity = 2,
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
                        new { stopId = s1Id, expectedTime = "14:00:00" },
                        new { stopId = s2Id, expectedTime = "14:20:00" }
                    }
                },
                new
                {
                    stopTimes = new[]
                    {
                        new { stopId = s1Id, expectedTime = "15:00:00" },
                        new { stopId = s2Id, expectedTime = "15:20:00" }
                    }
                }
            }
        });
        schedResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        var tripsResp = await staffClient.GetAsync($"/api/v1/lines/{lineId}/trips?date=2026-12-07");
        tripsResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var tripsDoc = JsonDocument.Parse(await tripsResp.Content.ReadAsStringAsync());
        var trip1Id = tripsDoc.RootElement.GetProperty("data")[0].GetProperty("tripTemplateId").GetGuid();
        var trip2Id = tripsDoc.RootElement.GetProperty("data")[1].GetProperty("tripTemplateId").GetGuid();

        var ttResp = await staffClient.PostAsJsonAsync("/api/v1/ticket-types", new
        {
            name = $"Single-{Guid.NewGuid():N}"[..16],
            price = 1.80m,
            validityDurationMinutes = 60,
            conditionsOfUse = "One trip",
            permittedJourneys = 1
        });
        ttResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var ticketTypeId = (await ttResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        using var acqReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tickets/acquire")
        {
            Content = JsonContent.Create(new { ticketTypeId })
        };
        acqReq.Headers.Add("Idempotency-Key", $"val-tkt-{Guid.NewGuid():N}");
        var acqResp = await passengerClient.SendAsync(acqReq);
        acqResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var acqDoc = JsonDocument.Parse(await acqResp.Content.ReadAsStringAsync());
        var ticketId = acqDoc.RootElement.GetProperty("data").GetProperty("id").GetGuid();

        // 1. Unknown ticket -> rejected (unknown_ticket)
        await AssertValidationAsync(staffClient, Guid.NewGuid(), trip1Id, "2026-12-07", expectedAccepted: false, ValidationReasonCodes.UnknownTicket);

        // 2. Unknown trip -> rejected (unknown_trip), ticket not consumed
        await AssertValidationAsync(staffClient, ticketId, Guid.NewGuid(), "2026-12-07", expectedAccepted: false, ValidationReasonCodes.UnknownTrip);

        // 3. Cancelled trip -> rejected (trip_cancelled), ticket not consumed
        var cancelResp = await staffClient.PostAsJsonAsync("/api/v1/disruptions", new
        {
            type = DisruptionType.Cancellation,
            scope = DisruptionScope.Trip,
            targetLineId = lineId,
            targetTripTemplateId = trip1Id,
            targetDate = "2026-12-07",
            startsAtUtc = "2026-12-07T00:00:00Z",
            endsAtUtc = "2026-12-07T23:59:59Z",
            description = "Trip 1 cancelled"
        });
        cancelResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var cancelId = (await cancelResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        await AssertValidationAsync(staffClient, ticketId, trip1Id, "2026-12-07", expectedAccepted: false, ValidationReasonCodes.TripCancelled);

        // Close cancellation, validate accepted -> Exhausted state & Medium/High occupancy (1 of 2 = 50% -> High)
        (await staffClient.PostAsync($"/api/v1/disruptions/{cancelId}/close", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var acceptedData = await AssertValidationAsync(staffClient, ticketId, trip1Id, "2026-12-07", expectedAccepted: true, expectedReason: null);
        acceptedData.GetProperty("remainingJourneys").GetInt32().ShouldBe(0);
        acceptedData.GetProperty("ticketState").GetString().ShouldBe("Exhausted");
        acceptedData.GetProperty("occupancy").GetInt32().ShouldBe(1);

        // 4. Exhausted ticket on trip2 -> rejected (exhausted)
        await AssertValidationAsync(staffClient, ticketId, trip2Id, "2026-12-07", expectedAccepted: false, ValidationReasonCodes.Exhausted);

        // Passenger consultation sees anonymous occupancy level update (FR-OCC-03)
        var publicDetail = await staffClient.GetAsync($"/api/v1/trips/{trip1Id}/2026-12-07");
        publicDetail.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var publicDetailDoc = JsonDocument.Parse(await publicDetail.Content.ReadAsStringAsync());
        var occupancyLevel = publicDetailDoc.RootElement.GetProperty("data").GetProperty("occupancyLevel").GetString();
        occupancyLevel.ShouldNotBe("Low");

        // Staff validation report for this line counts 1 accepted + 2 rejected (trip_cancelled & exhausted) (FR-HIS-01)
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var reportResp = await staffClient.GetAsync($"/api/v1/staff/history/validations?from=2026-12-01&to={today}&lineId={lineId}");
        reportResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var reportDoc = JsonDocument.Parse(await reportResp.Content.ReadAsStringAsync()))
        {
            var data = reportDoc.RootElement.GetProperty("data");
            data.GetProperty("acceptedCount").GetInt32().ShouldBe(1);
            data.GetProperty("rejectedCount").GetInt32().ShouldBe(2);
            var byReason = data.GetProperty("rejectedByReason");
            byReason.GetProperty(ValidationReasonCodes.TripCancelled).GetInt32().ShouldBe(1);
            byReason.GetProperty(ValidationReasonCodes.Exhausted).GetInt32().ShouldBe(1);
        }

        // Staff ticket issuance history contains the issued ticket (FR-HIS-02)
        var ticketHistResp = await staffClient.GetAsync($"/api/v1/staff/history/tickets?from=2026-12-01&to={today}&page=1&pageSize=50");
        ticketHistResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        using (var ticketHistDoc = JsonDocument.Parse(await ticketHistResp.Content.ReadAsStringAsync()))
        {
            ticketHistDoc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray()
                .Any(x => x.GetProperty("id").GetGuid() == ticketId)
                .ShouldBeTrue();
        }
    }

    private static async Task<Guid> CreateStopAsync(HttpClient staffClient, string code, string name)
    {
        var resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code, name });
        resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;
    }

    private static async Task<JsonElement> AssertValidationAsync(
        HttpClient staffClient,
        Guid ticketId,
        Guid tripTemplateId,
        string tripDate,
        bool expectedAccepted,
        string? expectedReason)
    {
        var resp = await staffClient.PostAsJsonAsync("/api/v1/validations", new
        {
            ticketId,
            tripTemplateId,
            tripDate,
            timestampUtc = DateTime.UtcNow
        });
        resp.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var data = doc.RootElement.GetProperty("data").Clone();
        data.GetProperty("accepted").GetBoolean().ShouldBe(expectedAccepted);
        if (expectedReason is null)
        {
            data.GetProperty("reasonCode").ValueKind.ShouldBe(JsonValueKind.Null);
        }
        else
        {
            data.GetProperty("reasonCode").GetString().ShouldBe(expectedReason);
        }

        return data;
    }
}
