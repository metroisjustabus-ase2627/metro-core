# Implementation and Validation Tasks — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Traces to:** `FR-OPS-01`, `FR-OPS-02`, `FR-OPS-03`, `FR-OCC-04`, `NFR-SEC-02`

| Task ID | Description | Requirement(s) / Scenario(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `OPS-T01` | Write failing unit tests for Line/Schedule domain invariants (`<2` distinct stops, non-increasing stop times, capacity override precedence) before domain code (TDD Red baseline) | `FR-OPS-01..03`, `FR-OCC-04`, `OPS-S1..S4` | `tests/Metro.Domain.Tests/Network/` | Team sign-off on specification | Initial test run fails against missing `Network` entities; baseline recorded in `validation.md` | Pending |
| `OPS-T02` | (Unblocked 2026-12-03: `NC-D2` (`ServiceDayType` holiday alignment with `A-01`) accepted.) Implement `Stop`, `Line`, `LineStop`, `Schedule`, `ScheduledTripTemplate`, `TripStopTime` entities and repository interfaces | `FR-OPS-01`, `FR-OPS-02`, `FR-OCC-04`, `OPS-S4` | `Metro.Domain/Network/` | `OPS-T01`, team confirmation of `NC-D2` | Domain unit tests pass for line invariants, stop ordering, and capacity precedence | Pending |
| `OPS-T03` | Add EF Core mappings, PostgreSQL `CHECK` constraints (`DefaultCapacity > 0`, `CapacityOverride > 0`), unique code indexes, repositories, and migration | `FR-OPS-01`, `FR-OCC-04` | `Metro.Infrastructure.PostgreSQL/` | `OPS-T02` | Migration applies cleanly on PostgreSQL 16 | Pending |
| `OPS-T04` | (Unblocked 2026-12-03: `OPS-A1` (mandatory vs default `DefaultCapacity`) accepted.) Implement Commands, FluentValidation validators (`FR-OPS-03`), and Handlers with `IUnityOfWork` in `Metro.Application` | `FR-OPS-01..03`, `FR-OCC-04`, `OPS-S1..S4` | `Metro.Application/Network/` | `OPS-T02`, team confirmation of `OPS-A1` | Handler & validator unit tests pass (`OPS-S1..S4`) | Pending |
| `OPS-T05` | Add `[Authorize("Staff")]` endpoints on `StopsController`, `LinesController`, `SchedulesController` and verify OpenAPI + `401`/`403` integration tests (`OPS-S5`) | `FR-OPS-01`, `FR-OPS-02`, `NFR-SEC-02`, `OPS-S5` | `Metro.Api/Controllers/`, `tests/Metro.Integration.Tests/` | `OPS-T03`, `OPS-T04` | Integration tests confirm `201`/`200`/`400` for Staff, `403` for Passenger, and `401` for anonymous | Pending |
