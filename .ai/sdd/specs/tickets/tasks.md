# Implementation and Validation Tasks — `tickets` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Traces to:** `FR-TKT-01..06`, `FR-ACC-03`, `NFR-SEC-02`, `ADR-002`

| Task ID | Description | Requirement(s) | Area / Files | Depends On | Verifiable Completion Condition | Status |
| --- | --- | --- | --- | --- | --- | :---: |
| `TKT-T01` | Write failing unit/integration tests for `Ticket.ResolveState`, type withdrawal (`TKT-S1`), idempotent retry (`TKT-S2`), and ownership (`TKT-S3`) (PL7 Red) | `FR-TKT-01..06`, `FR-ACC-03` | `tests/Metro.Domain.Tests/Tickets/`, `tests/Metro.Application.Tests/Tickets/` | — | Tests execute and fail against missing `Tickets` implementation; recorded in `validation.md` | Pending |
| `TKT-T02` | Implement `TicketType`, `Ticket`, `TicketState`, and repository interfaces in `Metro.Domain` | `FR-TKT-01`, `FR-TKT-05`, `FR-TKT-06` | `Metro.Domain/Tickets/` | `TKT-T01` | Domain state transition unit tests pass (`TKT-S4`) | Pending |
| `TKT-T03` | Add EF Core maps (`IX_Ticket_Owner_IdempotencyKey`), Dapper `TicketQueryRepository`, and PostgreSQL migration | `FR-TKT-04`, `FR-TKT-05` | `Metro.Infrastructure.PostgreSQL/`, `Dapper/` | `TKT-T02` | Migration applies cleanly on PostgreSQL 16 | Pending |
| `TKT-T04` | Implement Commands, Validators, and Handlers including `23505` idempotency fallback in `AcquireTicketHandler` | `FR-TKT-01..05` | `Metro.Application/Tickets/` | `TKT-T02` | Unit tests verify single ticket created on 3 identical requests (`TKT-S2`) | Pending |
| `TKT-T05` | Expose `TicketTypesController` (`[Authorize("Staff")]` writes) and `TicketsController` (`[Authorize("Passenger")]` acquire/wallet) | `FR-TKT-01..05`, `FR-ACC-03`, `NFR-SEC-02` | `Metro.Api/Controllers/` | `TKT-T03`, `TKT-T04` | Integration tests pass `TKT-S1..S4` and confirm `403` for cross-passenger access and Staff-only routes | Pending |
