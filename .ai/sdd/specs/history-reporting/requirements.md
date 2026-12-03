# Feature Specification — `history-reporting` (`metro-core` + `Metro.Notifications`)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-HIS-01`, `FR-HIS-02`, `FR-HIS-03`, `NFR-DATA-01`, `NFR-SEC-02`; open question `Q-02`)
- **Related ADRs:** `docs/adr/ADR-003-canonical-roles-and-authorization.md`, `docs/adr/ADR-004-vm-deployment-and-ci-cde-cd-separation.md`
- **Status:** Approved 2026-12-03 — team sign-off: proposals by Pepe and Daniel accepted by Filippo (majority of the team); see `.ai/sdd/decision-log.md`

## 1. Feature Description, User Stories, and Context

Provides operational staff (`Staff`) with period-based historical reporting over ticket usage, validation activity (`accepted` and `rejected` counts by reason), closed disruptions, issued tickets, and sent notifications, plus immutable effective-date schedule versioning (`FR-HIS-03`) and persistent data durability across container redeployments (`NFR-DATA-01`).

### User Stories
- **US-HIS-01:** As **Operational staff**, I want to query ticket usage and validation activity (accepted and rejected counts by reason) for a period filtered by line, trip, and ticket type, so that I can analyze ridership and validation failures.
- **US-HIS-02:** As **Operational staff**, I want to consult past disruptions, issued tickets, validations, and sent notifications by date period without data loss across redeployments, so that historical activity remains auditable.
- **US-HIS-03:** As **Operational staff**, I want schedule edits to preserve previous schedule versions for past dates, so that historical trips and validations always resolve to the timetable in force on that date.

### Supporting Project Statement Passages (`v1.1`, 2026-11-17)
- **Technical Description §5 (validation) [`SRC-05`]:** staff *"obtain information about ticket usage"*.
- **Technical Description §8 (operational staff) [`SRC-08`]:** operational staff reporting access.
- **Technical Description §9 (lifecycles) [`SRC-09`]:** *"Historical information may be relevant for understanding previous system activity"*.
- **Deployment and Infrastructure [`SRC-15`]:** *"persistent data"* across deployments.

### Actors, Inputs, Outputs, and External Dependencies
- **Actors:** `Operational staff` (`Staff` JWT required on every history endpoint); `Passenger` / anonymous callers (refused `403` / `401`).
- **Inputs:** Date range (`from`, `to` as `YYYY-MM-DD` with `from <= to`), optional filter IDs (`lineId`, `tripTemplateId`, `ticketTypeId`), pagination parameters (`page`, `pageSize`), `effectiveFrom` on schedule updates.
- **Outputs:** Aggregated validation reports (`AcceptedCount`, `RejectedCount`, `RejectedByReason`), paged lists of historical disruptions, issued tickets, and sent notifications (`200 OK`), errors (`400`, `401`, `403`).
- **External components / interfaces:** `metro-web` (staff reporting views over HTTP/JSON), `PostgreSQL 16` via Dapper read repositories (named Docker volumes `metro_dev_pgdata`, `metro_prod_pgdata`), and `Metro.Notifications` staff history endpoint (pending `Q-02`).

### Scope and Boundaries
- **In scope:** Validation & ticket usage reporting (`FR-HIS-01`), historical archive queries for disruptions/tickets/validations/notifications (`FR-HIS-02`), effective-date schedule versioning (`FR-HIS-03`), container-redeploy data durability (`NFR-DATA-01`), and `Staff`-only authorization (`NFR-SEC-02`).
- **Out of scope:** GDPR automated erasure/export workflows and purging schedules (`docs/spec/requirements.md` §7), passenger access to operational analytics (`NFR-SEC-02`).

