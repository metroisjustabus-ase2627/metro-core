# Feature Specification — `ticket-validation-occupancy` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-VAL-01..04`, `FR-OCC-01..03`, `NFR-SEC-02`; decisions `D-02`, `D-03`, `D-05`; assumptions `A-02`, `A-03`)
- **Related ADRs:** `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`, `docs/adr/ADR-003-canonical-roles-and-authorization.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Handles simulated on-board ticket validation (`D-02`), duplicate-validation idempotency per trip (`FR-VAL-04`, `D-03`), atomic trip occupancy updates (`FR-OCC-01`), and role-differentiated occupancy reporting (`FR-OCC-02` exact numbers for `Staff`, `FR-OCC-03` levels for `Passenger`/visitors).

- **In scope:** Validation endpoint (`TicketId`, `ScheduledTripId`, `Date`, `ValidatedAt`), 4 validity checks + structured rejection codes (`FR-VAL-01..03`), duplicate validation idempotency (`FR-VAL-04`), atomic occupancy increment (`FR-OCC-01`), and occupancy queries (`FR-OCC-02`, `FR-OCC-03`).
- **Out of scope:** Physical NFC/QR hardware, alighting counters (`A-02`, `docs/spec/requirements.md` §7), and historical period reports (`history-reporting`).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-VAL-01` | When the simulated validator submits `(TicketId, TripTemplateId, TripDate, Timestamp)`, the system shall accept the validation only if: (1) ticket exists and is `Active`, (2) `Timestamp` is within `[ValidFrom, ExpiresAt]`, (3) ticket has unlimited or `RemainingJourneys > 0`, and (4) the scheduled trip is not cancelled (`disruptions`). | SRC-05 | S + T (D-02) | Must |
| `FR-VAL-02` | When a validation is accepted, the system shall persist an accepted `Validation` record `(TicketId, TripTemplateId, TripDate, Timestamp)` and decrement `RemainingJourneys` by `1` (transitioning to `Exhausted` when reaching `0`). | SRC-05 | S | Must |
| `FR-VAL-03` | If a validation is rejected, then the system shall log a rejected attempt (for `FR-HIS-01`), return a machine-readable rejection reason code (`unknown_ticket`, `expired`, `exhausted`, `not_yet_valid`, `trip_cancelled`), record no accepted `Validation`, and keep `RemainingJourneys` and trip occupancy unchanged. | SRC-05 | D | Must |
| `FR-VAL-04` | If the same `TicketId` is submitted more than once for the same `(TripTemplateId, TripDate)`, then the system shall keep exactly one accepted `Validation`, consume at most one journey, and increment occupancy at most once (`ADR-002`). | SRC-10 | S + T (D-03) | Must |
| `FR-OCC-01` | When a validation is accepted on a scheduled trip, the system shall increment that trip's `Occupancy` by `1` inside the same database transaction. | SRC-06 | S | Must |
| `FR-OCC-02` | While authenticated as `Staff`, the system shall return each trip's exact `Capacity`, `Occupancy`, and `AvailableCapacity = max(0, Capacity - Occupancy)`. | SRC-06 | S | Must |
| `FR-OCC-03` | The system shall expose trip occupancy to passengers and visitors only as a categorical level (`Low`: `0–49%`, `Medium`: `50–79%`, `High`: `80–99%`, `Full`: `>=100%`), never as an exact headcount (`D-05`). | SRC-06 | S + T (D-05) | Should |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: VAL-S1 — Accepted validation consumes 1 journey and increments occupancy (FR-VAL-01, FR-VAL-02, FR-OCC-01)
  Given an Active ticket with 10 RemainingJourneys and non-cancelled trip T1 (capacity 40, occupancy 0)
  When POST /api/v1/validations submits (ticket, T1, 2026-11-30, 08:02)
  Then the response is 200 OK with Accepted = true
  And ticket RemainingJourneys becomes 9
  And trip T1 occupancy becomes 1

Scenario: VAL-S2 — Duplicate validation on the same trip is idempotent (FR-VAL-04, FR-OCC-01)
  Given an Active ticket with 10 RemainingJourneys and trip T1 with occupancy 0
  When the validator submits the same ticket for T1 on 2026-11-30 three times
  Then 1 accepted Validation row exists in PostgreSQL
  And RemainingJourneys is 9 (not 7) and occupancy of T1 is 1 (not 3)

Scenario: VAL-S3 — All 4 rejection conditions return machine-readable reason codes (FR-VAL-01, FR-VAL-03)
  Given cases for unknown ticket, expired ticket, exhausted ticket (0 left), not-yet-valid ticket, and cancelled trip
  When each is submitted to POST /api/v1/validations
  Then each returns Accepted = false with exact code ("unknown_ticket", "expired", "exhausted", "not_yet_valid", "trip_cancelled")
  And accepted Validation count and occupancy remain unchanged

Scenario: VAL-S4 — Role-differentiated occupancy visibility (FR-OCC-02, FR-OCC-03, D-05)
  Given trip T1 with Capacity = 10 and Occupancy = 8 (80%)
  When Staff queries GET /api/v1/staff/trips/{T1}/{date}/occupancy
  Then response contains Capacity = 10, Occupancy = 8, AvailableCapacity = 2
  When a Passenger queries consultation for T1
  Then OccupancyLevel is "High" and no exact Occupancy integer is exposed
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `VAL-D1` | Decision | What happens if `Occupancy` reaches `Capacity` (`100%`)? Proposed: validation still succeeds (`AvailableCapacity` stays clamped at `>= 0` per `FR-OCC-02`: *"Available capacity = capacity − occupancy, never negative"*), and `OccupancyLevel` reports `Full` (`>=100%`). | `FR-VAL-01` defines exactly 4 rejection conditions (none is capacity), and `FR-OCC-02` explicitly anticipates `occupancy > capacity` by requiring `AvailableCapacity` never be negative. | Proposed |
| `VAL-D2` | Decision | Simulated validator endpoint (`POST /api/v1/validations`) requires `Staff` (or dedicated validator key/role) so passengers cannot forge validations for arbitrary tickets (`NFR-SEC-02`, Principle #8). | Prevents unauthenticated abuse of occupancy counts. | Proposed |
| `Q-01` | Open Question | Linked from `tickets`: if time-based passes activate on first validation, `ValidateTicketHandler` sets `ActivatedAt` and `ExpiresAt` atomically on the first accepted validation. | Tracked in `docs/spec/requirements.md` §8.3. | Open |
