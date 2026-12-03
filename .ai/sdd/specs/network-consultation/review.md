# Specification Review — `network-consultation` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `.ai/steering/*`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Missing `design.md` and `tasks.md`:** `network-consultation` originally contained only a draft `requirements.md`, leaving handlers, Dapper query contracts, and implementation tasks unspecified. | AI + Human | **Accept** | Completed `design.md`, `tasks.md`, `review.md`, `.status`, and working `validation.md` before implementation (`CON-PRC-04`). |
| **F2 — Ambiguity on inactive lines/stops (`FR-NET-01.1`):** `requirements.md` v2 did not state whether querying trips of a deactivated line returns an empty `200` list or `404`. | AI | **Accept** — team sign-off 2026-12-03 | Explicitly specified `404 Not Found` for missing or deactivated items (`FR-NET-03.1`, `NET-S5`), avoiding silent empty timetables for retired lines. |
| **F3 — Coupling risk with `disruptions` (`FR-NET-04`) and `occupancy` (`FR-OCC-03`):** Implementing disruption and occupancy logic inside `network-consultation` would block the base read model. | AI | **Accept** — team sign-off 2026-12-03 | Scoped `network-consultation` to `FR-NET-01..03` and `NFR-AV-01` while reserving nullable ViewModel fields for `disruptions` and `ticket-validation-occupancy`. |
| **F4 — Contradiction between `NC-Q2` ("past dates return 400") and `FR-HIS-03` (`history-reporting`):** Returning `400` on past dates conflicted with `history-reporting/design.md`, which updates `NetworkQueryRepository` to resolve past schedule versions. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Reconciled `NC-Q2` to accept valid calendar dates and align with `FR-HIS-03`; kept `NC-Q1`, `NC-Q2`, `NC-D1`, `NC-D2` explicitly blocking `NET-T02..T04`. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-01`, `SRC-02`, `D-04` | `FR-NET-01`, `FR-NET-01.1` | `ListLinesQuery`, `NetworkQueryRepository`, `LinesController.List` | `NET-T01`, `NET-T03`, `NET-T04`, `NET-T05` | `GET /api/v1/lines` returns active lines with stops in `OrderIndex` order without auth (`NET-S1`) |
| `SRC-01`, `SRC-02`, `A-01`, `A-04`, `NC-D2` | `FR-NET-02`, `FR-NET-02.2` | `ServiceDayResolver`, `GetLineTripsByDateQuery`, `LinesController.GetTrips` | `NET-T01`, `NET-T02`, `NET-T03`, `NET-T04`, `NET-T05` | Weekday vs Sunday date returns matching schedule trips ordered by departure (`NET-S2`) |
| `SRC-02`, `NC-Q1` | `FR-NET-02.1` | `GetStopTripsByDateQuery`, `StopsController.GetTrips` | `NET-T01`, `NET-T03`, `NET-T04`, `NET-T05` | Stop timetable merges trips across active lines ordered by arrival at that stop (`NET-S3`) |
| `SRC-02`, `NC-D1` | `FR-NET-03`, `FR-NET-03.1` | `GetScheduledTripDetailQuery`, FluentValidation date check, `TripsController` | `NET-T01`, `NET-T03`, `NET-T04`, `NET-T05` | Valid trip returns ordered stops+times (`NET-S4`); invalid date returns `400`; inactive/missing returns `404` (`NET-S5`) |
| `SRC-10` | `NFR-AV-01` | Dapper direct PostgreSQL read path (zero broker/notification dependency) | `NET-T06` | Consultation returns `200 OK` while RabbitMQ and `Metro.Notifications` are stopped (`NET-S6`) |

## 3. Testability Challenge

Target requirement: **`FR-NET-02` / `FR-NET-02.2`** (trips of a line on a selected calendar date) — 3 verifiable acceptance scenarios without inventing new business rules:

1. **Weekday schedule resolution:** Requesting `GET /api/v1/lines/{L1}/trips?date=2026-11-30` (Monday) returns the two `Weekday` trips (`08:00`, `09:00`) with stop times for `A`, `B`, `C`.
2. **Sunday schedule resolution:** Requesting `GET /api/v1/lines/{L1}/trips?date=2026-11-29` (Sunday) returns only the single `Sunday` trip (`10:00`).
3. **Invalid calendar date rejection (`FR-NET-03.1`):** Requesting `GET /api/v1/lines/{L1}/trips?date=2026-02-30` fails validation and returns `400 Bad Request` without querying the database.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/network-consultation/` against SDD/TDD standards and `docs/spec/requirements.md` v2; add User Stories/Context, alternatives in `design.md`, mark tasks blocked by unresolved decisions (`NC-D1`, `NC-D2`, `NC-Q1`, `NC-Q2`), and resolve `NC-Q2` vs `FR-HIS-03` conflict."*
- **Review findings & human decision status:** Initial draft prematurely claimed `Reviewed (confirmed)` while `NC-Q1`/`NC-Q2`/`NC-D1`/`NC-D2` remained open; corrected to `Draft — AI-reviewed, pending team sign-off` with explicit `Blocked` task markers until a human team member confirms the decisions. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