## 2. Requirements (EARS + Origin, ISO/IEC/IEEE 29148)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-HIS-01` | While authenticated as `Staff`, the system shall let staff query ticket usage and validation activity for a valid date interval `[From, To]` (`From <= To`), optionally filtered by `LineId`, `TripTemplateId`, and `TicketTypeId`, returning exact `AcceptedCount`, `RejectedCount`, and a breakdown by rejection `ReasonCode`. If `From > To` or dates are malformed, then the system shall return `400 Bad Request`. | SRC-05 | S | Must |
| `FR-HIS-02` | The system shall retain closed disruptions, issued tickets, accepted/rejected validations, and dispatched notifications without purging them during the project, and let `Staff` query each category by date period `[From, To]`. | SRC-09 | S | Must |
| `FR-HIS-03` | When `Staff` updates a line's schedule effective from date `D`, the system shall close the prior active `Schedule` version (`EffectiveTo = D - 1 day`) and insert a new version (`EffectiveFrom = D`, `EffectiveTo = null`), so historical queries for dates `< D` continue resolving the schedule version in force on that date. | SRC-09 | D | Should |
| `NFR-DATA-01` | All historical records persisted in PostgreSQL shall survive container stops, restarts, and image redeployments via named Docker volumes (`metro_dev_pgdata`, `metro_prod_pgdata`) with zero record loss. | SRC-09, SRC-15 | S + T | Must |
| `NFR-SEC-02` | Every history and reporting endpoint (`/api/v1/staff/history/*`) shall require the `Staff` role; anonymous calls shall return `401 Unauthorized` and `Passenger` calls shall return `403 Forbidden`. | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: HIS-S1 — Staff queries validation activity filtered by line and period (FR-HIS-01)
  Given 4 accepted validations and 2 rejected validation attempts ("expired", "trip_cancelled") on Line L1 between 2026-11-01 and 2026-11-30
  And 3 accepted validations on Line L2 in the same period
  When Staff requests GET /api/v1/staff/history/validations?from=2026-11-01&to=2026-11-30&lineId={L1}
  Then the response is 200 OK with AcceptedCount = 4, RejectedCount = 2, and RejectedByReason = {"expired": 1, "trip_cancelled": 1}

Scenario: HIS-S2 — Closed disruption remains visible in staff history (FR-HIS-02)
  Given a disruption D1 created and closed in November 2026
  When Staff requests GET /api/v1/staff/history/disruptions?from=2026-11-01&to=2026-11-30
  Then the response is 200 OK containing D1 with Status = "Closed" and its ClosedAtUtc timestamp

Scenario: HIS-S3 — Schedule update preserves yesterday's schedule version (FR-HIS-03)
  Given ScheduleVersion V1 effective until 2026-11-29 (trip at 08:00) and ScheduleVersion V2 effective from 2026-11-30 (trip at 08:30)
  When Staff or consultation queries trips/validations for 2026-11-29
  Then the system resolves ScheduleVersion V1 (08:00), never V2

Scenario: HIS-S4 — Persistent records survive container redeployment (NFR-DATA-01)
  Given historical disruptions, tickets, and validations persisted in PostgreSQL
  When the API and database containers are stopped and recreated via docker compose up -d
  Then all historical counts and records queried before and after redeploy are identical

Scenario: HIS-S5 — Staff consults issued tickets and sent notifications history by period (FR-HIS-02, HIS-D2)
  Given 2 tickets issued and 3 notifications dispatched in November 2026
  When Staff calls GET /api/v1/staff/history/tickets?from=2026-11-01&to=2026-11-30 and GET /api/v1/staff/history/notifications?from=2026-11-01&to=2026-11-30
  Then the ticket history returns the 2 issued tickets with type/state snapshots
  And the notification history returns the 3 sent notifications with timestamps and channels

Scenario: HIS-S6 — Inverted date range returns 400 and non-staff callers are refused (FR-HIS-01, NFR-SEC-02)
  Given an authenticated Staff user and an authenticated Passenger user
  When Staff calls GET /api/v1/staff/history/validations?from=2026-11-30&to=2026-11-01
  Then the response is 400 Bad Request
  When Passenger calls any /api/v1/staff/history/* endpoint
  Then the response is 403 Forbidden (and anonymous calls return 401 Unauthorized)
```

## 4. Assumptions, Team Decisions, and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `HIS-D1` | Decision | Schedule versioning (`FR-HIS-03`) uses `(EffectiveFrom, EffectiveTo?)` date bounds on `Schedule` rather than overwriting `ScheduledTripTemplate` rows in place. | Aligns with `NC-D1` (computed trips) and preserves referential integrity for historical validations and occupancy. | Accepted 2026-12-03 (as proposed) |
| `HIS-D2` | Decision | Sent notification history (`FR-HIS-02`) is exposed by `Metro.Notifications` (`[Authorize("Staff")] GET /api/v1/staff/history/notifications`) so notification downtime still does not block core history (`NFR-AV-01`, `CON-ARC-02`). | Respects the independent database/process boundary of `Metro.Notifications` (contingent on `Q-02`). | Accepted 2026-12-03 (as proposed) |
| `HIS-D3` | Decision | List history queries enforce `From <= To`, maximum span `366` days per request, and explicit pagination (`page`, `pageSize <= 100`). | Prevents accidental unbounded full-table scans (`review.md` F3). | Accepted 2026-12-03 (as proposed) |
| `Q-02` | Cross-feature Open Question | Notification history endpoint host (`Metro.Notifications` vs `metro-core`) depends on team resolution of `Q-02`. | Prevents implementing the notification history route in the wrong service before `Q-02` is confirmed. | Accepted 2026-12-03: `Metro.Notifications` owns subscriptions and notifications |
