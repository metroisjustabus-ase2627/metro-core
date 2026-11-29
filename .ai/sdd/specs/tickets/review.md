# Specification Review — `tickets` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Retroactive price/journey edits on `TicketType`:** Updating a `TicketType` could silently alter remaining journeys or conditions on already-issued tickets if tickets only joined `TicketType`. | AI | **Accept** | Added `TKT-D1` snapshot fields (`TypeNameSnapshot`, `RemainingJourneys`, `ExpiresAt`) on `Ticket` at purchase time (`FR-TKT-01`). |
| **F2 — Race condition in `AcquireTicketHandler`:** A check-then-insert pattern without catching SQLSTATE `23505` still returns `500` on parallel double-clicks (`FR-TKT-04`). | Human + AI | **Accept** | Designed unique index `(OwnerUserId, IdempotencyKey)` + catch `23505` fallback in `design.md` (`ADR-002`). |
| **F3 — Unresolved `Q-01` (validity start time):** Time-based passes vs journey-based tickets differ on whether `ExpiresAt` begins at purchase or first validation. | AI | **Defer (bounded)** | Modeled nullable `ActivatedAt` and `ExpiresAt` on `Ticket` so `Q-01` confirmation sets the exact calculation without schema redesign. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-04`, `SRC-08`, `TKT-D1` | `FR-TKT-01`, `FR-TKT-02` | `TicketType`, `WithdrawTicketTypeCommand`, `TicketTypesController` | `TKT-T02..05` | Withdrawn type disappears from sale list; existing tickets keep snapshot (`TKT-S1`) |
| `SRC-04`, `D-01` | `FR-TKT-03` | `AcquireTicketCommand`, `AcquireTicketHandler`, `TicketsController.Acquire` | `TKT-T04`, `TKT-T05` | Simulated payment succeeds and issues 1 `Active` ticket linked to JWT user |
| `SRC-10`, `ADR-002`, `TKT-D2` | `FR-TKT-04` | Unique index `(OwnerUserId, IdempotencyKey)` + `23505` catch | `TKT-T01`, `TKT-T03`, `TKT-T04` | 3 identical acquisition calls return the same ticket ID and create 1 row (`TKT-S2`) |
| `SRC-04`, `SRC-07` | `FR-TKT-05`, `FR-ACC-03` | `ListMyTicketsQuery`, `GetMyTicketByIdQuery` scoped by JWT user | `TKT-T04`, `TKT-T05` | Passenger sees own wallet; another passenger's ticket returns `403`/`404` (`TKT-S3`) |
| `SRC-05` | `FR-TKT-06` | `Ticket.ResolveState(DateTime)` | `TKT-T01`, `TKT-T02` | Transitions to `Exhausted` at 0 journeys and `Expired` past `ExpiresAt` (`TKT-S4`) |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`FR-TKT-04`** (idempotent ticket acquisition) — 3 acceptance scenarios without inventing business rules:

1. **Sequential retry returns identical ticket:** Sending two `POST /api/v1/tickets/acquire` calls with the same `Idempotency-Key` creates 1 row and returns the same `TicketId`.
2. **Distinct keys issue separate tickets:** Sending two calls with different `Idempotency-Key` values (`k1`, `k2`) creates 2 distinct tickets.
3. **Cross-user key isolation:** Passenger A and Passenger B using the same `Idempotency-Key` string `"key-1"` each receive their own ticket because uniqueness is scoped by `(OwnerUserId, IdempotencyKey)`.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md`.
- **Human review:** Confirmed `Idempotency-Key` scoping per user, snapshot invariance on `TicketType` withdrawal, and explicit tracking of `Q-01`.
