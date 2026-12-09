# Validation — `ticket-validation-occupancy`

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Status:** Domain entities, `OccupancyLevelCalculator`, `ValidateTicketHandler`, atomic PostgreSQL `TripOccupancy` upsert, staff occupancy endpoint, unit tests, and PostgreSQL integration tests implemented and passing in CI Run #46.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-VAL-01..04`, `FR-OCC-01..03` (`VAL-S1..S5`) | `VAL-T01..06` | `ValidateTicketHandler.cs`, `ValidationRepository.cs`, `OccupancyLevelCalculator.cs`, `ValidationsController.cs`, `OccupancyController.cs` | `TicketAndOccupancyDomainTests`, `TicketValidationHistoryHandlersTests`, `TransitFlowIntegrationTests`, `TicketValidationAndHistoryIntegrationTests.VAL_Rejections_Exhaustion_And_HistoryReport_WorkAgainstRealPostgreSQL`, `StaffEndpointAuthorizationMatrixTests` | **Pass** (CI Run #46) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).
- Integration CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed against `postgres:16-alpine`, **182 / 182 total passed**). Verifies single-consumption + duplicate validation idempotency (`TransitFlowIntegrationTests`), HTTP rejection codes (`unknown_ticket`, `unknown_trip`, `trip_cancelled`, `exhausted`) without journey consumption, public anonymous `occupancyLevel` escalation, Staff exact occupancy counters, and Staff `401`/`403` RBAC (`StaffEndpointAuthorizationMatrixTests`). `expired` and `not_yet_valid` rejections are verified at unit level in `TicketValidationHistoryHandlersTests`.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented ticket validation, rejection attempt logging, and atomic occupancy upsert.
- Human review and significant decision(s): Implemented `IncrementTripOccupancyAsync` using direct `DbCommand` bound to `CurrentTransaction` to avoid EF Core wrapping `INSERT ... RETURNING` in an invalid PostgreSQL subquery.

## Limitations and reflection

- HTTP + PostgreSQL validation, rejection logging, and occupancy flows pass in CI Run #46 (`Static Analysis and Security Checks` = `success`).
