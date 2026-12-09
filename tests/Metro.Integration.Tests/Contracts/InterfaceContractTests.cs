using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Metro.Domain.Disruptions.Enums;
using Metro.Domain.Network.Enums;
using Metro.Integration.Tests.Infrastructure;
using Metro.Infrastructure.PostgreSQL.Contexts;
using Metro.Messaging.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Metro.Integration.Tests.Contracts;

[Collection("Integration")]
public class InterfaceContractTests : IClassFixture<MetroApiFactory>
{
    private static readonly JsonSerializerOptions ContractJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly MetroApiFactory _factory;

    public InterfaceContractTests(MetroApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    [Trait("Requirement", "CON-ARC-04")]
    [Trait("Requirement", "CON-TST-01")]
    public async Task OpenApiDocument_ExposesVersionedV1PathsAndBearerSecurity()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/swagger/ApiV1/swagger.json");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var body = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;

        root.GetProperty("openapi").GetString()!.ShouldStartWith("3.");
        root.GetProperty("info").GetProperty("title").GetString().ShouldBe("Metro API");
        root.GetProperty("info").GetProperty("version").GetString().ShouldBe("v1");

        var securitySchemes = root.GetProperty("components").GetProperty("securitySchemes");
        securitySchemes.TryGetProperty("Bearer", out _).ShouldBeTrue();

        var paths = root.GetProperty("paths");
        AssertPathOperations(paths, "/health", "get");
        AssertPathOperations(paths, "/api/v1/login", "post");
        AssertPathOperations(paths, "/api/v1/users", "get", "post");
        AssertPathOperations(paths, "/api/v1/users/me", "get");
        AssertPathOperations(paths, "/api/v1/stops", "get", "post");
        AssertPathOperations(paths, "/api/v1/stops/{stopId}/trips", "get");
        AssertPathOperations(paths, "/api/v1/lines", "get", "post");
        AssertPathOperations(paths, "/api/v1/lines/{lineId}/trips", "get");
        AssertPathOperations(paths, "/api/v1/lines/{lineId}/schedules", "put");
        AssertPathOperations(paths, "/api/v1/trips/{tripTemplateId}/{date}", "get");
        AssertPathOperations(paths, "/api/v1/trips/{tripTemplateId}/capacity", "put");
        AssertPathOperations(paths, "/api/v1/disruptions/active", "get");
        AssertPathOperations(paths, "/api/v1/disruptions", "post");
        AssertPathOperations(paths, "/api/v1/disruptions/{id}", "put");
        AssertPathOperations(paths, "/api/v1/disruptions/{id}/close", "post");
        AssertPathOperations(paths, "/api/v1/ticket-types", "get", "post");
        AssertPathOperations(paths, "/api/v1/ticket-types/{id}", "put");
        AssertPathOperations(paths, "/api/v1/ticket-types/{id}/withdraw", "post");
        AssertPathOperations(paths, "/api/v1/tickets/acquire", "post");
        AssertPathOperations(paths, "/api/v1/tickets/mine", "get");
        AssertPathOperations(paths, "/api/v1/tickets/{id}", "get");
        AssertPathOperations(paths, "/api/v1/validations", "post");
        AssertPathOperations(paths, "/api/v1/staff/trips/{tripTemplateId}/{date}/occupancy", "get");
        AssertPathOperations(paths, "/api/v1/staff/history/validations", "get");
        AssertPathOperations(paths, "/api/v1/staff/history/disruptions", "get");
        AssertPathOperations(paths, "/api/v1/staff/history/tickets", "get");
    }

