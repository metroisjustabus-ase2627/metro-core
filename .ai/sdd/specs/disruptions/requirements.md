# Feature Specification — `disruptions` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-DIS-01`, `FR-DIS-02`, `FR-DIS-03`, `FR-NET-04`, `FR-OPS-04`, `NFR-SEC-02`; open questions `Q-03`, `Q-04`)
- **Related ADRs:** `docs/adr/ADR-001-distributed-architecture-and-communication.md`, `docs/adr/ADR-002-transactional-outbox-and-idempotency.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Operational staff (`Staff`) register, update, and close service disruptions; active disruptions are reflected in public consultation (`FR-NET-04`), exposed to ticket validation (`FR-VAL-01` cancelled-trip check), and recorded as outbox events (`FR-OPS-04`, `ADR-002`) so `Metro.Notifications` can alert affected subscribers.

- **In scope:** Disruption CRUD & closing (`FR-DIS-01`, `FR-DIS-02`), 4 scopes (`Line`, `Stop`, `Trip`, `PeriodOnLine`), 4 types (`Delay`, `Cancellation`, `Diversion`, `Other`), delay-minute application to consultation responses (`FR-DIS-03`, `FR-NET-04`), and transactional outbox event emission on disruption/network changes (`FR-OPS-04`).
- **Out of scope:** Automatic delay detection or GPS telemetry (`docs/spec/requirements.md` §7), subscriber resolution & email/in-app delivery (`subscriptions-notifications`), historical reporting filters (`history-reporting`).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-DIS-01` | While authenticated as `Staff`, the system shall let staff register a disruption with a type (`Delay`, `Cancellation`, `Diversion`, `Other`), a scope (`Line`, `Stop`, `Trip`, `PeriodOnLine`), a UTC/local time interval (`StartsAt` < `EndsAt`), and a passenger-facing description. | SRC-03, SRC-08 | S | Must |
| `FR-DIS-02` | While authenticated as `Staff`, the system shall let staff update an active disruption and close it (`Status = Closed`, `ClosedAt` timestamp). When a disruption is closed, the system shall hide it from passenger consultation while retaining it for staff history (`FR-HIS-02`). | SRC-03, SRC-09 | S + D | Must |
| `FR-DIS-03` | Where the disruption type is `Delay`, the system shall require `DelayMinutes > 0` and add those minutes to expected stop times shown in consultation (`FR-NET-04`); where the type is not `Delay`, `DelayMinutes` shall be null/omitted. | SRC-03 | D | Should |
| `FR-NET-04` | When an active disruption overlaps the consulted line, stop, trip, or date/time interval, the consultation response shall mark cancelled trips as `Cancelled`, adjust delayed stop times by `DelayMinutes`, and mark diverted/skipped stops. | SRC-02, SRC-03 | S | Must |
| `FR-OPS-04` | When staff register, update, or close a disruption, or modify a line/stop/schedule affecting future trips, the system shall atomically persist an outbox event (`DisruptionChanged` or `NetworkChanged`) carrying affected `LineId`, `StopId`, and `TripTemplateId` references (`ADR-002`). | SRC-08, SRC-12 | S + D | Must |
| `NFR-SEC-02` | All disruption write endpoints (`POST`, `PUT`, `POST .../close`) shall require `Staff`; anonymous calls return `401` and `Passenger` calls return `403`. Public `GET /api/v1/disruptions/active` allows anonymous consultation (`D-04`). | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: DIS-S1 — Staff registers disruptions across all 4 scopes and sees active list (FR-DIS-01)
  Given an authenticated Staff user and valid line L1, stop S1, trip T1
  When Staff registers 4 disruptions covering scopes Line, Stop, Trip, and PeriodOnLine
  Then each returns 201 Created with Status = "Active" and its exact scope target
  And GET /api/v1/disruptions/active returns all 4 disruptions

Scenario: DIS-S2 — Cancellation marks consulted trip as cancelled (FR-NET-04)
  Given an active Cancellation disruption targeting scheduled trip T1 on 2026-11-30
  When an anonymous visitor calls GET /api/v1/lines/{L1}/trips?date=2026-11-30
  Then trip T1 appears with IsCancelled = true and the disruption description attached

Scenario: DIS-S3 — Delay disruption requires DelayMinutes and shifts expected stop times (FR-DIS-03, FR-NET-04)
  Given an authenticated Staff user
  When Staff submits a Delay disruption without DelayMinutes > 0
  Then validation rejects with 400 Bad Request on DelayMinutes
  When Staff submits a 10-minute Delay disruption on trip T1 (normally A 08:00, B 08:10)
  Then consultation of T1 shows A 08:10 and B 08:20 with DelayMinutes = 10

Scenario: DIS-S4 — Closing a disruption removes it from consultation while retaining history and emitting an event (FR-DIS-02, FR-OPS-04)
  Given an active disruption D1
  When Staff calls POST /api/v1/disruptions/{D1}/close
  Then D1 transitions to Status = "Closed" with a ClosedAt timestamp
  And an OutboxMessage (DisruptionChanged) is committed in the same transaction
  And GET /api/v1/disruptions/active no longer includes D1
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `Q-03` | Open Question | Should every disruption update emit a passenger notification, or only creation, delay delta `>= 5` min, and closing? | Defined in `docs/spec/requirements.md` §8.3; `metro-core` emits `DisruptionChanged` with `ChangeKind` and `DelayDeltaMinutes` so `Metro.Notifications` applies the policy once confirmed. | Open (proposed: `>= 5` min) |
| `Q-04` | Open Question | Which future trips does a schedule change (`FR-OPS-04`) notify about? | Proposed in `docs/spec/requirements.md` §8.3: trips within the next 7 days. | Open (proposed: 7 days) |
| `DIS-D1` | Decision | `Diversion` scope on a specific stop marks that stop as skipped (`IsSkipped = true`) in trip detail consultation (`FR-NET-04`). | Gives explicit observable meaning to "skipped stops marked" without inventing route-recalculation logic (out of scope §7). | Proposed |
