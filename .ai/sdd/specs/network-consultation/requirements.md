# Feature Specification — `network-consultation` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-NET-01`, `FR-NET-02`, `FR-NET-03`, `NFR-AV-01`; decisions `D-04`, `A-01`, `A-04`)
- **Related ADRs:** `docs/adr/ADR-001-distributed-architecture-and-communication.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Visitors and passengers read the bus network: active lines, the ordered stops of each line, and the scheduled trips planned for a selected date with their expected times. This feature is **strictly read-only** and requires no authentication (`D-04`).

### User Stories
- **US-NET-01:** As a **Visitor** or **Passenger**, I want to browse active bus lines and their stops in order without logging in, so that I can understand the network structure.
- **US-NET-02:** As a **Visitor** or **Passenger**, I want to query scheduled trips for a chosen line or stop on a specific calendar date, so that I know what buses run on that day.
- **US-NET-03:** As a **Visitor** or **Passenger**, I want to view the full ordered stop timetable of a single scheduled trip, so that I can check expected arrival/departure times at every stop.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §1 (network) [`SRC-01`]:** *"A line defines an ordered sequence of stops"*; schedules *"may vary according to the day of the week"*.
- **Technical Description §2 (consultation) [`SRC-02`]:** *"consult the network, lines, stops, schedules, and scheduled trips"*; *"consider known changes to normal operation"*.
- **Technical Description §10 (failures) [`SRC-10`]:** failures should not make *"the entire system unavailable"*.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Visitor` (unauthenticated), `Passenger` (authenticated or unauthenticated), `Operational staff` (read access).
- **Inputs:** Optional `lineId` (`Guid`), `stopId` (`Guid`), `tripTemplateId` (`Guid`), calendar `date` (`YYYY-MM-DD`, interpreted in `Europe/Lisbon` per `A-04`).
- **Outputs:** Ordered active lines with stops (`200 OK`), scheduled trip lists by line or stop (`200 OK`), trip stop-by-stop detail (`200 OK`), or error responses (`400 Bad Request`, `404 Not Found`).
- **External components / interfaces:** `metro-web` (synchronous HTTP/JSON consumer), `PostgreSQL 16` via Dapper read repositories (zero dependency on `RabbitMQ` or `Metro.Notifications` per `NFR-AV-01`).

### Scope and Boundaries
- **In scope:** List active lines with ordered active stops (`FR-NET-01`), trips of a line or stop on a calendar date (`FR-NET-02`), detail of one scheduled trip (`FR-NET-03`), anonymous public access (`D-04`), and fault isolation from messaging/notifications (`NFR-AV-01`).
- **Out of scope:** Creating/editing lines, stops, and schedules (`network-maintenance`, `FR-OPS-01..03`); disruption overlays (`disruptions`, `FR-NET-04`); passenger occupancy level (`ticket-validation-occupancy`, `FR-OCC-03`); schedule version persistence (`history-reporting`, `FR-HIS-03`); journey planning, transfers, and live GPS (`docs/spec/requirements.md` §7).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-NET-01` | The system shall let any caller, with or without an account, list all active lines and, for each line, its active stops in ascending `OrderIndex` order. | SRC-01, SRC-02 | S + T (D-04) | Must |
| `FR-NET-01.1` | The system shall exclude lines and stops whose `IsActive` flag is `false` from public consultation lists. | SRC-08 | D | Must |
| `FR-NET-02` | When a caller selects an active line and a valid calendar date, the system shall return the scheduled trips of that line running on that date, each with expected times at every stop, ordered by departure time. | SRC-01, SRC-02 | S | Must |
| `FR-NET-02.1` | When a caller selects an active stop and a valid calendar date, the system shall return every scheduled trip across active lines serving that stop on that date, with line metadata and expected time at that stop, ordered by that time. | SRC-02 | S | Must |
| `FR-NET-02.2` | The system shall map a calendar date in `Europe/Lisbon` (`A-04`) to its `ServiceDayType` (`Weekday`, `Saturday`, `Sunday` per proposed `NC-D2`; see `A-01` holiday alignment in §4) to select the applicable schedule. | SRC-01 | D + T (A-01, NC-D2) | Must |
| `FR-NET-03` | The system shall let any caller consult one scheduled trip by `(tripTemplateId, date)` with its line, date, and expected time at every stop in ascending `OrderIndex` order. | SRC-02 | S | Must |
| `FR-NET-03.1` | If the requested line, stop, or trip does not exist or is inactive, then the system shall return `404 Not Found`; if `date` is missing or not a valid ISO calendar date (`YYYY-MM-DD`), then the system shall return `400 Bad Request`. | SRC-02 | D | Must |
| `NFR-AV-01` | While `RabbitMQ` or `Metro.Notifications` is unavailable, all `network-consultation` endpoints shall continue returning normal `200`/`400`/`404` responses without error or added timeout. | SRC-10 | S | Must |

## 3. Acceptance Scenarios (Given / When / Then)

Test data fixture (`NC-D3`): active line **L1** with stops **A → B → C**; active line **L2** with stops **D → B → E**; deactivated line **L3**. Weekday schedule of L1: trips at `08:00` (`A 08:00, B 08:10, C 08:25`) and `09:00` (`A 09:00, B 09:10, C 09:25`). Sunday schedule of L1: one trip at `10:00`. Weekday schedule of L2: trip at `08:05` (`D 08:05, B 08:15, E 08:30`).

```gherkin
Scenario: NET-S1 — Anyone can list active lines with ordered stops (FR-NET-01, FR-NET-01.1)
  Given the test network
  When an anonymous caller sends GET /api/v1/lines
  Then the response is 200 OK containing lines L1 and L2 only (excluding deactivated L3)
  And the stops of L1 are ordered A, B, C

