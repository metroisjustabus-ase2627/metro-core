# Feature Specification — `ticket-validation-occupancy` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-VAL-01..04`, `FR-OCC-01..03`, `NFR-SEC-02`; decisions `D-02`, `D-03`, `D-05`; assumptions `A-02`, `A-03`, `A-04`; open question `Q-01`)
- **Related ADRs:** `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`, `docs/adr/ADR-003-canonical-roles-and-authorization.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Handles simulated on-board ticket validation (`D-02`), idempotent duplicate-validation protection per trip (`FR-VAL-04`, `D-03`), atomic trip occupancy increments (`FR-OCC-01`), and role-differentiated occupancy reporting (`FR-OCC-02` exact counts for `Staff`, `FR-OCC-03` categorical levels for `Passenger` and `Visitor`).

### User Stories
- **US-VAL-01:** As a **Simulated Validator** (operated by `Staff` per `VAL-D2`), I want to submit `(TicketId, TripTemplateId, TripDate, TimestampUtc)` and receive either an accepted validation (consuming at most 1 journey and incrementing occupancy atomically) or an exact machine-readable rejection code, so that boarding rules are enforced reliably.
- **US-VAL-02:** As **Operational staff**, I want to inspect each scheduled trip's exact `Capacity`, `Occupancy`, and non-negative `AvailableCapacity`, so that I can monitor bus demand accurately.
- **US-VAL-03:** As a **Visitor** or **Passenger**, I want to see a trip's occupancy as a simple level (`Low`, `Medium`, `High`, `Full`) without exposing exact headcounts, so that I can decide which trip to board.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §5 (validation) [`SRC-05`]:** *"record successful validations"*; validity depends on *"type, current state, previous validations, and the time"*; staff *"obtain information about ticket usage"*.
- **Technical Description §6 (occupancy) [`SRC-06`]:** *"occupancy of scheduled trips and their available capacity"*; to staff and *"where appropriate, to passengers"*.
- **Technical Description §8 (operational staff) [`SRC-08`]:** staff operational access.
- **Technical Description §10 (failures) [`SRC-10`]:** no *"same ticket… same validation… same notification multiple times"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Validator (simulated)` (`D-02`, authorized via `Staff` role per proposed `VAL-D2`), `Operational staff` (exact occupancy counts), `Visitor` / `Passenger` (categorical occupancy level via `network-consultation`).
- **Inputs:** Validation request `(TicketId, TripTemplateId, TripDate, TimestampUtc)`, staff occupancy query `(TripTemplateId, TripDate)`.
- **Outputs:** Validation result (`200 OK` with `{accepted, duplicate, reasonCode, remainingJourneys}`), Staff occupancy DTO (`Capacity`, `Occupancy`, `AvailableCapacity`), Passenger `OccupancyLevel` enum (`Low`, `Medium`, `High`, `Full`), auth errors (`401`, `403`), missing trip error (`404`).
- **External components / interfaces:** `metro-web` (simulated validator screen & staff/passenger views over HTTP/JSON), `PostgreSQL 16` (ACID transaction across `ValidationRecord`, `Ticket`, `TripOccupancy`, plus non-FK `ValidationAttemptLog`), internal dependencies on `tickets`, `network-maintenance` (capacity), and `disruptions` (`IsTripCancelledQuery`).

