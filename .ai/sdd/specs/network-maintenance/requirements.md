# Feature Specification — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-OPS-01`, `FR-OPS-02`, `FR-OPS-03`, `FR-OCC-04`, `NFR-SEC-02`; assumptions `A-01`, `A-03`, `A-04`)
- **Related ADRs:** `docs/adr/ADR-003-canonical-roles-and-authorization.md`, `docs/adr/ADR-005-specifications-artifacts-vs-prompts.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Operational staff (`Staff` role) create, edit, and deactivate stops, lines (ordered sequences of stops), schedules by service day type, and trip/line capacities in `metro-core`.

### User Stories
- **US-OPS-01:** As **Operational staff**, I want to create, update, and deactivate stops and ordered bus lines, so that the public network reflects operational reality without breaking historical records.
- **US-OPS-02:** As **Operational staff**, I want to define schedules and trip stop times per line and service day type with automatic validation, so that invalid timetables (fewer than 2 stops or non-increasing stop times) are never saved.
- **US-OPS-03:** As **Operational staff**, I want to configure a default passenger capacity per line and an optional capacity override per trip template, so that trip occupancy calculations have accurate capacities.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §1 (network) [`SRC-01`]:** *"A line defines an ordered sequence of stops"*; schedules *"may vary according to the day of the week"*.
- **Technical Description §6 (occupancy) [`SRC-06`]:** *"occupancy of scheduled trips and their available capacity"*.
- **Technical Description §8 (operational staff) [`SRC-08`]:** *"maintain network and schedules, manage ticket information and disruptions; changes may result in notifications"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Operational staff` (`Staff` JWT required on all mutations); `Passenger` / anonymous callers (explicitly refused `403` / `401`).
- **Inputs:** Stop definitions (`Code`, `Name`), Line definitions (`Code`, `Name`, ordered `StopIds[]`, `DefaultCapacity`), Schedule definitions (`LineId`, `ServiceDayType`, trips with ordered `StopTimes[]` in `Europe/Lisbon` local time `A-04` and optional `CapacityOverride`).
- **Outputs:** Created/updated resource IDs and DTOs (`201 Created`, `200 OK`), field-specific validation errors (`400 Bad Request`), uniqueness conflicts (`409 Conflict`), auth errors (`401`, `403`).
- **External components / interfaces:** `metro-web` (staff admin screens over HTTP/JSON), `PostgreSQL 16` via EF Core + `IUnityOfWork`. Hooks for `disruptions` (`FR-OPS-04` outbox emission) and `history-reporting` (`FR-HIS-03` schedule versioning).

