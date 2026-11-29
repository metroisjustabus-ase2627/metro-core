# Implementation and Validation Tasks — `ticket-validation-occupancy` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Traces to:** `FR-VAL-01..04`, `FR-OCC-01..03`, `ADR-002`, `NFR-SEC-02`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `VAL-T01` | Write failing unit tests for all 4 `FR-VAL-01` conditions, all 5 `FR-VAL-03` reason codes, `OccupancyLevelCalculator` (`D-05`), and duplicate validation (`VAL-S1..S4`) (PL7 Red) | `FR-VAL-01..04`, `FR-OCC-01..03` | `tests/Metro.Domain.Tests/`, `tests/Metro.Application.Tests/` | — | Initial test execution fails against missing implementation; recorded in `validation.md` | Pending |
| `VAL-T02` | Implement `ValidationRecord`, `ValidationAttemptLog`, `TripOccupancy`, and `OccupancyLevelCalculator` in `Metro.Domain` | `FR-VAL-01..04`, `FR-OCC-01..03` | `Metro.Domain/Validations/`, `Occupancy/` | `VAL-T01` | Domain tests pass for boundary percentages (`49%`, `50%`, `79%`, `80%`, `99%`, `100%`) | Pending |
| `VAL-T03` | Add EF Core maps (`UX_Validation_Ticket_Trip_Date`), atomic `TripOccupancy` upsert, Dapper queries, and migration | `FR-VAL-04`, `FR-OCC-01` | `Metro.Infrastructure.PostgreSQL/`, `Dapper/` | `VAL-T02`, `tickets`, `network-maintenance` | Migration applies cleanly on PostgreSQL 16 | Pending |
| `VAL-T04` | Implement `ValidateTicketHandler` (atomic transaction + `23505` rollback/idempotency fallback) and `GetTripOccupancyForStaffHandler` | `FR-VAL-01..04`, `FR-OCC-01..02` | `Metro.Application/Validations/`, `Occupancy/` | `VAL-T02`, `disruptions` | Unit & concurrency integration tests verify 3 identical submissions give 1 validation and occupancy 1 (`VAL-S2`) | Pending |
| `VAL-T05` | Expose `ValidationsController`, `OccupancyController`, and attach `OccupancyLevel` to `network-consultation` response | `FR-VAL-01..03`, `FR-OCC-02..03`, `NFR-SEC-02` | `Metro.Api/Controllers/`, `Metro.Application/Network/` | `VAL-T03`, `VAL-T04` | Integration tests pass `VAL-S1..S4` including parallel concurrency test | Pending |
