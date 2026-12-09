# Validation — `network-consultation`

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Status:** Dapper read side, domain day-type resolver, handlers, anonymous controllers, unit tests, and Testcontainers PostgreSQL integration tests implemented and passing in CI Run #46.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-NET-01`, `FR-NET-02`, `FR-NET-03` (`NET-S1..S5`) | `NET-T01..05` | `ServiceDayResolver.cs`, `NetworkQueryHandlers.cs`, `NetworkQueryRepository.cs`, `LinesController.cs`, `StopsController.cs`, `TripsController.cs` | `NetworkDomainTests`, `NetworkHandlersTests`, `NetworkIntegrationTests.*`, `TransitFlowIntegrationTests` | **Pass** (unit + CI Run #46 integration) |
| `NFR-AV-01` (`NET-S6`) | `NET-T06` | `NetworkQueryRepository.cs`, `OutboxRelayBackgroundService.cs` | `TransitFlowIntegrationTests.EndToEndCoreTransitFlow_WorksWithRealPostgreSQL_AndWithoutRabbitMQ` | **Pass** (CI Run #46 integration) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build & format: `dotnet build Metro.sln -c Release` (0 warnings, 0 errors); `dotnet format whitespace Metro.sln --no-restore --verify-no-changes` (exit 0).
- Unit tests: `Metro.Domain.Tests` (42/42 passed) and `Metro.Application.Tests` (65/65 passed).
- Integration tests & CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed against `postgres:16-alpine`), covering `NetworkIntegrationTests` (line trips, stop timetables, invalid date `400`, missing line `404`, active disruption overlay) and `TransitFlowIntegrationTests`; total **182 / 182 passed**, `Static Analysis and Security Checks` = **success**.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented Dapper consultation queries, `DateOnly`/`TimeOnly` type handlers, and disruption/occupancy overlays.
- Human review and significant decision(s): Added custom Dapper `DateOnlyTypeHandler`, `NullableDateOnlyTypeHandler`, and `TimeOnlyTypeHandler` to prevent Npgsql 10 Dapper mapping failures.

## Limitations and reflection

- Backend API + PostgreSQL integration flows are verified in CI Run #46 (`Metro.Infrastructure.PostgreSQL.Dapper`: 84.7% line coverage); UI E2E against `metro-web` remains pending frontend merge to `main`.
