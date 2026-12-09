# Validation — `history-reporting`

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Status:** Schedule versioning (`HIS-D1`), Dapper `HistoryQueryRepository`, `HistoryController` (`Metro.Api`), `NotificationHistoryController` (`Metro.Notifications`, `HIS-D2`), unit tests, and PostgreSQL integration tests implemented and passing in CI Run #46; container redeploy persistence test (`HIS-T06`) pending Docker/VM execution.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-HIS-03` (`HIS-S3`) | `HIS-T02` | `Schedule.cs`, `NetworkCommandHandlers.cs`, `NetworkQueryRepository.cs` | `Schedule_ClosesEffectiveRangeForVersioning`, `UpsertScheduleHandler_VersionsPreviousSchedule_AndWritesNetworkChangedOutboxEvent`, `NetworkIntegrationTests.NET_HIS_DIS_ScheduleVersioning_StopTimetable_DiversionClose_AndLineDeactivation_WorkEndToEnd` | **Pass** (CI Run #46) |
| `FR-HIS-01`, `FR-HIS-02`, `NFR-SEC-02` (`HIS-S1`, `HIS-S2`, `HIS-S5`, `HIS-S6`) | `HIS-T01`, `HIS-T03..05` | `HistoryReporting.cs`, `HistoryQueryRepository.cs`, `HistoryController.cs`, `NotificationHistoryController.cs` | `HistoryValidators_EnforceRangeAndPaginationGuardrails_PerHisD3`, `TransitFlowIntegrationTests`, `NetworkIntegrationTests`, `TicketValidationAndHistoryIntegrationTests`, `StaffEndpointAuthorizationMatrixTests` | **Pass** (CI Run #46 for `Metro.Api`; `NotificationHistoryController` pending Notifications HTTP integration test) |
| `NFR-DATA-01` (`HIS-S4`) | `HIS-T06` | `docker-compose.yml`, `docker-compose.prod.yml` (named volumes) | Redeploy persistence test | **Pending (Docker/VM)** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).
- Integration CI (2026-12-09, CI Run #46, `https://github.com/metroisjustabus-ase2627/metro-core/actions/runs/48263883839`): `Metro.Integration.Tests` (71/71 passed against `postgres:16-alpine`, **182 / 182 total passed**). Verifies `FR-HIS-03` schedule effective-range history, `FR-HIS-01` validation report counts (`acceptedCount`, `rejectedCount`, `rejectedByReason`), `FR-HIS-02` disruption & ticket issuance history, soft-deactivated account retention (`ACC_T11`), and `401`/`403` Staff enforcement across all 3 `/api/v1/staff/history/*` endpoints.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented schedule effective-date versioning, Dapper aggregation queries, `HIS-D3` validators, and staff history endpoints across both `Metro.Api` and `Metro.Notifications`.
- Human review and significant decision(s): Preserved fault isolation by hosting sent-notification history exclusively in `Metro.Notifications` (`HIS-D2`).

## Limitations and reflection

- `Metro.Api` history endpoints and schedule versioning pass in CI Run #46; `NotificationHistoryController` HTTP integration test and named-volume container redeploy persistence test (`HIS-T06`) remain outside this CI test suite.
