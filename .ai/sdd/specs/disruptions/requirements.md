# Feature Specification — `disruptions` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-DIS-01`, `FR-DIS-02`, `FR-DIS-03`, `FR-NET-04`, `FR-OPS-04`, `NFR-SEC-02`; assumption `A-04`; open questions `Q-03`, `Q-04`)
- **Related ADRs:** `docs/adr/ADR-001-distributed-architecture-and-communication.md`, `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`, `docs/adr/ADR-003-canonical-roles-and-authorization.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Operational staff (`Staff`) register, update, and close service disruptions; active disruptions overlay public consultation (`FR-NET-04`), inform ticket validation of cancelled trips (`FR-VAL-01`), and atomically record transactional outbox events (`FR-OPS-04`, `ADR-002`) for both disruptions and future-affecting network/schedule changes.

### User Stories
- **US-DIS-01:** As **Operational staff**, I want to register, update, and close disruptions (delay, cancellation, diversion, or other) scoped to a line, stop, trip, or period on a line, so that operational incidents are accurately tracked and communicated.
- **US-DIS-02:** As a **Visitor** or **Passenger**, I want active disruptions to appear on consulted lines, stops, and trips (with cancelled trips marked, delayed times shifted, and skipped stops flagged), so that I plan around real service changes.
- **US-DIS-03:** As **Operational staff**, I want disruption changes and schedule/network modifications affecting future trips to atomically enqueue change events, so that affected subscribers are notified reliably even if the broker is temporarily down.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §2 (consultation) [`SRC-02`]:** *"consider known changes to normal operation"*.
- **Technical Description §3 (disruptions) [`SRC-03`]:** trips *"delayed, cancelled, diverted"*; may affect *"a complete line, individual stops, particular trips, or periods"*.
- **Technical Description §8 (operational staff) [`SRC-08`]:** *"maintain network and schedules, manage ticket information and disruptions; changes may result in notifications"*.
- **Technical Description §9 (lifecycles) [`SRC-09`]:** *"Historical information may be relevant for understanding previous system activity"*.
- **Communication and Integration [`SRC-12`]:** *"synchronous and asynchronous communication, failures, retries, duplicates, consistency"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Operational staff` (create/update/close disruptions), `Visitor` / `Passenger` (read active disruptions & enriched consultation), `ticket-validation-occupancy` (internal query `IsTripCancelledQuery`).
- **Inputs:** `Type` (`Delay`, `Cancellation`, `Diversion`, `Other`), `Scope` (`Line`, `Stop`, `Trip`, `PeriodOnLine`), target IDs (`TargetLineId`, `AffectedStopIds[]`, `TargetTripTemplateId`, `TargetDate`), ISO-8601 UTC interval (`StartsAt` < `EndsAt`), optional `DelayMinutes`, passenger-facing `Description`.
- **Outputs:** Disruption DTOs (`201 Created`, `200 OK`), enriched consultation DTOs (`IsCancelled`, `DelayMinutes`, `IsSkipped`, `ActiveDisruptions[]`), persisted `OutboxMessage` rows, errors (`400`, `401`, `403`, `404`, `409`).
- **External components / interfaces:** `metro-web` (sync HTTP/JSON), `PostgreSQL 16` (EF Core + `IUnityOfWork` for writes & Outbox; Dapper for active disruption reads), `OutboxRelayBackgroundService` -> `RabbitMQ` -> `Metro.Notifications` (async, implemented in `subscriptions-notifications`).

