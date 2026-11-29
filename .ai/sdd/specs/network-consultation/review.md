# Specification Review — `network-consultation` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `.ai/steering/*`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Missing `design.md` and `tasks.md`:** `network-consultation` only had a draft `requirements.md`, leaving handlers, Dapper query contracts, and PL7 tasks unspecified before coding. | Human + AI | **Accept** | Completed `design.md`, `tasks.md`, `review.md`, and working `validation.md` before implementation (`CON-PRC-04`). |
| **F2 — Ambiguity on inactive lines/stops (`FR-NET-01.1`):** `requirements.md` v2 did not state whether querying trips of a deactivated line returns an empty list (`200`) or `404`. | AI | **Accept** | Explicitly specified `404 Not Found` for missing or deactivated items (`FR-NET-03.1`, scenario `NET-S5`), preventing silent empty responses for retired lines. |
| **F3 — Coupling risk with `disruptions` (`FR-NET-04`) and `occupancy` (`FR-OCC-03`):** Including disruption calculation inside `network-consultation` would block this read model until `disruptions` is finished. | AI | **Accept** | Scoped `network-consultation` strictly to `FR-NET-01..03` while reserving extensible ViewModel fields for `disruptions` and `ticket-validation-occupancy`. |
| **F4 — Open question `NC-Q1` (by-stop query) & `NC-Q2` (past dates):** Needed clarity before Dapper SQL implementation. | Human + AI | **Accept (`NC-Q1`), Defer (`NC-Q2` to `history-reporting`)** | Keep `GET /api/v1/stops/{stopId}/trips` in scope (`SRC-02` explicitly mentions stops); `FR-HIS-03` governs historical schedule versions on past dates. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-01`, `SRC-02`, `D-04` | `FR-NET-01`, `FR-NET-01.1` | `ListLinesQuery`, `NetworkQueryRepository`, `LinesController.List` | `NET-T03`, `NET-T04`, `NET-T05` | `GET /api/v1/lines` returns active lines with stops in `OrderIndex` order without auth (`NET-S1`) |
| `SRC-01`, `SRC-02`, `A-01`, `NC-D2` | `FR-NET-02`, `FR-NET-02.2` | `ServiceDayResolver`, `GetLineTripsByDateQuery` | `NET-T02`, `NET-T03`, `NET-T04` | Weekday vs Sunday date returns matching schedule trips ordered by departure (`NET-S2`) |
| `SRC-02` | `FR-NET-02.1` | `GetStopTripsByDateQuery`, `StopsController.GetTrips` | `NET-T03`, `NET-T04`, `NET-T05` | Stop timetable merges trips across all active lines ordered by arrival at that stop (`NET-S3`) |
| `SRC-02`, `NC-D1` | `FR-NET-03`, `FR-NET-03.1` | `GetScheduledTripDetailQuery`, FluentValidation date check, `TripsController` | `NET-T03`, `NET-T05` | Valid trip returns ordered stops+times (`NET-S4`); invalid date returns `400`; inactive/missing returns `404` (`NET-S5`) |
| `SRC-10` | `NFR-AV-01` | Dapper direct PostgreSQL read path (no broker/notification dependency) | `NET-T06` | Consultation returns `200 OK` while RabbitMQ and `Metro.Notifications` are down |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`FR-NET-02` / `FR-NET-02.2`** (trips of a line on a selected calendar date) — 3 verifiable acceptance scenarios without inventing new business rules:

1. **Weekday schedule resolution:** Requesting `GET /api/v1/lines/{L1}/trips?date=2026-11-30` (Monday) returns the two `Weekday` trips (`08:00`, `09:00`) with stop times for `A`, `B`, `C`.
2. **Sunday schedule resolution:** Requesting `GET /api/v1/lines/{L1}/trips?date=2026-11-29` (Sunday) returns only the single `Sunday` trip (`10:00`).
3. **Invalid calendar date rejection (`FR-NET-03.1`):** Requesting `GET /api/v1/lines/{L1}/trips?date=2026-02-30` fails validation and returns `400 Bad Request` without querying the database.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md` and `PL6` Part 5 structure.
- **Human review:** Verified Dapper read-path compliance (`.ai/steering/principles.md` #5), anonymous access (`D-04`), and separation from `disruptions` (`FR-NET-04`).