### Scope and Boundaries
- **In scope:** Validation endpoint & 4 acceptance conditions (`FR-VAL-01`), accepted validation recording & limited-journey decrement (`FR-VAL-02`), structured rejection reason codes & audit logging (`FR-VAL-03`), duplicate per-trip idempotency (`FR-VAL-04`), atomic occupancy increment (`FR-OCC-01`), staff exact occupancy (`FR-OCC-02`), passenger categorical occupancy level (`FR-OCC-03`), and `Staff` endpoint protection (`NFR-SEC-02`).
- **Out of scope:** Physical NFC/QR validators, passenger alighting sensors (`A-02`, `docs/spec/requirements.md` §7), and historical period analytics (`history-reporting`).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-VAL-01` | When the simulated validator submits `(TicketId, TripTemplateId, TripDate, TimestampUtc)`, the system shall accept the validation only if all 4 conditions hold: (1) ticket exists and its effective state is `Active`, (2) `TimestampUtc` lies within `[ValidFromUtc, ExpiresAtUtc]` (subject to `Q-01` first-use activation), (3) ticket is unlimited (`RemainingJourneys == null`) or `RemainingJourneys > 0`, and (4) the scheduled trip exists and is not cancelled (`disruptions`). | SRC-05 | S + T (D-02) | Must |
| `FR-VAL-02` | When a validation is accepted, the system shall persist one accepted `ValidationRecord` `(TicketId, TripTemplateId, TripDate, TimestampUtc)` and, where the ticket has a limited number of journeys (`RemainingJourneys != null`), decrement `RemainingJourneys` by `1` (setting state `Exhausted` when reaching `0`); unlimited tickets (`RemainingJourneys == null`) shall not decrement or enter `Exhausted`. | SRC-05 | S | Must |
| `FR-VAL-03` | If a validation is rejected, then the system shall record a rejected `ValidationAttemptLog` (storing raw submitted IDs without blocking FK constraints for `FR-HIS-01`), return `Accepted = false` with an exact machine-readable `ReasonCode` (`unknown_ticket`, `expired`, `exhausted`, `not_yet_valid`, or `trip_cancelled`), record no accepted `ValidationRecord`, and leave `RemainingJourneys` and `TripOccupancy` unchanged. | SRC-05 | D | Must |
| `FR-VAL-04` | If the same `TicketId` is submitted more than once for the same `(TripTemplateId, TripDate)`, then the system shall keep exactly one accepted `ValidationRecord`, consume at most one journey, and increment `TripOccupancy` at most once (`ADR-002`). | SRC-10 | S + T (D-03) | Must |
| `FR-OCC-01` | When a new validation is accepted on a scheduled trip `(TripTemplateId, TripDate)`, the system shall increment that trip's `OccupancyCount` by `1` atomically inside the same PostgreSQL transaction. | SRC-06 | S | Must |
| `FR-OCC-02` | While authenticated as `Staff`, the system shall return for any active scheduled trip its exact `Capacity`, `Occupancy`, and `AvailableCapacity = max(0, Capacity - Occupancy)`. | SRC-06 | S | Must |
| `FR-OCC-03` | The system shall expose trip occupancy to passengers and visitors exclusively as a categorical `OccupancyLevel` (`Low`: `0–49%`, `Medium`: `50–79%`, `High`: `80–99%`, `Full`: `>= 100%`), never as an exact headcount (`D-05`). | SRC-06 | S + T (D-05) | Should |
| `NFR-SEC-02` | `GET /api/v1/staff/trips/{tripTemplateId}/{date}/occupancy` and (per proposed `VAL-D2`) `POST /api/v1/validations` shall require the `Staff` role; anonymous calls shall return `401 Unauthorized` and `Passenger` calls shall return `403 Forbidden`. | SRC-08 | D + T (ADR-003, VAL-D2) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: VAL-S1 — Accepted validation consumes 1 journey and increments occupancy (FR-VAL-01, FR-VAL-02, FR-OCC-01)
  Given an Active ticket with 10 RemainingJourneys and non-cancelled trip T1 on 2026-11-30 (capacity 40, occupancy 0)
  When POST /api/v1/validations submits (ticket, T1, 2026-11-30, 2026-11-30T08:02:00Z)
  Then the response is 200 OK with Accepted = true and Duplicate = false
  And ticket RemainingJourneys becomes 9
  And trip T1 occupancy becomes 1

Scenario: VAL-S2 — Duplicate validation on the same trip is idempotent (FR-VAL-04, FR-OCC-01)
  Given an Active ticket with 10 RemainingJourneys and trip T1 with occupancy 0
  When the validator submits the same ticket for T1 on 2026-11-30 three times (sequentially or concurrently)
  Then exactly 1 accepted ValidationRecord row exists in PostgreSQL
  And RemainingJourneys is 9 (not 7) and occupancy of T1 is 1 (not 3)

Scenario: VAL-S3 — Failing any of the 4 acceptance conditions returns its exact machine-readable rejection code (FR-VAL-01, FR-VAL-03)
  Given test inputs for: (a) unknown ticket ID, (b) expired ticket, (c) exhausted ticket (0 journeys left), (d) not-yet-valid ticket (TimestampUtc < ValidFromUtc), and (e) cancelled trip
  When each is submitted to POST /api/v1/validations
  Then each returns 200 OK with Accepted = false and exact ReasonCode ("unknown_ticket", "expired", "exhausted", "not_yet_valid", "trip_cancelled")
  And each writes a rejected ValidationAttemptLog row
  And accepted ValidationRecord count, RemainingJourneys, and trip occupancy remain unchanged

Scenario: VAL-S4 — Role-differentiated occupancy visibility (FR-OCC-02, FR-OCC-03, D-05)
  Given trip T1 with Capacity = 10 and Occupancy = 8 (80%)
  When Staff queries GET /api/v1/staff/trips/{T1}/2026-11-30/occupancy
  Then response is 200 OK with Capacity = 10, Occupancy = 8, AvailableCapacity = 2
  When a Passenger or Visitor consults T1 via GET /api/v1/trips/{T1}/2026-11-30
  Then OccupancyLevel is "High" and no exact Occupancy integer is exposed

Scenario: VAL-S5 — Passenger and anonymous callers cannot call staff occupancy or validator endpoints (NFR-SEC-02, VAL-D2)
  Given an authenticated Passenger user
  When the Passenger calls POST /api/v1/validations or GET /api/v1/staff/trips/{T1}/2026-11-30/occupancy
  Then every response is 403 Forbidden
  When an unauthenticated caller sends the same requests
  Then every response is 401 Unauthorized
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `VAL-D1` | Decision | When `Occupancy >= Capacity` (`100%`), validation still succeeds, `AvailableCapacity` clamps at `0` (`max(0, Capacity - Occupancy)`), and `OccupancyLevel` reports `Full`. | `FR-VAL-01` defines exactly 4 rejection conditions (none is capacity), and `FR-OCC-02` explicitly requires `AvailableCapacity` never be negative. | Accepted 2026-12-03 (as proposed) |
| `VAL-D2` | Decision | Simulated validator endpoint (`POST /api/v1/validations`) requires `[Authorize("Staff")]` so passengers/anonymous callers cannot forge validations or inflate occupancy (`NFR-SEC-02`, Principle #8). | Reuses canonical roles (`ADR-003`) without introducing a 3rd role. | Accepted 2026-12-03 (as proposed) |
| `VAL-D3` | Decision | `ValidationAttemptLog` stores raw `SubmittedTicketId` and `SubmittedTripTemplateId` without foreign keys to `Ticket`/`Trip`, so `unknown_ticket` rejections are preserved for `FR-HIS-01`. | Prevents FK violation from dropping rejected counts needed by staff reports. | Accepted 2026-12-03 (as proposed) |
| `Q-01` | Open Question | Linked from `tickets`: if time-based passes activate on first validation, `ValidateTicketHandler` initializes `ActivatedAtUtc`, `ValidFromUtc`, and `ExpiresAtUtc` atomically on the first accepted validation. | Tracked in `docs/spec/requirements.md` §8.3. | Accepted 2026-12-03: validity starts at first validation for time-based passes, at acquisition for journey-based tickets |
