# Validation — `network-maintenance`

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Status:** Domain, Application, EF Core mappings/migration, API controllers, unit tests, Staff RBAC matrix, OpenAPI/event contract tests, and PostgreSQL integration tests implemented and passing in CI Run #46.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-OPS-01`, `FR-OPS-03`, `FR-OCC-04` (`OPS-S1`, `OPS-S4`) | `OPS-T01..04` | `src/Domain/Metro.Domain/Network/`, `src/Application/Metro.Application/Network/` | `NetworkDomainTests`, `NetworkHandlersTests` | **Pass** (unit) |
| `FR-OPS-02`, `FR-OPS-03` (`OPS-S2`, `OPS-S3`) | `OPS-T02..04` | `NetworkCommandHandlers.cs`, `NetworkValidators.cs`, `20261206184520_AddCoreTransitDomainAndOutbox.cs` | `UpsertScheduleHandler_VersionsPreviousSchedule_AndWritesNetworkChangedOutboxEvent` | **Pass** (unit) |
| `FR-OPS-01..04`, `NFR-SEC-02` (`OPS-S5`) | `OPS-T05` | `StopsController.cs`, `LinesController.cs`, `TripsController.cs` | `TransitFlowIntegrationTests`, `NetworkIntegrationTests.OPS_S3_InvalidCommandsAndBadQueries_Return400Or404Cleanly`, `StaffEndpointAuthorizationMatrixTests`, `InterfaceContractTests` | **Pass** (CI Run #46) |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build & analyzers: `dotnet build Metro.sln --no-restore -c Release -p:EnableNETAnalyzers=true -p:AnalysisLevel=latest` -> `Build succeeded. 0 Warning(s), 0 Error(s)`.
- Migration check: `dotnet-ef migrations has-pending-model-changes --no-build --context PostgreSQLContext` -> `No changes have been made to the model since the last migration.`
- Unit tests: `Metro.Domain.Tests` (42/42 passed) and `Metro.Application.Tests` (65/65 passed).
- Integration tests & CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed against `postgres:16-alpine`, **182 / 182 total passed**), covering 1-stop line rejection (`400`), non-increasing stop times (`400`), schedule versioning, line deactivation (`404`), Staff `401`/`403` authorization matrix, and `network.changed.v1` Outbox schema compliance; `Static Analysis and Security Checks` = **success**.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented Clean Architecture entities, validators, EF Core migration, and tests following `.ai/sdd/specs/network-maintenance/design.md`.
- Human review and significant decision(s): Caught and fixed EF Core tracked child-collection update pitfall (`ValueGeneratedNever()` + detached update guard on `LineRepository`) before migration generation.

## Limitations and reflection

- Backend maintenance commands, EF migrations, and PostgreSQL integration flows are verified in CI Run #46 (`Metro.Infrastructure.PostgreSQL`: 96.6% line coverage).
