# Implementation and Validation Tasks — `disruptions` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Traces to:** `FR-DIS-01`, `FR-DIS-02`, `FR-DIS-03`, `FR-NET-04`, `FR-OPS-04`, `NFR-SEC-02`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `DIS-T01` | Write failing unit tests for `Disruption` invariants, `DelayMinutes` rules, and `DisruptionOverlayService` (`DIS-S2`, `DIS-S3`) (PL7 Red baseline) | `FR-DIS-01..03`, `FR-NET-04` | `tests/Metro.Domain.Tests/Disruptions/`, `tests/Metro.Application.Tests/Disruptions/` | — | Initial test execution fails against missing implementation; recorded in `validation.md` | Pending |
| `DIS-T02` | Implement `Disruption`, `OutboxMessage` (shared), `DisruptionOverlayService`, and repository interfaces | `FR-DIS-01..03`, `FR-NET-04`, `FR-OPS-04` | `Metro.Domain/Disruptions/`, `Metro.Domain/Messaging/` | `DIS-T01` | Domain unit tests pass | Pending |
| `DIS-T03` | Add EF Core `DisruptionMap`, `OutboxMessageMap`, repositories, Dapper `DisruptionQueryRepository`, and migration | `FR-DIS-01`, `FR-DIS-02`, `FR-NET-04` | `Metro.Infrastructure.PostgreSQL/`, `Metro.Infrastructure.PostgreSQL.Dapper/` | `DIS-T02` | Migration applies cleanly on PostgreSQL 16 | Pending |
| `DIS-T04` | Implement Commands, Validators (`StartsAt < EndsAt`, scope target check, `DelayMinutes > 0`), and atomic Handler+Outbox writes | `FR-DIS-01..03`, `FR-OPS-04` | `Metro.Application/Disruptions/` | `DIS-T02` | Handler tests assert both `Disruption` and `OutboxMessage` persist in one UoW transaction (`DIS-S1`, `DIS-S4`) | Pending |
| `DIS-T05` | Wire `DisruptionOverlayService` into `network-consultation` handlers and `IsTripCancelled` query for `ticket-validation-occupancy` | `FR-NET-04` | `Metro.Application/Network/` | `DIS-T03`, `network-consultation` | Consultation integration tests verify delayed times and cancelled trips (`DIS-S2`, `DIS-S3`) | Pending |
| `DIS-T06` | Expose `DisruptionsController` (`GET /active` anonymous; `POST`/`PUT`/`close` `[Authorize("Staff")]`) and emit `NetworkChanged` in `network-maintenance` | `FR-DIS-01`, `FR-OPS-04`, `NFR-SEC-02` | `Metro.Api/Controllers/` | `DIS-T04`, `DIS-T05` | Integration tests confirm `403` for Passenger and end-to-end `DIS-S1..S4` | Pending |
