# Validation — `history-reporting`

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Status:** Schedule versioning (`HIS-D1`), Dapper `HistoryQueryRepository`, `HistoryController` (`Metro.Api`), `NotificationHistoryController` (`Metro.Notifications`, `HIS-D2`), unit tests, and PostgreSQL HTTP integration tests across both `Metro.Api` and `Metro.Notifications` passing in CI Run #55; container redeploy persistence (`HIS-T06` / `NFR-DATA-01`) partly verified live on Prod release `c142619` (2026-12-10).

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-HIS-03` (`HIS-S3`) | `HIS-T02` | `Schedule.cs`, `NetworkCommandHandlers.cs`, `NetworkQueryRepository.cs` | `Schedule_ClosesEffectiveRangeForVersioning`, `UpsertScheduleHandler_VersionsPreviousSchedule_AndWritesNetworkChangedOutboxEvent`, `NetworkIntegrationTests.NET_HIS_DIS_ScheduleVersioning_StopTimetable_DiversionClose_AndLineDeactivation_WorkEndToEnd` | **Pass** (CI Run #46) |
| `FR-HIS-01`, `FR-HIS-02`, `NFR-SEC-02` (`HIS-S1`, `HIS-S2`, `HIS-S5`, `HIS-S6`) | `HIS-T01`, `HIS-T03..05` | `HistoryReporting.cs`, `HistoryQueryRepository.cs`, `HistoryController.cs`, `NotificationHistoryController.cs` | `HistoryValidators_EnforceRangeAndPaginationGuardrails_PerHisD3`, `TransitFlowIntegrationTests`, `NetworkIntegrationTests`, `TicketValidationAndHistoryIntegrationTests`, `StaffEndpointAuthorizationMatrixTests`, `NotificationsApiIntegrationTests` | **Pass** (CI Run #55 across `Metro.Api` and `Metro.Notifications`) |
| `NFR-DATA-01` (`HIS-S4`) | `HIS-T06` | `docker-compose.yml`, `docker-compose.prod.yml` (named volumes) | Redeploy persistence test | **Partly verified (live Prod, 2026-12-10)**: data unchanged across a full release; a `down`/`up` of PostgreSQL itself was not run |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).
- Integration CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed against `postgres:16-alpine`, **182 / 182 total passed**). Verifies `FR-HIS-03` schedule effective-range history, `FR-HIS-01` validation report counts (`acceptedCount`, `rejectedCount`, `rejectedByReason`), `FR-HIS-02` disruption & ticket issuance history, soft-deactivated account retention (`ACC_T11`), and `401`/`403` Staff enforcement across all 3 `/api/v1/staff/history/*` endpoints.

- 2026-12-10 (**CI Run #55**, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48525357702`): `NotificationsApiIntegrationTests` verified `NotificationHistoryController` (`GET /api/v1/staff/history/notifications`: `401` anonymous, `403` Passenger, `400` inverted dates, `200` Staff paged history) against Testcontainers `postgres:16-alpine` (**199 / 199 total solution tests passed**).

- 2026-12-10 **live redeploy check on Prod (`NFR-DATA-01`, `HIS-S4`, Filippo)**: before CDE-Prod run 48587894730: `/health` = `48e339d`, rows in PostgreSQL (`pg_stat_user_tables`, tables with data): `User|1`, `__EFMigrationsHistory|1` (notifications schema), `__EFMigrationsHistory|6` (public). The release recreated `metro-prod-notifications` and started the API in slot green (`c142619`), with PostgreSQL kept running (`--no-recreate`, named volume `metro_prod_pgdata`). After: `/health` = `c1426193cb00407c9ccd4925832c065043eb2dfc`, same rows: `User|1`, `__EFMigrationsHistory|1`, `__EFMigrationsHistory|6`. Limits: Prod has no business records yet (lines list is empty), so only the seeded staff account and the migration history are compared; the PostgreSQL container itself was not recreated (`docker compose down && up` without `-v` is still not run).

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented schedule effective-date versioning, Dapper aggregation queries, `HIS-D3` validators, and staff history endpoints across both `Metro.Api` and `Metro.Notifications`.
- Human review and significant decision(s): Preserved fault isolation by hosting sent-notification history exclusively in `Metro.Notifications` (`HIS-D2`).

## Limitations and reflection

- Both `Metro.Api` (`HistoryController`) and `Metro.Notifications` (`NotificationHistoryController`) history endpoints plus schedule versioning (`FR-HIS-03`) are verified over HTTP + PostgreSQL in CI Run #55. `HIS-T06` (`NFR-DATA-01`) was partly verified live during Prod release `c142619` (seeded `User` row and migration history unchanged across redeploy), with full PostgreSQL container `down`/`up` recreate remaining a manual VM check.
