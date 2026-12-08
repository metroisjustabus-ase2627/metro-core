# Validation — `ticket-validation-occupancy`

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Status:** Domain entities, `OccupancyLevelCalculator`, `ValidateTicketHandler`, atomic PostgreSQL `TripOccupancy` upsert, staff occupancy endpoint, and unit tests implemented and passing; PostgreSQL integration tests compiled and awaiting Docker/CI.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-VAL-01..04`, `FR-OCC-01..03` (`VAL-S1..S5`) | `VAL-T01..06` | `ValidateTicketHandler.cs`, `ValidationRepository.cs`, `OccupancyLevelCalculator.cs`, `ValidationsController.cs`, `OccupancyController.cs` | `TicketAndOccupancyDomainTests`, `TicketValidationHistoryHandlersTests`, `TransitFlowIntegrationTests` | **Pass (unit) / Compiled (integration)** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented ticket validation, rejection attempt logging, and atomic occupancy upsert.
- Human review and significant decision(s): Implemented `IncrementTripOccupancyAsync` using direct `DbCommand` bound to `CurrentTransaction` to avoid EF Core wrapping `INSERT ... RETURNING` in an invalid PostgreSQL subquery.

## Limitations and reflection

- Real PostgreSQL concurrency & unique-index integration verification runs in CI upon PR push.
