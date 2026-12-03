# Validation — `tickets`

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Status:** Specification drafted & AI-reviewed (team sign-off 2026-12-03; see `.ai/sdd/decision-log.md`); **implementation and executable tests not yet started (TDD baseline)**.

## Scope and traceability

Selected complete scenario(s) for implementation: `TKT-S1` through `TKT-S5` (minimum first target: `TKT-S2` — idempotent ticket acquisition with duplicate retries).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-TKT-01`, `FR-TKT-02` (`TKT-S1`) | `TKT-T01..05` | Not implemented yet (`Metro.Application/Tickets/`, `TicketTypesController`) | `TKT_S1_WithdrawType_PreservesExistingTicketsAndReturns409OnBuy` (planned) | **Not run** |
| `FR-TKT-03`, `FR-TKT-04` (`TKT-S2`) | `TKT-T01`, `TKT-T03`, `TKT-T04`, `TKT-T05` | Not implemented yet (`AcquireTicketHandler`) | `TKT_S2_RetriedAcquisition_ReturnsSameTicketId` (planned) | **Not run** |
| `FR-TKT-05`, `FR-ACC-03` (`TKT-S3`) | `TKT-T01`, `TKT-T05` | Not implemented yet (`TicketsController`) | `TKT_S3_OtherPassengerTicket_Returns403` (planned) | **Not run** |
| `FR-TKT-06` (`TKT-S4`, `Q-01`) | `TKT-T01`, `TKT-T02`, `TKT-T06` | Not implemented yet (`Ticket.ResolveState`) | `TKT_S4_ZeroJourneysOrPastExpiry_TransitionsState` (planned) | **Not run** |
| `NFR-SEC-02` (`TKT-S5`) | `TKT-T05` | Not implemented yet (`TicketTypesController`) | `TKT_S5_PassengerMutatingTicketTypes_Returns403` (planned) | **Not run** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK, Testcontainers PostgreSQL 16).

- Initial command: *Not run — team sign-off done 2026-12-03; awaiting creation of `TKT-T01` failing baseline tests.*
  Result: No `Tickets` module exists in `src/` yet; no tests executed.
- Final command(s): *Not run.*
  Result: Pending TDD implementation and test execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) aligned `validation.md` to the standard validation evidence structure and surfaced `Q-01` blocker (`TKT-T06`).
- Human review and significant decision(s): Pending human team sign-off on `TKT-D1`, `TKT-D3`, `TKT-D4`, and `Q-01`.
- Artifact refinements, if any: Eliminated ambiguous HTTP codes (`201`/`200`, `409`, `403`), added `ValidFromUtc` and `ValidityDurationMinutes`, unified `OwnerUserId`, and added `TKT-S5`.

## Limitations and reflection

- Feature is at the pre-implementation validation-baseline stage; core acquisition/idempotency tasks can proceed after team specification sign-off while `TKT-T06` was blocked until the 2026-12-03 sign-off by `Q-01`.