### Scope and Boundaries
- **In scope:** Stop CRUD & soft deactivation (`FR-OPS-01`), Line CRUD with ordered stops & soft deactivation (`FR-OPS-01`, `FR-OPS-03`), Schedule & trip template maintenance per `ServiceDayType` with strictly increasing stop times (`FR-OPS-02`, `FR-OPS-03`), default line capacity & per-trip capacity override (`FR-OCC-04`), and `Staff`-only authorization (`NFR-SEC-02`).
- **Out of scope:** Public read-only consultation (`network-consultation`), schedule change event emission (`disruptions`, `FR-OPS-04`), effective-date schedule versioning (`history-reporting`, `FR-HIS-03`), fleet/vehicle/driver rosters (`docs/spec/requirements.md` §7).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-OPS-01` | While authenticated as `Staff`, the system shall let staff create, edit, and soft-deactivate (`IsActive = false`) stops and lines, where each line defines a unique code, name, and ordered sequence of active stops. | SRC-01, SRC-08 | S | Must |
| `FR-OPS-02` | While authenticated as `Staff`, the system shall let staff define, for each active line and `ServiceDayType` (`Weekday`, `Saturday`, `Sunday` per proposed `NC-D2` / `A-01`), the scheduled trips and the expected local time (`Europe/Lisbon`, `A-04`) at every stop on the line. | SRC-01, SRC-08 | S | Must |
| `FR-OPS-03` | If staff submit a line with fewer than two distinct active stops, or a trip whose stop times do not strictly increase along the line's stop sequence, then the system shall reject the command with `400 Bad Request` naming the invalid field and persist nothing. | SRC-01 | D | Should |
| `FR-OCC-04` | While authenticated as `Staff`, the system shall let staff set a positive integer default passenger capacity per line (`DefaultCapacity > 0`) and an optional positive integer capacity override per scheduled trip template (`CapacityOverride > 0`), where the trip override takes precedence over the line default. | SRC-06 | D + T (A-03) | Should |
| `NFR-SEC-02` | Every `network-maintenance` endpoint shall require the `Staff` role; anonymous calls shall return `401 Unauthorized` and `Passenger` calls shall return `403 Forbidden`. | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: OPS-S1 — Staff creates stops and a 5-stop ordered line (FR-OPS-01, FR-OCC-04)
  Given an authenticated Staff user and active stops S1, S2, S3, S4, S5
  When Staff posts POST /api/v1/lines with code "L1", name "Line 1", defaultCapacity 50, and ordered stopIds [S1, S2, S3, S4, S5]
  Then the response is 201 Created with the new line ID
  And GET /api/v1/lines returns "Line 1" with stops ordered S1 -> S2 -> S3 -> S4 -> S5

Scenario: OPS-S2 — Invalid line with fewer than 2 distinct stops is rejected (FR-OPS-03)
  Given an authenticated Staff user and active stop S1
  When Staff posts POST /api/v1/lines with stopIds [S1] or duplicate stopIds [S1, S1]
  Then the response is 400 Bad Request citing field StopIds
  And no line row is persisted in PostgreSQL

Scenario: OPS-S3 — Schedule defines trips by ServiceDayType and rejects non-increasing times (FR-OPS-02, FR-OPS-03)
  Given an authenticated Staff user and active line L1 with stops [S1, S2, S3]
  When Staff submits a Saturday trip with times [S1: 09:00, S2: 09:15, S3: 09:10]
  Then the response is 400 Bad Request citing StopTimes because S3 (09:10) <= S2 (09:15)
  When Staff submits valid Saturday times [S1: 09:00, S2: 09:15, S3: 09:30]
  Then the response is 201 Created and the trip appears only on Saturday dates

Scenario: OPS-S4 — Trip capacity override takes precedence over line default (FR-OCC-04)
  Given line L1 with defaultCapacity 50 and trip template T1 with capacityOverride 30
  When effective capacity is resolved for trip T1
  Then effective capacity is 30 (whereas another trip on L1 without override has capacity 50)

Scenario: OPS-S5 — Passenger and anonymous callers cannot mutate network or schedules (NFR-SEC-02)
  Given an authenticated Passenger user
  When the Passenger calls POST /api/v1/stops, POST /api/v1/lines, or PUT /api/v1/lines/{id}/schedules
  Then every response is 403 Forbidden
  When an unauthenticated caller sends the same requests
  Then every response is 401 Unauthorized
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `OPS-D1` | Decision | Deactivation uses `IsActive = false` (soft delete) rather than physical row deletion. | Preserves referential integrity for historical trips, disruptions, and validations (`FR-HIS-02`, `FR-HIS-03`). | Accepted 2026-12-03 (as proposed) |
| `OPS-D2` | Decision | Each `LineStop` position (`OrderIndex`) is 1-based and contiguous, and stop times on a trip must cover every stop in the line in exact order with strictly increasing times (`t[i] > t[i-1]`). | Guarantees complete, unambiguous ordered timetables (`FR-NET-03`, `FR-OPS-03`). | Accepted 2026-12-03 (as proposed) |
| `NC-D2` | Cross-feature Decision | Shared with `network-consultation`: confirm whether `ServiceDayType` has 3 values (`Weekday`, `Saturday`, `Sunday`) or 4 values including `Holiday` per `docs/spec/requirements.md` `A-01`. | Avoids enum mismatch between schedule writes and consultation reads. | Accepted 2026-12-03: Weekday, Saturday, Sunday; holidays use their calendar day (no holiday table) |
| `OPS-A1` | Open Question | Should `DefaultCapacity > 0` be mandatory on line creation, or fall back to a system default (e.g., `50`) when omitted? Proposed: require `DefaultCapacity > 0` explicitly on line creation. | `FR-OCC-02` requires a defined positive capacity for every scheduled trip. | Accepted 2026-12-03: `DefaultCapacity > 0` required on line creation |