    [Fact]
    [Trait("Requirement", "CON-ARC-04")]
    [Trait("Requirement", "CON-TST-01")]
    [Trait("Requirement", "NFR-CON-01")]
    public async Task OutboxEvents_EmittedByScheduleAndDisruptionCommands_ConformToVersionedJsonSchemas()
    {
        using var staffClient = _factory.CreateClient();
        var (_, staffTokens) = await ApiTestClient.LoginAsync(
            staffClient,
            MetroApiFactory.SeedStaffEmail,
            MetroApiFactory.SeedStaffPassword);
        staffTokens.ShouldNotBeNull();
        staffClient.UseBearer(staffTokens.AccessToken);

        var correlationId = $"contract-{Guid.NewGuid():N}";
        staffClient.DefaultRequestHeaders.Add("X-Correlation-Id", correlationId);

        var s1Resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code = $"CS1{Guid.NewGuid():N}"[..10], name = "Contract Stop 1" });
        s1Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var s1Id = (await s1Resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var s2Resp = await staffClient.PostAsJsonAsync("/api/v1/stops", new { code = $"CS2{Guid.NewGuid():N}"[..10], name = "Contract Stop 2" });
        s2Resp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var s2Id = (await s2Resp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var lineResp = await staffClient.PostAsJsonAsync("/api/v1/lines", new
        {
            code = $"CL{Guid.NewGuid():N}"[..8],
            name = "Contract Line",
            defaultCapacity = 30,
            stopIds = new[] { s1Id, s2Id }
        });
        lineResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        var lineId = (await lineResp.Content.ReadFromJsonAsync<ApiTestClient.ApiEnvelope<ApiTestClient.CreatedIdDto>>(ApiTestClient.JsonOptions))!.Data!.Id;

        var schedResp = await staffClient.PutAsJsonAsync($"/api/v1/lines/{lineId}/schedules", new
        {
            serviceDayType = ServiceDayType.Weekday,
            effectiveFrom = "2026-12-07",
            trips = new[]
            {
                new
                {
                    stopTimes = new[]
                    {
                        new { stopId = s1Id, expectedTime = "10:00:00" },
                        new { stopId = s2Id, expectedTime = "10:15:00" }
                    }
                }
            }
        });
        schedResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        var disResp = await staffClient.PostAsJsonAsync("/api/v1/disruptions", new
        {
            type = DisruptionType.Delay,
            scope = DisruptionScope.Line,
            targetLineId = lineId,
            startsAtUtc = "2026-12-07T09:00:00Z",
            endsAtUtc = "2026-12-07T13:00:00Z",
            delayMinutes = 12,
            description = "Contract test delay"
        });
        disResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostgreSQLContext>();
        var outboxRows = await db.OutboxMessages
            .AsNoTracking()
            .Where(x => x.CorrelationId == correlationId)
            .ToListAsync();

        var networkMsg = outboxRows.Single(x => x.EventType == EventTypes.NetworkChangedV1);
        var disruptionMsg = outboxRows.Single(x => x.EventType == EventTypes.DisruptionChangedV1);

        var repoRoot = LocateRepositoryRoot();
        var networkSchemaPath = Path.Combine(repoRoot, "docs", "schemas", "events", "network-changed.v1.schema.json");
        var disruptionSchemaPath = Path.Combine(repoRoot, "docs", "schemas", "events", "disruption-changed.v1.schema.json");

        ValidatePayloadAgainstJsonSchema(networkMsg.PayloadJson, networkSchemaPath);
        ValidatePayloadAgainstJsonSchema(disruptionMsg.PayloadJson, disruptionSchemaPath);

        var netEvt = JsonSerializer.Deserialize<NetworkChangedEventV1>(networkMsg.PayloadJson, ContractJsonOptions);
        netEvt.ShouldNotBeNull();
        netEvt.SchemaVersion.ShouldBe(EventSchemaVersions.V1);
        netEvt.LineId.ShouldBe(lineId);
        netEvt.ChangeKind.ShouldBe("ScheduleUpdated");

        var disEvt = JsonSerializer.Deserialize<DisruptionChangedEventV1>(disruptionMsg.PayloadJson, ContractJsonOptions);
        disEvt.ShouldNotBeNull();
        disEvt.SchemaVersion.ShouldBe(EventSchemaVersions.V1);
        disEvt.LineId.ShouldBe(lineId);
        disEvt.DelayMinutes.ShouldBe(12);
        disEvt.ChangeKind.ShouldBe("Created");
    }

    private static void AssertPathOperations(JsonElement paths, string pathKey, params string[] expectedMethods)
    {
        paths.TryGetProperty(pathKey, out var pathObj).ShouldBeTrue($"Missing OpenAPI path '{pathKey}'.");
        foreach (var method in expectedMethods)
        {
            pathObj.TryGetProperty(method, out _).ShouldBeTrue($"Missing HTTP method '{method}' on path '{pathKey}'.");
        }
    }

    private static string LocateRepositoryRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Metro.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Metro.sln above test execution directory.");
    }

    private static void ValidatePayloadAgainstJsonSchema(string payloadJson, string schemaFilePath)
    {
        File.Exists(schemaFilePath).ShouldBeTrue($"Schema file not found: {schemaFilePath}");

        using var schemaDoc = JsonDocument.Parse(File.ReadAllText(schemaFilePath));
        using var payloadDoc = JsonDocument.Parse(payloadJson);

        var schemaRoot = schemaDoc.RootElement;
        var payloadRoot = payloadDoc.RootElement;
        payloadRoot.ValueKind.ShouldBe(JsonValueKind.Object);

        var schemaProps = schemaRoot.GetProperty("properties");

        foreach (var requiredProp in schemaRoot.GetProperty("required").EnumerateArray())
        {
            var name = requiredProp.GetString()!;
            payloadRoot.TryGetProperty(name, out var val).ShouldBeTrue($"Missing required property '{name}' for {schemaFilePath}.");
            val.ValueKind.ShouldNotBe(JsonValueKind.Null, $"Required property '{name}' cannot be null.");
        }

        var additionalAllowed = !schemaRoot.TryGetProperty("additionalProperties", out var ap) || ap.GetBoolean();
        if (!additionalAllowed)
        {
            foreach (var prop in payloadRoot.EnumerateObject())
            {
                schemaProps.TryGetProperty(prop.Name, out _).ShouldBeTrue(
                    $"Unexpected property '{prop.Name}' violates additionalProperties:false in {schemaFilePath}.");
            }
        }

        foreach (var schemaProp in schemaProps.EnumerateObject())
        {
            if (!payloadRoot.TryGetProperty(schemaProp.Name, out var propVal) || propVal.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            if (schemaProp.Value.TryGetProperty("const", out var constVal))
            {
                propVal.GetString().ShouldBe(constVal.GetString());
            }

            if (schemaProp.Value.TryGetProperty("enum", out var enumVals))
            {
                var allowed = enumVals.EnumerateArray().Select(x => x.GetString()).ToHashSet(StringComparer.Ordinal);
                allowed.ShouldContain(propVal.GetString(), $"Invalid enum value for '{schemaProp.Name}'.");
            }

            if (schemaProp.Value.TryGetProperty("format", out var fmt))
            {
                var formatName = fmt.GetString();
                if (formatName == "uuid")
                {
                    Guid.TryParse(propVal.GetString(), out _).ShouldBeTrue($"Invalid uuid in '{schemaProp.Name}'.");
                }
                else if (formatName == "date-time")
                {
                    DateTimeOffset.TryParse(propVal.GetString(), out _).ShouldBeTrue($"Invalid date-time in '{schemaProp.Name}'.");
                }
            }

            if (schemaProp.Value.TryGetProperty("minLength", out var minLen))
            {
                propVal.GetString()!.Length.ShouldBeGreaterThanOrEqualTo(minLen.GetInt32());
            }
        }
    }
}
