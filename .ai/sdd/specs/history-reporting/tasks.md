# Implementation and Validation Tasks — `history-reporting` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Traces to:** `FR-HIS-01`, `FR-HIS-02`, `FR-HIS-03`, `NFR-DATA-01`, `NFR-SEC-02`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `HIS-T01` | Write failing unit/integration tests for period validation filters (`HIS-S1`), closed disruptions (`HIS-S2`), and schedule versioning (`HIS-S3`) (PL7 Red) | `FR-HIS-01..03` | `tests/Metro.Application.Tests/`, `tests/Metro.Integration.Tests/` | — | Initial test execution fails against missing `History` module; recorded in `validation.md` | Pending |
| `HIS-T02` | Add `EffectiveFrom`/`EffectiveTo` versioning to `Schedule` + EF migration + update `NetworkQueryRepository` date lookup | `FR-HIS-03` | `Metro.Domain/Network/`, `Metro.Infrastructure.PostgreSQL/` | `HIS-T01`, `network-maintenance` | Updating schedule today leaves yesterday's trip query unchanged (`HIS-S3`) | Pending |
| `HIS-T03` | Implement Dapper `HistoryQueryRepository` and Application queries/validators (`GetValidationReportQuery`, `GetDisruptionHistoryQuery`, `GetTicketIssuanceHistoryQuery`) | `FR-HIS-01`, `FR-HIS-02` | `Metro.Application/History/`, `Metro.Infrastructure.PostgreSQL.Dapper/` | `HIS-T01`, `disruptions`, `ticket-validation-occupancy` | Aggregated accepted/rejected counts match persisted test data (`HIS-S1`, `HIS-S2`) | Pending |
| `HIS-T04` | Expose `[Authorize("Staff")]` `HistoryController` in `Metro.Api` and notification history endpoint in `Metro.Notifications` | `FR-HIS-01`, `FR-HIS-02`, `NFR-SEC-02` | `Metro.Api/Controllers/`, `Metro.Notifications/` | `HIS-T03` | Passenger JWT returns `403`; Staff returns `200` with accurate period data | Pending |
| `HIS-T05` | Execute automated redeploy persistence test verifying records remain identical across `docker compose down && docker compose up -d` | `NFR-DATA-01` | `tests/Metro.Integration.Tests/` or CI system job | `HIS-T04` | Redeploy test confirms identical pre/post-restart row counts (`HIS-S4`) | Pending |
