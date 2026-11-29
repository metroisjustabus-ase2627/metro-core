# Feature Specification — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-OPS-01`, `FR-OPS-02`, `FR-OPS-03`, `FR-OCC-04`, `NFR-SEC-02`)
- **Related ADRs:** `docs/adr/ADR-003-canonical-roles-and-authorization.md`, `docs/adr/ADR-005-specifications-artifacts-vs-prompts.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Operational staff (`Staff` role) create, edit, and deactivate stops, lines (ordered sequences of stops), schedules by service day type, and trip/line capacities.

- **In scope:** Stop CRUD & deactivation (`FR-OPS-01`), Line CRUD with ordered stops & deactivation (`FR-OPS-01`, `FR-OPS-03`), Schedule & trip template maintenance per `ServiceDayType` with strictly increasing stop times (`FR-OPS-02`, `FR-OPS-03`), default line capacity & per-trip capacity override (`FR-OCC-04`), and `Staff`-only authorization (`NFR-SEC-02`).
- **Out of scope:** Public read-only consultation (`network-consultation`), schedule change event emission & historical versioning (`disruptions` for `FR-OPS-04`, `history-reporting` for `FR-HIS-03`), fleet/vehicle/driver management (`docs/spec/requirements.md` §7).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-OPS-01` | While authenticated as `Staff`, the system shall let staff create, edit, and deactivate stops and lines, where each line defines a unique name/code and an ordered sequence of stops. | SRC-01, SRC-08 | S | Must |
| `FR-OPS-02` | While authenticated as `Staff`, the system shall let staff define, for each active line and `ServiceDayType` (`Weekday`, `Saturday`, `Sunday`), the scheduled trips and the expected arrival/departure time at every stop on the line. | SRC-01, SRC-08 | S | Must |
| `FR-OPS-03` | If staff submit a line with fewer than two distinct active stops, or a trip whose stop times do not strictly increase along the line's stop sequence, then the system shall reject the command with `400 Bad Request` naming the invalid field and persist nothing. | SRC-01 | D | Should |
| `FR-OCC-04` | While authenticated as `Staff`, the system shall let staff set a positive integer default passenger capacity per line and an optional positive integer capacity override per scheduled trip template, where the trip override takes precedence over the line default. | SRC-06 | D + T (A-03) | Should |
| `NFR-SEC-02` | Every `network-maintenance` endpoint shall require the `Staff` role; anonymous calls shall return `401 Unauthorized` and `Passenger` calls shall return `403 Forbidden`. | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: OPS-S1 — Staff creates stops and a 5-stop ordered line (FR-OPS-01, FR-OCC-04)
  Given an authenticated Staff user and active stops S1, S2, S3, S4, S5
  When Staff posts POST /api/v1/lines with name "Line 1", defaultCapacity 50, and ordered stopIds [S1, S2, S3, S4, S5]
  Then the response is 201 Created with the new line ID
  And GET /api/v1/lines returns "Line 1" with stops ordered S1 -> S2 -> S3 -> S4 -> S5

Scenario: OPS-S2 — Invalid line with fewer than 2 stops is rejected (FR-OPS-03)
  Given an authenticated Staff user and active stop S1
  When Staff posts POST /api/v1/lines with stopIds [S1]
  Then the response is 400 Bad Request citing field StopIds
  And no line is persisted in PostgreSQL

Scenario: OPS-S3 — Schedule defines trips by ServiceDayType and rejects non-increasing times (FR-OPS-02, FR-OPS-03)
  Given an authenticated Staff user and active line L1 with stops [S1, S2, S3]
  When Staff submits a Saturday trip with times [S1: 09:00, S2: 09:15, S3: 09:10]
  Then the response is 400 Bad Request citing StopTimes because S3 (09:10) <= S2 (09:15)
  When Staff submits valid Saturday times [S1: 09:00, S2: 09:15, S3: 09:30]
  Then the response is 201 Created and the trip appears only on Saturday dates

Scenario: OPS-S4 — Trip capacity override takes precedence over line default (FR-OCC-04)
  Given line L1 with defaultCapacity 50 and trip template T1 with capacityOverride 30
  When capacity is resolved for trip T1
  Then effective capacity is 30 (whereas another trip on L1 without override has capacity 50)

Scenario: OPS-S5 — Passenger cannot mutate network or schedules (NFR-SEC-02)
  Given an authenticated Passenger user
  When the Passenger calls POST /api/v1/stops, POST /api/v1/lines, or PUT /api/v1/lines/{id}/schedules
  Then every response is 403 Forbidden
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `OPS-D1` | Decision | Deactivation uses `IsActive = false` (soft delete) rather than physical row deletion. | Preserves referential integrity for historical trips, disruptions, and validations (`FR-HIS-02`, `FR-HIS-03`). | Proposed |
| `OPS-D2` | Decision | Each `LineStop` position (`OrderIndex`) is 1-based and contiguous, and stop times on a trip must cover every stop in the line in exact order. | Ensures `FR-NET-03` always displays a complete ordered timetable. | Proposed |
| `OPS-A1` | Assumption | Default line capacity must be `>= 1` when specified; if omitted at line creation, a team-configured default (e.g., `50`) or required field must be agreed. Proposed: require `DefaultCapacity > 0` on line creation. | `FR-OCC-02` requires a defined positive capacity for every scheduled trip. | Open for confirmation |
