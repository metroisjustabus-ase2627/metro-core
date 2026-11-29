# Implementation and Validation Tasks — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Traces to:** `FR-OPS-01`, `FR-OPS-02`, `FR-OPS-03`, `FR-OCC-04`, `NFR-SEC-02`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `OPS-T01` | Write failing unit tests for Line/Schedule domain invariants (`<2` stops, non-increasing times, capacity override precedence) before domain code (PL7 Red) | `FR-OPS-01..03`, `FR-OCC-04` | `tests/Metro.Domain.Tests/Network/` | — | Initial test run fails due to missing entities; baseline recorded in `validation.md` | Pending |
| `OPS-T02` | Implement `Stop`, `Line`, `LineStop`, `Schedule`, `ScheduledTripTemplate`, `TripStopTime` entities and repository interfaces | `FR-OPS-01`, `FR-OPS-02`, `FR-OCC-04` | `Metro.Domain/Network/` | `OPS-T01` | Domain unit tests pass | Pending |
| `OPS-T03` | Add EF Core mappings, PostgreSQL `CHECK` constraints (`Capacity > 0`), repositories, and migration | `FR-OPS-01`, `FR-OCC-04` | `Metro.Infrastructure.PostgreSQL/` | `OPS-T02` | Migration applies cleanly on PostgreSQL 16 | Pending |
| `OPS-T04` | Implement Commands, FluentValidation validators (`FR-OPS-03`), and Handlers with `IUnityOfWork` in `Metro.Application` | `FR-OPS-01..03`, `FR-OCC-04` | `Metro.Application/Network/` | `OPS-T02` | Handler & validator unit tests pass (`OPS-S1..S4`) | Pending |
| `OPS-T05` | Add `[Authorize("Staff")]` endpoints on `StopsController`, `LinesController`, `SchedulesController` | `FR-OPS-01`, `FR-OPS-02`, `NFR-SEC-02` | `Metro.Api/Controllers/` | `OPS-T03`, `OPS-T04` | Integration tests confirm `201/200/400` for Staff and `403` for Passenger (`OPS-S5`) | Pending |
