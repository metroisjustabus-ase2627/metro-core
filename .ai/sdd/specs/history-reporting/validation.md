# Validation — `history-reporting`

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Status:** Schedule versioning (`HIS-D1`), Dapper `HistoryQueryRepository`, `HistoryController` (`Metro.Api`), `NotificationHistoryController` (`Metro.Notifications`, `HIS-D2`), and unit tests implemented and passing; container redeploy persistence test (`HIS-T06`) pending Docker/VM execution.

## Scope and traceability

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-HIS-03` (`HIS-S3`) | `HIS-T02` | `Schedule.cs`, `NetworkCommandHandlers.cs`, `NetworkQueryRepository.cs` | `Schedule_ClosesEffectiveRangeForVersioning`, `UpsertScheduleHandler_VersionsPreviousSchedule_AndWritesNetworkChangedOutboxEvent` | **Pass** (unit) |
| `FR-HIS-01`, `FR-HIS-02`, `NFR-SEC-02` (`HIS-S1`, `HIS-S2`, `HIS-S5`, `HIS-S6`) | `HIS-T01`, `HIS-T03..05` | `HistoryReporting.cs`, `HistoryQueryRepository.cs`, `HistoryController.cs`, `NotificationHistoryController.cs` | `HistoryValidators_EnforceRangeAndPaginationGuardrails_PerHisD3`, `TransitFlowIntegrationTests` | **Pass (unit) / Compiled (integration)** |
| `NFR-DATA-01` (`HIS-S4`) | `HIS-T06` | `docker-compose.yml`, `docker-compose.prod.yml` (named volumes) | Redeploy persistence test | **Pending (Docker/VM)** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (.NET 10 SDK).

- Build: `dotnet build Metro.sln -c Release` -> `0 Warning(s), 0 Error(s)`.
- Unit tests: `Metro.Domain.Tests` (42/42 passed), `Metro.Application.Tests` (65/65 passed).

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity agent implemented schedule effective-date versioning, Dapper aggregation queries, `HIS-D3` validators, and staff history endpoints across both `Metro.Api` and `Metro.Notifications`.
- Human review and significant decision(s): Preserved fault isolation by hosting sent-notification history exclusively in `Metro.Notifications` (`HIS-D2`).

## Limitations and reflection

- Container redeploy persistence verification (`HIS-T06`) and live PostgreSQL report queries run in CI / DEI VM environments.
