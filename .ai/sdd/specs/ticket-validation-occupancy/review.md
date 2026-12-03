# Specification Review — `ticket-validation-occupancy` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Lost-update concurrency bug on `TripOccupancy`:** Naive EF Core read-modify-write on `OccupancyCount` drops counts under concurrent validations (`FR-OCC-01`), and the initial design mixed unused `RowVersion` with atomic SQL upsert. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Standardized on atomic PostgreSQL SQL `INSERT ... ON CONFLICT DO UPDATE SET OccupancyCount = OccupancyCount + 1` inside the same UoW transaction and removed unused `RowVersion` ambiguity. |
| **F2 — Rejected attempts vs accepted validations (`FR-VAL-03` vs `FR-HIS-01`) & `unknown_ticket` FK bug:** Initial design said *"writes `ValidationAttemptLog` (if ticket/trip valid)"*, which would silently drop `unknown_ticket` rejected counts required by `FR-HIS-01`. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Separated `ValidationRecord` (accepted only) from `ValidationAttemptLog` storing raw non-FK `SubmittedTicketId` / `SubmittedTripTemplateId` (`VAL-D3`) so all 5 rejection codes are audited. |
| **F3 — Validation behavior at `100%` capacity (`VAL-D1`) & validator auth (`VAL-D2`):** Statement leaves open full-bus boarding and simulated validator authentication; `NFR-SEC-02` was also missing from `requirements.md` §2 and the traceability matrix. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Kept strictly the 4 stated rejection conditions (`AvailableCapacity` clamped `>= 0` per `FR-OCC-02`), proposed `[Authorize("Staff")]` (`VAL-D2`), and added `NFR-SEC-02` row + `VAL-S5`. |
| **F4 — `VAL-S3` 4-vs-5 wording, unlimited ticket decrement clarity, and `Q-01` blocked task:** `VAL-S3` titled `"All 4 rejection conditions"` then tested 5 codes; `FR-VAL-02` did not explicitly state unlimited tickets skip decrement; `Q-01` had no `Blocked` task. | AI (Gemini 2.5 Pro) | **Proposed: accept / Defer (`Q-01`)** | Fixed `VAL-S3` wording (4 acceptance conditions -> 5 rejection codes), clarified unlimited tickets in `FR-VAL-02`, and added `VAL-T06` marked `Blocked` by `Q-01` explicitly. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-05`, `D-02`, `Q-01` | `FR-VAL-01`, `FR-VAL-02` | `ValidateTicketCommand`, `ValidateTicketHandler`, `ValidationRecord` | `VAL-T01..05`, `VAL-T06` | All 4 conditions checked; accepted validation records 1 validation and decrements limited ticket (`VAL-S1`); unlimited skips decrement |
| `SRC-05`, `VAL-D3` | `FR-VAL-03` | `ValidationAttemptLog` (raw non-FK IDs), exact `ReasonCode` mapping | `VAL-T01`, `VAL-T03`, `VAL-T04` | All 5 rejection codes logged and returned with zero occupancy/journey change (`VAL-S3`) |
| `SRC-10`, `D-03`, `ADR-002` | `FR-VAL-04` | `UX_Validation_Ticket_Trip_Date` + TX rollback on SQLSTATE `23505` | `VAL-T03`, `VAL-T04` | 3 sequential/concurrent duplicates yield 1 validation, 1 journey consumed, occupancy +1 (`VAL-S2`) |
| `SRC-06` | `FR-OCC-01` | Atomic SQL upsert on `TripOccupancy` inside validation TX | `VAL-T03`, `VAL-T04` | 3 distinct accepted validations produce occupancy = 3 (`VAL-S1`) |
| `SRC-06`, `D-05`, `VAL-D1` | `FR-OCC-02`, `FR-OCC-03` | `GetTripOccupancyForStaffQuery`, `OccupancyLevelCalculator` | `VAL-T02`, `VAL-T05` | Staff sees exact counts (clamped `>= 0`); passengers see `Low`/`Medium`/`High`/`Full` (`VAL-S4`) |
| `SRC-08`, `ADR-003`, `VAL-D2` | `NFR-SEC-02` | `[Authorize("Staff")]` on `ValidationsController` & `OccupancyController` | `VAL-T05` | Anonymous returns `401`; Passenger returns `403 Forbidden` (`VAL-S5`) |

## 3. Testability Challenge

Target requirement: **`FR-VAL-01` / `FR-VAL-04`** (validation acceptance & duplicate protection) — 3 acceptance scenarios without inventing new business rules:

1. **Rejected due to cancelled trip (`FR-VAL-01`):** Submitting an `Active` 10-journey ticket on a trip with an active `Cancellation` disruption returns `Accepted = false, ReasonCode = "trip_cancelled"` and leaves `RemainingJourneys = 10`.
2. **Duplicate submission idempotency (`FR-VAL-04`):** Submitting the same valid ticket twice for the same `(TripTemplateId, TripDate)` decrements `RemainingJourneys` only once and increments `TripOccupancy` only once.
3. **Same ticket valid on different trips:** Submitting the same multi-journey ticket on trip `T1` (`08:00`) and then trip `T2` (`10:00`) records 2 validations and consumes 2 journeys.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/ticket-validation-occupancy/` against SDD/TDD standards and `tickets`; fix `unknown_ticket` logging FK bug (`VAL-D3`), remove `RowVersion`/upsert ambiguity, clarify unlimited tickets, fix `VAL-S3` 4-vs-5 wording, add `NFR-SEC-02` + `VAL-S5`, and mark `VAL-T06` unblocked 2026-12-03 (`Q-01` accepted)."*
- **Review findings & human decision status:** Corrected premature `Reviewed` claim to `Draft — AI-reviewed, pending team sign-off`; `VAL-D1`, `VAL-D2`, `VAL-D3`, and `Q-01` await human team confirmation. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