Scenario: NET-S2 — Trips of a line depend on the service day type (FR-NET-02, FR-NET-02.2)
  Given the test network
  When an anonymous caller sends GET /api/v1/lines/{L1}/trips?date=2026-11-30 (Monday)
  Then the response is 200 OK with 2 trips departing 08:00 and 09:00, each with times at A, B, C
  When the caller sends GET /api/v1/lines/{L1}/trips?date=2026-11-29 (Sunday)
  Then the response is 200 OK with 1 trip departing 10:00

Scenario: NET-S3 — Trips through a stop merge all active lines in arrival order (FR-NET-02.1)
  Given the test network
  When an anonymous caller sends GET /api/v1/stops/{B}/trips?date=2026-11-30
  Then the response is 200 OK listing in order: L1 at 08:10, L2 at 08:15, L1 at 09:10

Scenario: NET-S4 — Trip detail returns full ordered stop timetable (FR-NET-03)
  Given the 08:00 weekday trip template T1 of L1
  When an anonymous caller sends GET /api/v1/trips/{T1}/2026-11-30
  Then the response is 200 OK showing line L1, date 2026-11-30, and stops A 08:00, B 08:10, C 08:25

Scenario: NET-S5 — Unknown/inactive items return 404 and invalid dates return 400 (FR-NET-03.1)
  When an anonymous caller sends GET /api/v1/lines/{L3}/trips?date=2026-11-30
  Then the response is 404 Not Found
  When the caller sends GET /api/v1/lines/{L1}/trips?date=2026-02-30
  Then the response is 400 Bad Request

Scenario: NET-S6 — Consultation succeeds while RabbitMQ and Metro.Notifications are stopped (NFR-AV-01)
  Given RabbitMQ and Metro.Notifications containers are stopped
  When an anonymous caller sends GET /api/v1/lines and GET /api/v1/lines/{L1}/trips?date=2026-11-30
  Then both requests return 200 OK with expected network data
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `A-04` | Assumption | All schedule times are local time `Europe/Lisbon`. | System-level assumption in `docs/spec/requirements.md` §8.2. | From v2 |
| `NC-A1` | Assumption | A scheduled trip starts and ends on the same calendar day (no trips crossing midnight). | Keeps date resolution deterministic; statement does not mention night services. | Accepted 2026-12-03 (as proposed) |
| `NC-D1` | Decision | A scheduled trip is **computed on read** from `(ScheduledTripTemplate, DateOnly)` with composite identity `(tripTemplateId, date)` (URL `/api/v1/trips/{tripTemplateId}/{date}`), rather than pre-materialized daily rows. | Avoids daily batch jobs; gives `disruptions`, `ticket-validation-occupancy`, and `history-reporting` one stable composite key. Affects 4 features. | Accepted 2026-12-03: trip key = (`tripTemplateId`, date), computed, not stored per day |
| `NC-D2` | Decision | `ServiceDayType` uses `Weekday`, `Saturday`, `Sunday` (treating public holidays as their calendar day, or optionally mapping holidays via a disruption/future extension). Note: `docs/spec/requirements.md` `A-01` mentions *"Sunday or holiday"* — team must confirm whether a holiday table is needed or deferred. | Avoids maintaining a Portuguese national/municipal holiday calendar unless required. | Accepted 2026-12-03: Weekday, Saturday, Sunday; holidays use their calendar day (no holiday table) |
| `NC-D3` | Decision | Integration tests seed the fixed test network above programmatically; production data enters exclusively via `network-maintenance`. | Keeps automated tests deterministic and isolated from manual DB fixtures. | Accepted 2026-12-03 (as proposed) |
| `NC-Q1` | Open Question | Should by-stop consultation (`FR-NET-02.1`, `GET /api/v1/stops/{stopId}/trips`) be included in v1? Proposed: **Yes** — `SRC-02` explicitly requires consulting *"stops, schedules, and scheduled trips"*. | Confirming keeps scope aligned with `SRC-02` before SQL work begins. | Accepted 2026-12-03: by-stop consultation included |
| `NC-Q2` | Open Question | How should consultation handle past dates before `history-reporting` (`FR-HIS-03`) schedule versioning lands? Proposed: accept any valid calendar date and return matching effective schedule (or empty list if none existed before `EffectiveFrom`), **never** returning `400` for valid past dates so `FR-NET-02` does not conflict with `FR-HIS-03`. | Reconciles consultation with `history-reporting` (`FR-HIS-03`) without breaking valid date contracts. | Accepted 2026-12-03: any valid calendar date accepted, past dates included |
