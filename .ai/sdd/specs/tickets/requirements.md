# Feature Specification — `tickets` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-TKT-01..06`, `FR-ACC-03`, `NFR-SEC-02`; decision `D-01`, open question `Q-01`)
- **Related ADRs:** `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`, `docs/adr/ADR-003-canonical-roles-and-authorization.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Operational staff (`Staff`) manage ticket types on sale; authenticated passengers (`Passenger`) browse ticket types on sale, acquire tickets via simulated payment with idempotent retry safety, and consult only their own tickets and current lifecycle states.

### User Stories
- **US-TKT-01:** As **Operational staff**, I want to create, edit, and withdraw ticket types (with price, validity duration, conditions of use, and permitted journeys or unlimited), so that the fare catalog can evolve without altering already-issued tickets.
- **US-TKT-02:** As a **Passenger**, I want to view ticket types on sale and acquire a ticket with a simulated payment that safely deduplicates retries, so that double-clicks or timeouts never issue duplicate tickets.
- **US-TKT-03:** As a **Passenger**, I want to view my own tickets with their state (`Active`, `Exhausted`, `Expired`), remaining journeys, and expiry timestamp, while preventing other passengers from accessing my tickets.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §4 (tickets) [`SRC-04`]:** types differ in *"price, period of validity, conditions of use, or number of permitted journeys"*; passengers *"acquire tickets and consult the tickets associated with their account"*.
- **Technical Description §5 (validation) [`SRC-05`]:** validity depends on *"type, current state, previous validations, and the time"*.
- **Technical Description §7 (accounts) [`SRC-07`]:** passenger account-scoped data.
- **Technical Description §8 (operational staff) [`SRC-08`]:** staff *"manage ticket information"*.
- **Technical Description §10 (failures) [`SRC-10`]:** no *"same ticket… same validation… same notification multiple times"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Operational staff` (ticket-type lifecycle management), `Passenger` (browse on-sale types, acquire tickets, view own wallet).
- **Inputs:** Ticket type payloads (`Name`, `Price`, `ValidityDurationMinutes`, `ConditionsOfUse`, `PermittedJourneys?`), acquisition requests (`TicketTypeId` + required HTTP header `Idempotency-Key`), JWT Bearer token (`OwnerUserId` extracted from `ClaimTypes.Name`).
- **Outputs:** TicketType DTOs (`200 OK`, `201 Created`), Ticket DTOs (`201 Created` on first acquisition, `200 OK` on idempotent replay or wallet queries), errors (`400`, `401`, `403`, `404`, `409`).
- **External components / interfaces:** `metro-web` (synchronous HTTP/JSON), `PostgreSQL 16` (EF Core writes with unique `(OwnerUserId, IdempotencyKey)` index; Dapper reads), `ticket-validation-occupancy` (consumes `Ticket` entity state and `ValidFromUtc`/`ExpiresAtUtc`).

