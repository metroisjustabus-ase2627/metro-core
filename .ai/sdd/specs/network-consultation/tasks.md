# Implementation and Validation Tasks — `network-consultation` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Traces to:** `FR-NET-01`, `FR-NET-02`, `FR-NET-03`, `D-04`, `NFR-AV-01`, `CON-ARC-04`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `NET-T01` | Write failing acceptance/unit tests for `ServiceDayResolver`, `GetLineTripsByDateValidator`, and handler `404`/`200` scenarios (`NET-S1..S5`) before production code (PL7 Red baseline) | `FR-NET-01..03`, `CON-PRC-03` | `tests/Metro.Domain.Tests/`, `tests/Metro.Application.Tests/` | — | Tests execute and fail against missing implementation; baseline recorded in `validation.md` | Pending |
| `NET-T02` | Implement `ServiceDayType` and `ServiceDayResolver` (Monday–Friday = `Weekday`, Saturday = `Saturday`, Sunday = `Sunday`) | `FR-NET-02.2`, `A-01`, `NC-D2` | `Metro.Domain/Network/` | `NET-T01` | Domain unit tests pass for all 7 days of the week | Pending |
| `NET-T03` | Add queries, FluentValidation validators (date format + non-empty IDs), handlers, and ViewModels in Application | `FR-NET-01..03` | `Metro.Application/Network/` | `NET-T02`, `network-maintenance` entities | Handler and validator unit tests pass (`NET-S1..S5` logic) | Pending |
| `NET-T04` | Implement Dapper `NetworkQueryRepository` filtering active lines/stops and ordering stops/trips per `FR-NET-01`, `FR-NET-02` | `FR-NET-01`, `FR-NET-02`, `FR-NET-03` | `Metro.Infrastructure.PostgreSQL.Dapper/Network/` | `NET-T03` | Integration tests against Testcontainers PostgreSQL pass `NET-S1..S5` | Pending |
| `NET-T05` | Expose `[AllowAnonymous]` REST endpoints in `LinesController`, `StopsController`, `TripsController` and verify OpenAPI schema | `FR-NET-01..03`, `D-04`, `CON-ARC-04` | `Metro.Api/Controllers/` | `NET-T04` | Anonymous HTTP calls return `200`/`400`/`404` as specified; Swagger generates valid contract | Pending |
| `NET-T06` | Add fault-isolation integration check verifying consultation remains `200 OK` while RabbitMQ and `Metro.Notifications` are stopped | `NFR-AV-01` | `tests/Metro.Integration.Tests/` | `NET-T05` | System test passes with broker/notifications containers stopped | Pending |
