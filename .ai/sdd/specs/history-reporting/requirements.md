# Feature Specification — `history-reporting` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Parent system spec:** `docs/spec/requirements.md` v2 (`FR-HIS-01`, `FR-HIS-02`, `FR-HIS-03`, `NFR-DATA-01`, `NFR-SEC-02`)
- **Related ADRs:** `docs/adr/ADR-003-canonical-roles-and-authorization.md`, `docs/adr/ADR-004-vm-deployment-and-ci-cde-cd-separation.md`
- **Status:** Reviewed (PL6)

## 1. Scope and Boundaries

Provides operational staff (`Staff`) with historical reporting over ticket usage, validation activity (`accepted` vs `rejected` counts), closed disruptions, issued tickets, and sent notifications, plus immutable schedule versioning (`FR-HIS-03`) and persistent data survival across container redeployments (`NFR-DATA-01`).

- **In scope:** Staff validation & ticket usage analytics by period with filters (`FR-HIS-01`), historical archive queries for disruptions/tickets/validations/notifications (`FR-HIS-02`), schedule versioning preserving past dates (`FR-HIS-03`), and volume-backed persistence verification (`NFR-DATA-01`).
- **Out of scope:** Automated purging/GDPR deletion workflows (`docs/spec/requirements.md` §7), passenger access to global operational reports (`NFR-SEC-02`).

## 2. Requirements (EARS + Origin)

| ID | Statement (EARS) | Source | Origin | Pri |
| --- | --- | --- | :---: | :---: |
| `FR-HIS-01` | While authenticated as `Staff`, the system shall let staff query ticket usage and validation activity for a date interval `[From, To]`, filterable by `LineId`, `TripTemplateId`, and `TicketTypeId`, returning both `AcceptedCount` and `RejectedCount` (broken down by rejection reason). | SRC-05 | S | Must |
| `FR-HIS-02` | The system shall retain closed disruptions, issued tickets, validation attempts/records, and dispatched notifications without purging them during the project, and let `Staff` consult them by period. | SRC-09 | S | Must |
| `FR-HIS-03` | When `Staff` updates a line's schedule, the system shall preserve the previous schedule version with an `EffectiveTo` date before the new version's `EffectiveFrom`, so historical trips and validations continue referencing the schedule in force at that date. | SRC-09 | D | Should |
| `NFR-DATA-01` | All historical records stored in PostgreSQL shall survive container stops, restarts, and image upgrades via named Docker volumes (`metro_dev_pgdata`, `metro_prod_pgdata`). | SRC-09, SRC-15 | S + T | Must |
| `NFR-SEC-02` | All history and reporting endpoints shall require `Staff` (`401` anonymous, `403` `Passenger`). | SRC-08 | D + T (ADR-003) | Must |

## 3. Acceptance Scenarios (Given / When / Then)

```gherkin
Scenario: HIS-S1 — Staff queries validation activity filtered by line and period (FR-HIS-01)
  Given 4 accepted validations and 2 rejected validation attempts on Line L1 between 2026-11-01 and 2026-11-30
  When Staff requests GET /api/v1/staff/history/validations?from=2026-11-01&to=2026-11-30&lineId={L1}
  Then the response is 200 OK with AcceptedCount = 4 and RejectedCount = 2

Scenario: HIS-S2 — Closed disruption remains visible in staff history (FR-HIS-02)
  Given a disruption D1 created and closed in November 2026
  When Staff requests GET /api/v1/staff/history/disruptions?from=2026-11-01&to=2026-11-30
  Then D1 is present in the response with Status = "Closed" and its ClosedAt timestamp

Scenario: HIS-S3 — Schedule update preserves yesterday's schedule version (FR-HIS-03)
  Given ScheduleVersion V1 effective until 2026-11-29 (trip at 08:00) and ScheduleVersion V2 effective from 2026-11-30 (trip at 08:30)
  When Staff queries trips/validations for 2026-11-29
  Then the system resolves ScheduleVersion V1 (08:00), never V2

Scenario: HIS-S4 — Persistent records survive container redeployment (NFR-DATA-01)
  Given historical disruptions and validations persisted in PostgreSQL
  When the API and database containers are recreated using docker compose up -d
  Then all historical records queried before and after redeploy are identical
```

## 4. Assumptions, Decisions and Open Questions

| ID | Type | Statement | Reason | Status |
| --- | --- | --- | --- | --- |
| `HIS-D1` | Decision | Schedule versioning (`FR-HIS-03`) uses `(EffectiveFrom, EffectiveTo?)` date bounds on `Schedule` rather than rewriting past `ScheduledTripTemplate` rows. | Aligns seamlessly with `NC-D1` (computed trips) and prevents historical validation/occupancy records from breaking foreign keys. | Proposed |
| `HIS-D2` | Decision | Notification history (`FR-HIS-02`) is queried from `Metro.Notifications` (via staff endpoint or aggregated in the staff UI) so notification failure still does not block core history (`NFR-AV-01`). | Respects the independent database/process boundary of `Metro.Notifications` (`CON-ARC-02`). | Proposed |
