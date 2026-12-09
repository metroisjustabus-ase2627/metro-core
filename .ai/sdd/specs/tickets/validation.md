# Validation — `tickets`

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Status:** Domain entities, `Q-01` validity activation, idempotent acquisition (`23505` recovery), ownership `403`/`404`, EF Core/Dapper persistence, controllers, unit tests, and PostgreSQL integration tests implemented and passing in CI Run #46.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-TKT-01..06`, `Q-01` (`TKT-S1`, `TKT-S4`) | `TKT-T01..03`, `TKT-T06` | `TicketType.cs`, `Ticket.cs`, `TicketMappings.cs`, `TicketQueryRepository.cs` | `TicketAndOccupancyDomainTests` | **Pass** (unit) |
| `FR-TKT-04`, `FR-ACC-03`, `NFR-SEC-02` (`TKT-S2`, `TKT-S3`, `TKT-S5`) | `TKT-T04..05` | `TicketHandlers.cs`, `TicketTypesController.cs`, `TicketsController.cs` | `TicketValidationHistoryHandlersTests`, `TransitFlowIntegrationTests`, `TicketValidationAndHistoryIntegrationTests.TKT_WithdrawTicketType_HidesFromPassengerCatalog_AndPreservesExistingTicket`, `StaffEndpointAuthorizationMatrixTests` | **Pass** (CI Run #46) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).
- Integration CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed, **182 / 182 total passed**). **PL7 Red-to-Green note:** CI Run #45 caught `409 Conflict` when acquiring a withdrawn ticket type (test initially expected `400`), aligned and verified in Run #46. Covers idempotent `Idempotency-Key` retries, withdrawal catalog filtering (`includeWithdrawn=true` staff vs passenger), preserved passenger wallet, `403` ownership isolation, and `401`/`403` Staff/Passenger route protection.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented ticket catalog, acquisition idempotency, ownership checks, and tests.
- Human review and significant decision(s): Added `ResultStatus.Forbidden` to `ApiResult<T>` and `ApiController.FromResult` so cross-passenger lookups return `403 Forbidden` cleanly per `TKT-D3`.

## Limitations and reflection

- HTTP + PostgreSQL catalog, withdrawal, idempotency, and ownership flows are verified in CI Run #46; concurrent `POST /tickets/acquire` race behavior is unit-tested with simulated SQLSTATE `23505`.