### Scope and Boundaries
- **In scope:** Disruption CRUD & closing (`FR-DIS-01`, `FR-DIS-02`), 4 scopes & 4 types, delay-minute validation and schedule overlay (`FR-DIS-03`, `FR-NET-04`), cancelled-trip lookup for `ticket-validation-occupancy`, and atomic `OutboxMessage` emission on disruption and future-affecting network/schedule edits (`FR-OPS-04`).
- **Out of scope:** Automatic GPS delay detection or arrival predictions (`docs/spec/requirements.md` §7), RabbitMQ relay & subscriber delivery (`subscriptions-notifications`), historical analytics reports (`history-reporting`).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-DIS-01` | While authenticated as `Staff`, the system shall let staff register a disruption with a type (`Delay`, `Cancellation`, `Diversion`, `Other`), a scope (`Line`, `Stop`, `Trip`, `PeriodOnLine`), matching target IDs, an ISO-8601 UTC time interval (`StartsAt < EndsAt`, evaluated in `Europe/Lisbon` per `A-04`), and a non-empty passenger-facing description. | SRC-03, SRC-08 | S | Must |
| `FR-DIS-02` | While authenticated as `Staff`, the system shall let staff update an active disruption and close it (`Status = Closed`, UTC `ClosedAt` timestamp). When a disruption is closed, the system shall exclude it from passenger consultation while retaining it in PostgreSQL for staff history (`FR-HIS-02`). | SRC-03, SRC-09 | S + D | Must |
| `FR-DIS-03` | Where the disruption type is `Delay`, the system shall require `DelayMinutes > 0` and apply those minutes to expected stop times shown in consultation (`FR-NET-04`); where the type is not `Delay`, `DelayMinutes` shall be `null`. | SRC-03 | D | Should |
| `FR-NET-04` | When one or more active disruptions overlap a consulted line, stop, trip, or date/time interval, the consultation response shall mark cancelled trips (`IsCancelled = true`), shift delayed stop times using scope-precedence rules (`DIS-D2`), and mark diverted/skipped stops (`IsSkipped = true`, `DIS-D1`). | SRC-02, SRC-03 | S | Must |
| `FR-OPS-04` | When staff register, update, or close a disruption, or modify a line, stop, or schedule affecting future trips, the system shall atomically persist an `OutboxMessage` (`DisruptionChanged` v1 or `NetworkChanged` v1) in the same PostgreSQL transaction carrying affected `LineId`, `StopIds[]`, and `TripTemplateIds[]` (`ADR-002`). | SRC-08, SRC-12 | S + D | Must |
| `NFR-SEC-02` | All disruption write endpoints (`POST /api/v1/disruptions`, `PUT /api/v1/disruptions/{id}`, `POST /api/v1/disruptions/{id}/close`) shall require `Staff` (`401` anonymous, `403` `Passenger`); `GET /api/v1/disruptions/active` shall allow anonymous access (`D-04`). | SRC-08 | D + T (ADR-003, D-04) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: DIS-S1 — Staff registers disruptions across all 4 scopes and sees active list (FR-DIS-01)
  Given an authenticated Staff user and active line L1, stops S1 and S2, trip template T1
  When Staff registers 4 disruptions covering scopes Line, Stop, Trip, and PeriodOnLine with valid ISO-8601 UTC StartsAt < EndsAt
  Then each returns 201 Created with Status = "Active" and its exact scope targets
  And GET /api/v1/disruptions/active returns all 4 disruptions anonymously

Scenario: DIS-S2 — Cancellation and Diversion mark consulted trip and skipped stops (FR-NET-04, DIS-D1)
  Given an active Cancellation disruption targeting trip T1 on 2026-11-30
  And an active Diversion disruption skipping stops [S2, S3] on line L2 on 2026-11-30
  When an anonymous visitor consults L1 trips and L2 trip detail for 2026-11-30
  Then T1 has IsCancelled = true with the cancellation description
  And stops S2 and S3 on L2 have IsSkipped = true

Scenario: DIS-S3 — Delay disruption validates DelayMinutes and shifts expected stop times (FR-DIS-03, FR-NET-04)
  Given an authenticated Staff user
  When Staff submits a Delay disruption with DelayMinutes = 0 or null
  Then validation rejects with 400 Bad Request citing DelayMinutes
  When Staff submits a 10-minute Delay disruption on trip T1 (scheduled A 08:00, B 08:10)
  Then consultation of T1 shows A 08:10 and B 08:20 with DelayMinutes = 10

Scenario: DIS-S4 — Closing a disruption removes it from consultation while retaining history and emitting an event (FR-DIS-02, FR-OPS-04)
  Given an active disruption D1
  When Staff calls POST /api/v1/disruptions/{D1}/close
  Then D1 transitions to Status = "Closed" with a UTC ClosedAt timestamp
  And an OutboxMessage (DisruptionChanged v1) is committed in the same transaction
  And GET /api/v1/disruptions/active no longer includes D1
  When Staff calls POST /api/v1/disruptions/{D1}/close a second time
  Then the response is 409 Conflict and no duplicate OutboxMessage is written

Scenario: DIS-S5 — Network or schedule change affecting future trips emits NetworkChanged outbox event (FR-OPS-04)
  Given an authenticated Staff user and active line L1 with future scheduled trips
  When Staff updates a trip departure time in PUT /api/v1/lines/{L1}/schedules
  Then the schedule update and one OutboxMessage (NetworkChanged v1) carrying LineId, StopIds[], and affected TripTemplateIds[] commit atomically in PostgreSQL

Scenario: DIS-S6 — Passenger and anonymous callers cannot mutate disruptions (NFR-SEC-02)
  Given an authenticated Passenger user
  When the Passenger calls POST /api/v1/disruptions, PUT /api/v1/disruptions/{id}, or POST /api/v1/disruptions/{id}/close
  Then every response is 403 Forbidden
  When an unauthenticated caller sends the same requests
  Then every response is 401 Unauthorized
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `A-04` | Assumption | Intervals are stored and exchanged in ISO-8601 UTC (`timestamptz`) and evaluated against scheduled local times in `Europe/Lisbon`. | Prevents DST and timezone-offset bugs while matching v2 `A-04`. | From v2 |
| `DIS-D1` | Decision | `Diversion` supports one or more `AffectedStopIds[]` and marks each listed stop `IsSkipped = true` in trip consultation (`FR-NET-04`). | Satisfies plural *"skipped stops marked"* (`FR-NET-04`) without inventing dynamic rerouting (out of scope §7). | Accepted 2026-12-03 (as proposed) |
| `DIS-D2` | Decision | When multiple active `Delay` disruptions overlap a trip, precedence is most specific scope (`Trip` > `Stop` > `Line` > `PeriodOnLine`), taking `max(DelayMinutes)` among ties at the same scope. | Prevents ambiguous delay stacking vs overriding (`review.md` F3). | Accepted 2026-12-03 (as proposed) |
| `Q-03` | Open Question | Should every disruption update notify passengers, or only creation, delay delta `>= 5` min, and closing? | Defined in `docs/spec/requirements.md` §8.3; `metro-core` records `ChangeKind` and `DelayDeltaMinutes` in `OutboxMessage` so notification filtering applies the confirmed policy. | Accepted 2026-12-03: notify on creation, delay change >= 5 min, and closing |
| `Q-04` | Open Question | Which future trips does a schedule change (`FR-OPS-04`) include for notifications? | Proposed in `docs/spec/requirements.md` §8.3: trips within the next 7 days. | Accepted 2026-12-03: schedule changes notify trips in the next 7 days |
