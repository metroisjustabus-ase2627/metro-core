# Specification Review — `network-maintenance` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `.ai/steering/*`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Soft vs hard deletion of stops/lines:** Hard-deleting a stop or line would break foreign keys on historical trips, disruptions, and validations (`FR-HIS-02`, `FR-HIS-03`). | AI | **Accept** — team sign-off 2026-12-03 | Specified soft deactivation (`IsActive = false`, `OPS-D1`) matching `FR-OPS-01` ("deactivate stops and lines"). |
| **F2 — Ambiguity on equal consecutive stop times (`FR-OPS-03`):** Statement says times must increase along the line; unclear whether `>=` (0-minute segment) is permitted. | AI | **Accept** — team sign-off 2026-12-03 | Specified strictly increasing times (`t[i] > t[i-1]`, `OPS-D2`) matching `FR-OPS-03` ("times do not increase along the line"). |
| **F3 — Unresolved `OPS-A1` (`DefaultCapacity` when omitted) and `NC-D2` (`A-01` holiday alignment):** Initial draft marked zero tasks blocked even though `OPS-A1` was open and `FR-OPS-02` hardcoded `Weekday/Saturday/Sunday` without referencing `A-01`/`NC-D2`. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 (`OPS-A1`, `NC-D2` accepted) | Explicitly linked `NC-D2`/`A-01` in `requirements.md` and marked `OPS-T02` and `OPS-T04` as `Blocked` until the team confirms both decisions. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-01`, `SRC-08`, `OPS-D1` | `FR-OPS-01` | `Stop`, `Line`, `LineStop`, `CreateLineCommand`, `Deactivate*Command`, `StopsController`, `LinesController` | `OPS-T01`, `OPS-T02`, `OPS-T03`, `OPS-T04`, `OPS-T05` | Staff creates 5-stop ordered line (`OPS-S1`); deactivation sets `IsActive = false` |
| `SRC-01`, `SRC-08`, `A-01`, `A-04`, `NC-D2` | `FR-OPS-02` | `Schedule`, `ScheduledTripTemplate`, `TripStopTime`, `UpsertScheduleCommand`, `SchedulesController` | `OPS-T01`, `OPS-T02`, `OPS-T03`, `OPS-T04`, `OPS-T05` | Trips stored per `ServiceDayType` appear on matching calendar dates (`OPS-S3`) |
| `SRC-01`, `OPS-D2` | `FR-OPS-03` | `CreateLineCommandValidator`, `UpsertScheduleCommandValidator`, domain invariants | `OPS-T01`, `OPS-T04` | `<2` distinct stops or non-increasing times rejected with `400 Bad Request` citing field (`OPS-S2`, `OPS-S3`) |
| `SRC-06`, `A-03`, `OPS-A1` | `FR-OCC-04` | `Line.DefaultCapacity`, `ScheduledTripTemplate.CapacityOverride`, DB `CHECK > 0` | `OPS-T01`, `OPS-T02`, `OPS-T03`, `OPS-T04` | Trip override takes precedence over line default (`OPS-S4`) |
| `SRC-08`, `ADR-003` | `NFR-SEC-02` | `[Authorize("Staff")]` on `StopsController`, `LinesController`, `SchedulesController` | `OPS-T05` | Anonymous receives `401`; Passenger receives `403 Forbidden` (`OPS-S5`) |

## 3. Testability Challenge

Target requirement: **`FR-OPS-03`** (structural & temporal validation on network maintenance) — 3 acceptance scenarios without inventing business rules:

1. **Insufficient stops:** Submitting `CreateLineCommand` with 1 stop fails validation on `StopIds` and returns `400 Bad Request` without calling `IUnityOfWork.Commit()`.
2. **Duplicate stop on same line:** Submitting `CreateLineCommand` with `[S1, S1]` fails distinct-stop validation and returns `400 Bad Request`.
3. **Non-increasing trip times:** Submitting `UpsertScheduleCommand` where stop 3 time (`09:10`) is earlier than or equal to stop 2 time (`09:15`) fails validation on `StopTimes` and returns `400 Bad Request`.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/network-maintenance/` against SDD/TDD standards and `docs/spec/requirements.md` v2; add User Stories/quotes/I/O context and design alternatives, cross-link `NC-D2`/`A-01`, and mark tasks blocked by `OPS-A1` and `NC-D2`."*
- **Review findings & human decision status:** Corrected premature `Reviewed` status to `Draft — AI-reviewed, pending team sign-off` and marked `OPS-T02`/`OPS-T04` blocked until human team confirmation. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
