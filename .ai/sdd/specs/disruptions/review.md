# Specification Review — `disruptions` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Scope-target mismatch risk:** Statement defines 4 scopes (`Line`, `Stop`, `Trip`, `PeriodOnLine`), so validators could accidentally allow a `Stop`-scoped disruption with no stop targets. | AI | **Accept** — team sign-off 2026-12-03 | Added conditional FluentValidation rules per `DisruptionScope` and `Diversion` requiring valid targets (`FR-DIS-01`). |
| **F2 — `Q-03` and `Q-04` unresolved notification rules:** `docs/spec/requirements.md` §8.3 leaves open minor delay delta (`< 5` min) and future schedule-change horizon (`7` days). | AI | **Accept** — team sign-off 2026-12-03 (`Q-03`, `Q-04` accepted) | Core records `ChangeKind`/`DelayDeltaMinutes` in `OutboxMessage`; explicit task `DIS-T07` marked `Blocked` until team confirms `Q-03` and `Q-04`. |
| **F3 — Delay stacking vs precedence (`DIS-D2`):** Overlapping active `Delay` disruptions on a line and a trip were previously ambiguous in `design.md`. | AI | **Accept** — team sign-off 2026-12-03 | Documented precedence directly in `design.md` (`Trip` > `Stop` > `Line` > `PeriodOnLine`, `max()` on ties). |
| **F4 — Singular `TargetStopId` vs plural skipped stops (`FR-NET-04`) & timezone ambiguity (`A-04`):** Initial `design.md` had only singular `TargetStopId?`, contradicting *"skipped stops marked"* and `DisruptionChangedEventV1.StopIds[]`; `requirements.md` wrote `"UTC/local time interval"`; `DIS-S5` (`NetworkChanged`) and `NFR-SEC-02` were missing from scenarios/matrix. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Added `DisruptionAffectedStop` (`AffectedStopIds[]`), mandated ISO-8601 UTC storage evaluated in `Europe/Lisbon` (`A-04`), added `DIS-S5`/`DIS-S6`, and completed §2 Traceability Matrix. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-03`, `SRC-08`, `A-04` | `FR-DIS-01` | `Disruption`, `DisruptionAffectedStop`, `CreateDisruptionCommand`, `DisruptionsController.Create` | `DIS-T02..04`, `DIS-T06` | All 4 scopes created as `Active` with UTC interval and returned by `GET /api/v1/disruptions/active` (`DIS-S1`) |
| `SRC-03`, `SRC-09` | `FR-DIS-02` | `UpdateDisruptionCommand`, `CloseDisruptionCommand` (`409` on double-close) | `DIS-T04`, `DIS-T06` | Closed disruption excluded from `/active` while preserved in DB for history (`DIS-S4`) |
| `SRC-03`, `DIS-D2` | `FR-DIS-03` | `CreateDisruptionCommandValidator`, `DisruptionOverlayService` | `DIS-T01`, `DIS-T04`, `DIS-T05` | `Delay` requires `DelayMinutes > 0` and shifts expected stop times (`DIS-S3`) |
| `SRC-02`, `SRC-03`, `DIS-D1`, `DIS-D2` | `FR-NET-04` | `DisruptionOverlayService` inside `Network` query handlers | `DIS-T02`, `DIS-T05` | Cancelled trips marked `IsCancelled = true`; delays shifted; diverted stops marked `IsSkipped = true` (`DIS-S2`, `DIS-S3`) |
| `SRC-08`, `SRC-12`, `ADR-002`, `Q-03`, `Q-04` | `FR-OPS-04` | `OutboxMessage` (`DisruptionChanged`, `NetworkChanged`) written inside `IUnityOfWork` TX | `DIS-T02`, `DIS-T04`, `DIS-T06`, `DIS-T07` | Disruption & future-affecting network mutations atomically enqueue `OutboxMessage` (`DIS-S4`, `DIS-S5`) |
| `SRC-08`, `ADR-003`, `D-04` | `NFR-SEC-02` | `[Authorize("Staff")]` on write routes; `[AllowAnonymous]` on `GET /active` | `DIS-T06` | Anonymous write returns `401`; Passenger write returns `403` (`DIS-S6`) |

## 3. Testability Challenge

Target requirement: **`FR-DIS-03` / `FR-NET-04`** (delay validation and schedule adjustment) — 3 acceptance scenarios without inventing new business rules:

1. **Missing delay duration:** Posting a `Delay` disruption with `DelayMinutes = 0` or `null` returns `400 Bad Request` citing `DelayMinutes`.
2. **Valid delay shifts consultation times:** With a 10-minute active `Delay` on trip `T1` (scheduled `08:00`, `08:10`), `GET /api/v1/trips/{T1}/{date}` returns adjusted times `08:10` and `08:20`.
3. **Closed delay restores normal schedule:** After `POST /api/v1/disruptions/{id}/close`, consulting trip `T1` returns the original `08:00` and `08:10` times.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/disruptions/` against SDD/TDD standards and `docs/spec/requirements.md` v2; fix `TargetStopId` multi-stop mismatch, clarify UTC vs `Europe/Lisbon` timezone (`A-04`), move F3 precedence into `design.md`, add `DIS-S5`/`DIS-S6`, and mark `DIS-T07` blocked by `Q-03`/`Q-04`."*
- **Review findings & human decision status:** Corrected premature `Reviewed` claim to `Draft — AI-reviewed, pending team sign-off`; `DIS-D1`, `DIS-D2`, `Q-03`, and `Q-04` await human team confirmation. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
