# Specification Review — `network-maintenance` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `.ai/steering/*`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Soft vs hard deletion of stops/lines:** Hard-deleting a stop or line would break foreign keys on historical trips, disruptions, and validations (`FR-HIS-02`, `FR-HIS-03`). | AI | **Accept** | Enforced soft deactivation (`IsActive = false`, decision `OPS-D1`) matching `FR-OPS-01` ("deactivate stops and lines"). |
| **F2 — Ambiguity on equal consecutive stop times (`FR-OPS-03`):** Statement says times must increase along the line; unclear if `>=` (0-minute segment) is allowed. | AI | **Accept** | Enforced strictly increasing times (`t[i] > t[i-1]`) per `FR-OPS-03` wording ("times do not increase along the line") and `OPS-S3`. |
| **F3 — Missing `DefaultCapacity` handling when omitted:** `FR-OCC-04` requires line default capacity and per-trip override without stating whether capacity is required at creation. | Human + AI | **Defer / Flagged (`OPS-A1`)** | Proposed requiring `DefaultCapacity > 0` on line creation so every scheduled trip has deterministic capacity (`FR-OCC-02`). |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-01`, `SRC-08`, `OPS-D1` | `FR-OPS-01` | `Stop`, `Line`, `LineStop`, `CreateLineCommand`, `StopsController`, `LinesController` | `OPS-T02..05` | Staff creates 5-stop line and sees ordered stops (`OPS-S1`); deactivation hides from public consultation |
| `SRC-01`, `SRC-08` | `FR-OPS-02` | `Schedule`, `ScheduledTripTemplate`, `UpsertScheduleCommand`, `SchedulesController` | `OPS-T02..05` | Trips stored per `ServiceDayType` appear on matching calendar dates (`OPS-S3`) |
| `SRC-01` | `FR-OPS-03` | `CreateLineCommandValidator`, `UpsertScheduleCommandValidator` | `OPS-T01`, `OPS-T04` | `<2` stops or non-increasing stop times rejected with `400 Bad Request` naming field (`OPS-S2`, `OPS-S3`) |
| `SRC-06`, `A-03` | `FR-OCC-04` | `Line.DefaultCapacity`, `ScheduledTripTemplate.CapacityOverride` | `OPS-T02..04` | Trip override takes precedence over line default (`OPS-S4`) |
| `SRC-08`, `ADR-003` | `NFR-SEC-02` | `[Authorize("Staff")]` on all mutating network controllers | `OPS-T05` | Anonymous receives `401`; Passenger receives `403 Forbidden` (`OPS-S5`) |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`FR-OPS-03`** (structural & temporal validation on network maintenance) — 3 acceptance scenarios without inventing business rules:

1. **Insufficient stops:** Submitting `CreateLineCommand` with 1 stop fails validation on `StopIds` and returns `400` without calling `IUnityOfWork.Commit()`.
2. **Duplicate stop on same line:** Submitting `CreateLineCommand` with `[S1, S1]` fails distinct-stop validation and returns `400`.
3. **Non-increasing trip times:** Submitting `UpsertScheduleCommand` where stop 3 time (`09:10`) is earlier than or equal to stop 2 time (`09:15`) fails validation on `StopTimes` and returns `400`.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md`.
- **Human review:** Confirmed soft deactivation (`OPS-D1`), Clean Architecture EF Core write-path compliance, and `Staff`-only authorization (`ADR-003`).
