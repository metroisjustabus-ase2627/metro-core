# Feature Specification — `tickets` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-TKT-01..06`, `FR-ACC-03`, `NFR-SEC-02`; decision `D-01`, open question `Q-01`)
- **Related ADRs:** `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`, `docs/adr/ADR-003-canonical-roles-and-authorization.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Operational staff (`Staff`) manage ticket types on sale; authenticated passengers (`Passenger`) view available ticket types, acquire tickets via simulated payment with idempotent retry safety, and consult their own tickets and states.

- **In scope:** TicketType CRUD & withdrawal (`FR-TKT-01`), listing active ticket types (`FR-TKT-02`), simulated acquisition with `Idempotency-Key` (`FR-TKT-03`, `FR-TKT-04`), passenger ticket wallet & ownership boundary (`FR-TKT-05`, `FR-ACC-03`), and ticket state transitions `Active` / `Exhausted` / `Expired` (`FR-TKT-06`).
- **Out of scope:** Real payment gateways, refunds, ticket transfers, zone/distance pricing (`docs/spec/requirements.md` §7), and ticket validation on trips (`ticket-validation-occupancy`).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-TKT-01` | While authenticated as `Staff`, the system shall let staff create, edit, and withdraw ticket types, each specifying `Name`, `Price > 0`, `ValidityDuration`, `ConditionsOfUse`, and `PermittedJourneys` (`> 0` or `null` for unlimited). Withdrawing sets `IsOnSale = false` without affecting already issued tickets. | SRC-04, SRC-08 | S | Must |
| `FR-TKT-02` | While authenticated (`Passenger` or `Staff`), the system shall list all ticket types currently on sale (`IsOnSale = true`) with their attributes. | SRC-04 | D | Must |
| `FR-TKT-03` | When an authenticated `Passenger` acquires an active ticket type with a simulated payment (`D-01`), the system shall issue one `Active` ticket linked to the caller's `UserId` and snapshot the ticket type's rules onto the ticket. | SRC-04 | S + T (D-01) | Must |
| `FR-TKT-04` | If the same passenger submits multiple acquisition requests with the same `Idempotency-Key` (`RequestId`), then the system shall issue at most one ticket and return that same ticket (`200 OK` / `201 Created`) on every repeat (`ADR-002`). | SRC-10 | S | Must |
| `FR-TKT-05` | While authenticated as `Passenger`, the system shall let the caller consult their own tickets showing ticket type, current state (`Active`, `Exhausted`, `Expired`), remaining journeys (or unlimited), and `ExpiresAt`. | SRC-04 | S | Must |
| `FR-TKT-06` | The system shall keep every ticket in exactly one state: `Exhausted` when limited `RemainingJourneys == 0`, `Expired` when `Now > ExpiresAt`, otherwise `Active`. | SRC-05 | D | Must |
| `FR-ACC-03` | While authenticated as `Passenger`, requesting another passenger's ticket by ID shall return `403 Forbidden` or `404 Not Found`. | SRC-04, SRC-07 | D | Must |
| `NFR-SEC-02` | Creating, editing, or withdrawing ticket types shall require `Staff` (`403` for `Passenger`, `401` for anonymous). | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: TKT-S1 — Staff withdraws a ticket type without affecting existing tickets (FR-TKT-01, FR-TKT-02)
  Given a ticket type TT1 currently on sale and an issued Active ticket T1 of type TT1
  When Staff calls POST /api/v1/ticket-types/{TT1}/withdraw
  Then GET /api/v1/ticket-types?onSale=true excludes TT1
  And passenger acquisition of TT1 returns 400 Bad Request / 409 Conflict
  And ticket T1 remains Active with its snapshotted validity and journeys

Scenario: TKT-S2 — Retried acquisition with same Idempotency-Key creates only one ticket (FR-TKT-03, FR-TKT-04)
  Given an authenticated Passenger P1 and active ticket type TT1
  When P1 sends POST /api/v1/tickets/acquire three times with Idempotency-Key "req-abc-123"
  Then exactly 1 ticket row is created in PostgreSQL
  And all 3 responses return the exact same ticket ID

Scenario: TKT-S3 — Passenger cannot view another passenger's ticket (FR-TKT-05, FR-ACC-03)
  Given Passenger P1 owns ticket T1 and Passenger P2 is authenticated
  When P2 requests GET /api/v1/tickets/{T1}
  Then the response is 403 Forbidden (or 404 Not Found)

Scenario: TKT-S4 — Ticket state transitions accurately to Exhausted or Expired (FR-TKT-06)
  Given an Active 1-journey ticket T1
  When its last journey is consumed
  Then T1 state becomes "Exhausted" with RemainingJourneys = 0
  Given an Active unlimited ticket T2 whose ExpiresAt is yesterday
  When T2 is consulted or evaluated at current time
  Then T2 effective state is "Expired"
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `Q-01` | Open Question | Does a ticket's validity period start at acquisition or at first validation? | `docs/spec/requirements.md` §8.3 proposes: at first validation for time-based unlimited passes (`ExpiresAt` computed on first use, or `ActivatedAt`), and at acquisition for journey-based tickets. | Open (proposed answer in v2 §8.3) |
| `TKT-D1` | Decision | `Ticket` snapshots `PermittedJourneys`, `ValidityDuration`, and `TypeName` at purchase time. | Editing or withdrawing a `TicketType` (`FR-TKT-01`) must never retroactively alter tickets already issued to passengers. | Proposed |
| `TKT-D2` | Decision | Unique composite constraint on `(BuyerUserId, IdempotencyKey)` enforces `FR-TKT-04` atomically in PostgreSQL (`ADR-002`). | Prevents race conditions when two concurrent clicks arrive simultaneously. | Accepted (`ADR-002`) |
