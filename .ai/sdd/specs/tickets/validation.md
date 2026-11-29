# Validation — `tickets` (`metro-core`, PL7 Working Baseline)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Status:** Specification reviewed (PL6); **implementation and executable tests pending (PL7 Parts 2–4)**.

## Scope and Traceability

Target acceptance scenarios for PL7 implementation: `TKT-S1` through `TKT-S4`.

| Requirement / Scenario | Task | Code Location | Test Identifier | Final Result |
| --- | --- | --- | --- | :---: |
| `FR-TKT-01`, `FR-TKT-02` (`TKT-S1`) | `TKT-T01..05` | Pending (`Metro.Application/Tickets/`, `TicketTypesController`) | `TKT_S1_WithdrawType_PreservesExistingTickets` (planned) | **Not run (pending implementation)** |
| `FR-TKT-03`, `FR-TKT-04` (`TKT-S2`) | `TKT-T01`, `TKT-T03`, `TKT-T04` | Pending (`AcquireTicketHandler`) | `TKT_S2_RetriedAcquisition_ReturnsSameTicketId` (planned) | **Not run (pending implementation)** |
| `FR-TKT-05`, `FR-ACC-03` (`TKT-S3`) | `TKT-T01`, `TKT-T05` | Pending (`TicketsController`) | `TKT_S3_OtherPassengerTicket_Returns403` (planned) | **Not run (pending implementation)** |
| `FR-TKT-06` (`TKT-S4`) | `TKT-T01`, `TKT-T02` | Pending (`Ticket.ResolveState`) | `TKT_S4_ZeroJourneysOrPastExpiry_TransitionsState` (planned) | **Not run (pending implementation)** |

## Execution Evidence

Working directory: `metro-core` repository root (`Metro.sln`, .NET 10 SDK).

- **Initial Red baseline:** *Pending execution in PL7 Part 2 (`TKT-T01`)*.
- **Final Green command:** *Not yet executed*.

## AI Assistance and Human Decisions

- **Tool/model:** Antigravity agent (PL6 SDD specification generation + PL7 baseline setup).
- **Human decision:** Scoped idempotency uniqueness to `(OwnerUserId, IdempotencyKey)` and left `Q-01` explicitly marked open.

## Limitations and Reflection

- Feature awaits TDD implementation starting from `TKT-T01`.