### Scope and Boundaries
- **In scope:** TicketType CRUD & withdrawal (`FR-TKT-01`), listing on-sale types (`FR-TKT-02`), simulated acquisition with `Idempotency-Key` (`FR-TKT-03`, `FR-TKT-04`), passenger wallet & ownership boundary (`FR-TKT-05`, `FR-ACC-03`), ticket state rules (`FR-TKT-06`), and `Staff` catalog authorization (`NFR-SEC-02`).
- **Out of scope:** Real payment gateways, refunds, ticket transfer between accounts, zone/distance pricing, discounts/concessions (`docs/spec/requirements.md` §7), and on-board validation (`ticket-validation-occupancy`).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-TKT-01` | While authenticated as `Staff`, the system shall let staff create, edit, and withdraw ticket types, each specifying `Name`, `Price > 0`, `ValidityDurationMinutes > 0` (`TKT-D4`), `ConditionsOfUse`, and `PermittedJourneys` (`> 0` or `null` for unlimited). Withdrawing sets `IsOnSale = false` without affecting already issued tickets (`TKT-D1`). | SRC-04, SRC-08 | S | Must |
| `FR-TKT-02` | While authenticated (`Passenger` or `Staff`), the system shall list all ticket types currently on sale (`IsOnSale = true`) with their attributes. | SRC-04 | D | Must |
| `FR-TKT-03` | When an authenticated `Passenger` acquires an on-sale ticket type with a valid `Idempotency-Key` header via simulated payment (`D-01`), the system shall issue one `Active` ticket linked to the caller's `OwnerUserId`, snapshot the ticket type's rules (`TKT-D1`), and return `201 Created`. If the ticket type is withdrawn (`IsOnSale = false`), then the system shall return `409 Conflict`. | SRC-04 | S + T (D-01) | Must |
| `FR-TKT-04` | If the same `OwnerUserId` submits multiple acquisition requests with the same `Idempotency-Key`, then the system shall persist at most one ticket (`201 Created` on first creation) and return that exact same ticket with `200 OK` on every repeat (`ADR-002`, `TKT-D2`). | SRC-10 | S | Must |
| `FR-TKT-05` | While authenticated as `Passenger`, the system shall let the caller consult their own tickets showing `TypeNameSnapshot`, current state (`Active`, `Exhausted`, `Expired`), `RemainingJourneys` (or `null` for unlimited), `ValidFromUtc`, and `ExpiresAtUtc`. | SRC-04 | S | Must |
| `FR-TKT-06` | The system shall keep every ticket in exactly one state: `Exhausted` when `RemainingJourneys != null && RemainingJourneys == 0`, `Expired` when `ExpiresAtUtc != null && utcNow > ExpiresAtUtc`, otherwise `Active`. Unlimited tickets (`RemainingJourneys == null`) never enter `Exhausted`. | SRC-05 | D | Must |
| `FR-ACC-03` | While authenticated as `Passenger`, if the caller requests a ticket owned by another passenger (`GET /api/v1/tickets/{id}`), then the system shall return `403 Forbidden` (`TKT-D3`). | SRC-04, SRC-07 | D + T (TKT-D3) | Must |
| `NFR-SEC-02` | Creating, editing, or withdrawing ticket types shall require the `Staff` role; anonymous calls shall return `401 Unauthorized` and `Passenger` calls shall return `403 Forbidden`. | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: TKT-S1 — Staff withdraws a ticket type without affecting existing tickets (FR-TKT-01, FR-TKT-02, FR-TKT-03)
  Given a ticket type TT1 currently on sale and an issued Active ticket T1 of type TT1
  When Staff calls POST /api/v1/ticket-types/{TT1}/withdraw
  Then GET /api/v1/ticket-types?onSale=true excludes TT1
  And a Passenger attempting POST /api/v1/tickets/acquire for TT1 receives 409 Conflict
  And ticket T1 remains Active with its snapshotted validity and permitted journeys intact

Scenario: TKT-S2 — Retried acquisition with same Idempotency-Key creates only one ticket (FR-TKT-03, FR-TKT-04)
  Given an authenticated Passenger P1 and active ticket type TT1
  When P1 sends POST /api/v1/tickets/acquire three times with header Idempotency-Key "req-abc-123"
  Then the first response is 201 Created and subsequent retries return 200 OK
  And all 3 responses contain the exact same ticket ID
  And exactly 1 ticket row exists in PostgreSQL for (P1, "req-abc-123")

Scenario: TKT-S3 — Passenger cannot view another passenger's ticket (FR-TKT-05, FR-ACC-03, TKT-D3)
  Given Passenger P1 owns ticket T1 and Passenger P2 is authenticated
  When P2 requests GET /api/v1/tickets/{T1}
  Then the response is 403 Forbidden

Scenario: TKT-S4 — Ticket state transitions accurately to Exhausted or Expired (FR-TKT-06)
  Given an Active 1-journey ticket T1
  When its last journey is consumed
  Then T1 state becomes "Exhausted" with RemainingJourneys = 0
  Given an Active unlimited ticket T2 whose ExpiresAtUtc is in the past
  When T2 is consulted or evaluated at current UTC time
  Then T2 effective state is "Expired"

Scenario: TKT-S5 — Passenger and anonymous callers cannot manage ticket types (NFR-SEC-02)
  Given an authenticated Passenger user
  When the Passenger calls POST /api/v1/ticket-types, PUT /api/v1/ticket-types/{id}, or POST /api/v1/ticket-types/{id}/withdraw
  Then every response is 403 Forbidden
  When an unauthenticated caller sends the same requests
  Then every response is 401 Unauthorized
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `TKT-D1` | Decision | `Ticket` snapshots `TypeNameSnapshot`, `PermittedJourneys`, `ValidityDurationMinutes`, and `ConditionsOfUse` at purchase time. | Editing or withdrawing a `TicketType` (`FR-TKT-01`) must never retroactively alter tickets already issued. | Accepted 2026-12-03 (as proposed) |
| `TKT-D2` | Decision | Unique composite index `UX_Ticket_Owner_IdempotencyKey (OwnerUserId, IdempotencyKey)` enforces `FR-TKT-04` atomically in PostgreSQL (`ADR-002`). | Prevents double issuance under concurrent retries while scoping keys per passenger. | Confirmed (`ADR-002`) |
| `TKT-D3` | Decision | Cross-passenger access to `GET /api/v1/tickets/{id}` returns `403 Forbidden` (while non-existent ticket IDs return `404 Not Found`). | Eliminates ambiguous `403/404` status codes (`ISO 29148 C3`) and matches `docs/spec/requirements.md` `FR-ACC-03`. | Accepted 2026-12-03 (as proposed) |
| `TKT-D4` | Decision | Validity duration is stored as positive integer `ValidityDurationMinutes` (not days-only). | Supports short time-based passes (e.g., 60 min, 24 h) as well as multi-day/monthly passes without schema rework. | Accepted 2026-12-03 (as proposed) |
| `Q-01` | Open Question | Does a ticket's validity window (`ValidFromUtc`, `ExpiresAtUtc`) start at acquisition or at first validation? Proposed in `docs/spec/requirements.md` §8.3: at first validation for time-based unlimited passes (`ValidFromUtc`/`ExpiresAtUtc` set on first use), and at acquisition for journey-based tickets. | Directly impacts `FR-TKT-06` and `FR-VAL-01` (`not_yet_valid` / `expired`). | Accepted 2026-12-03: validity starts at first validation for time-based passes, at acquisition for journey-based tickets |
