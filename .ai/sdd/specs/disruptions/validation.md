# Validation — `disruptions`

- **Feature folder:** `.ai/sdd/specs/disruptions/`
- **Status:** Specification drafted & AI-reviewed (team sign-off 2026-12-03; see `.ai/sdd/decision-log.md`); **implementation and executable tests not yet started (TDD baseline)**.

## Scope and traceability

Selected complete scenario(s) for implementation: `DIS-S1` through `DIS-S6` (minimum first target: `DIS-S3` and `DIS-S4` — delay validation/overlay and atomic close + outbox commit).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-DIS-01` (`DIS-S1`) | `DIS-T01..04`, `DIS-T06` | Not implemented yet (`Metro.Application/Disruptions/`, `DisruptionsController`) | `DIS_S1_CreateDisruptions_AllScopesPersist` (planned) | **Not run** |
| `FR-NET-04` (`DIS-S2`) | `DIS-T01`, `DIS-T02`, `DIS-T05` | Not implemented yet (`DisruptionOverlayService`) | `DIS_S2_CancelledTripAndDivertedStops_MarkedInConsultation` (planned) | **Not run** |
| `FR-DIS-03` (`DIS-S3`) | `DIS-T01`, `DIS-T04`, `DIS-T05` | Not implemented yet (`CreateDisruptionCommandValidator`, `DisruptionOverlayService`) | `DIS_S3_DelayDisruption_ValidatesAndShiftsTimes` (planned) | **Not run** |
| `FR-DIS-02`, `FR-OPS-04` (`DIS-S4`, `DIS-S5`) | `DIS-T04`, `DIS-T06`, `DIS-T07` | Not implemented yet (`CloseDisruptionHandler`, `OutboxMessage`, `UpsertScheduleHandler`) | `DIS_S4_CloseDisruption_HidesAndEmitsOutbox`, `DIS_S5_ScheduleChange_EmitsNetworkChanged` (planned) | **Not run** |
| `NFR-SEC-02` (`DIS-S6`) | `DIS-T06` | Not implemented yet (`DisruptionsController`) | `DIS_S6_PassengerMutatingDisruptions_Returns403` (planned) | **Not run** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK, Testcontainers PostgreSQL 16).

- Initial command: *Not run — team sign-off done 2026-12-03; awaiting creation of `DIS-T01` failing baseline tests.*
  Result: No `Disruptions` module exists in `src/` yet; no tests executed.
- Final command(s): *Not run.*
  Result: Pending TDD implementation and test execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) aligned `validation.md` to the standard validation evidence structure and reflected `Q-03`/`Q-04` blockers accurately.
- Human review and significant decision(s): Team sign-off 2026-12-03: `DIS-D1`, `DIS-D2`, `Q-03`, and `Q-04` accepted as proposed (`.ai/sdd/decision-log.md`).
- Artifact refinements, if any: Added multi-stop `DisruptionAffectedStop`, UTC/`Europe/Lisbon` clarity, `DIS-S5`/`DIS-S6`, and `DIS-T07` blocked task.

## Limitations and reflection

- Feature is at the pre-implementation validation-baseline stage; core CRUD/overlay tasks can start after team specification sign-off while `DIS-T07` was blocked until the 2026-12-03 sign-off by `Q-03` and `Q-04`.
