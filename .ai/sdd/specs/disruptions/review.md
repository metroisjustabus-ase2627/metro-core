# Specification Review — `disruptions` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Scope-target mismatch risk:** Statement defines 4 scopes (`Line`, `Stop`, `Trip`, `PeriodOnLine`), so a command validator could accidentally allow a `Stop`-scoped disruption with `TargetStopId = null`. | AI | **Accept** | Added strict conditional FluentValidation rules per `DisruptionScope` and documented `PeriodOnLine` requiring `TargetLineId` + time interval (`FR-DIS-01`). |
| **F2 — `Q-03` and `Q-04` notification thresholds unresolved:** `docs/spec/requirements.md` §8.3 leaves open whether minor delay updates (`< 5` min) or schedule edits `> 7` days ahead trigger notifications. | Human + AI | **Defer (bounded)** | `metro-core` records rich event payloads (`ChangeKind`, `DelayDeltaMinutes`, affected dates) in `OutboxMessage` so `Metro.Notifications` applies the confirmed threshold without changing core schema. |
| **F3 — Delay stacking vs overriding:** Multiple overlapping active `Delay` disruptions on a line and a trip could ambiguously add or override delays. | AI | **Accept** | Document explicit precedence in `DisruptionOverlayService`: most specific scope (`Trip` > `Stop` > `Line` > `PeriodOnLine`), taking maximum delay when same scope overlaps. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-03`, `SRC-08` | `FR-DIS-01` | `Disruption`, `CreateDisruptionCommand`, `DisruptionsController.Create` | `DIS-T02..04`, `DIS-T06` | All 4 scopes created as `Active` and returned by `GET /api/v1/disruptions/active` (`DIS-S1`) |
| `SRC-03`, `SRC-09` | `FR-DIS-02` | `UpdateDisruptionCommand`, `CloseDisruptionCommand` | `DIS-T04`, `DIS-T06` | Closed disruption excluded from `/active` while preserved in DB for history (`DIS-S4`) |
| `SRC-03` | `FR-DIS-03` | `CreateDisruptionCommandValidator`, `DisruptionOverlayService` | `DIS-T01`, `DIS-T04`, `DIS-T05` | `Delay` requires `DelayMinutes > 0` and shifts expected stop times (`DIS-S3`) |
| `SRC-02`, `SRC-03`, `DIS-D1` | `FR-NET-04` | `DisruptionOverlayService` inside `Network` query handlers | `DIS-T05` | Cancelled trips marked `IsCancelled = true`; delayed times shifted (`DIS-S2`, `DIS-S3`) |
| `SRC-08`, `SRC-12`, `ADR-002` | `FR-OPS-04` | `OutboxMessage` written inside `IUnityOfWork` transaction | `DIS-T02`, `DIS-T04`, `DIS-T06` | Disruption & network mutations atomically enqueue `OutboxMessage` (`DIS-S4`) |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`FR-DIS-03` / `FR-NET-04`** (delay validation and schedule adjustment) — 3 acceptance scenarios without inventing new business rules:

1. **Missing delay duration:** Posting a `Delay` disruption with `DelayMinutes = 0` or `null` returns `400 Bad Request` citing `DelayMinutes`.
2. **Valid delay shifts consultation times:** With a 10-minute active `Delay` on trip `T1` (scheduled `08:00`, `08:10`), `GET /api/v1/trips/{T1}/{date}` returns adjusted times `08:10` and `08:20`.
3. **Closed delay restores normal schedule:** After `POST /api/v1/disruptions/{id}/close`, consulting trip `T1` returns the original `08:00` and `08:10` times.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md`.
- **Human review:** Checked alignment with `ADR-002` Transactional Outbox and ensured open questions `Q-03` and `Q-04` remain explicitly flagged rather than silently assumed.
