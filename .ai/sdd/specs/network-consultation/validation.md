# Validation — `network-consultation`

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Status:** Dapper read side, domain day-type resolver, handlers, anonymous controllers, and unit tests implemented and passing; PostgreSQL integration tests compiled and awaiting Docker/CI execution.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-NET-01`, `FR-NET-02`, `FR-NET-03` (`NET-S1..S5`) | `NET-T01..05` | `ServiceDayResolver.cs`, `NetworkQueryHandlers.cs`, `NetworkQueryRepository.cs`, `LinesController.cs`, `StopsController.cs`, `TripsController.cs` | `ServiceDayResolver_MapsCalendarDatesCorrectly`, `GetLineTripsByDateHandler_AppliesDisruptionDelayAndPassengerOccupancyLevel` | **Pass** (unit) |
| `NFR-AV-01` (`NET-S6`) | `NET-T06` | `NetworkQueryRepository.cs`, `OutboxRelayBackgroundService.cs` | `TransitFlowIntegrationTests.EndToEndCoreTransitFlow_WorksWithRealPostgreSQL_AndWithoutRabbitMQ` | **Compiled (pending Docker/CI)** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build & format: `dotnet build Metro.sln -c Release` (0 warnings, 0 errors); `dotnet format whitespace Metro.sln --no-restore --verify-no-changes` (exit 0).
- Unit tests: `Metro.Domain.Tests` (42/42 passed) and `Metro.Application.Tests` (65/65 passed).
- Integration tests: compiled cleanly; awaiting Docker/CI execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented Dapper consultation queries, `DateOnly`/`TimeOnly` type handlers, and disruption/occupancy overlays.
- Human review and significant decision(s): Added custom Dapper `DateOnlyTypeHandler`, `NullableDateOnlyTypeHandler`, and `TimeOnlyTypeHandler` to prevent Npgsql 10 Dapper mapping failures.

## Limitations and reflection

- End-to-end PostgreSQL queries in `TransitFlowIntegrationTests` will execute in GitHub Actions CI upon PR push.
