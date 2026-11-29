# Specification Review — `ticket-validation-occupancy` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Lost-update concurrency bug on `TripOccupancy`:** A naive EF Core read-modify-write on `OccupancyCount` drops counts when two validations happen simultaneously (`FR-OCC-01`). | AI | **Accept** | Designed atomic SQL `OccupancyCount = OccupancyCount + 1` inside the same UoW transaction (`design.md` §3). |
| **F2 — Rejected attempts vs accepted validations (`FR-VAL-03` vs `FR-HIS-01`):** `FR-VAL-03` says *"record no validation"*, while `FR-HIS-01` requires staff history of *"accepted and rejected counts"*. | Human + AI | **Accept** | Separated `ValidationRecord` (accepted only, counts toward occupancy and `FR-VAL-04` uniqueness) from `ValidationAttemptLog` (audit log for `FR-HIS-01`). |
| **F3 — Validation behavior when bus is at `100%` capacity (`VAL-D1`):** Unclear whether a full bus should reject boarding or still allow validation with `AvailableCapacity` clamped at `0`. | AI | **Accept (`VAL-D1` proposed)** | Kept strictly the 4 stated rejection conditions in `FR-VAL-01` and clamped `AvailableCapacity = max(0, Capacity - Occupancy)` per `FR-OCC-02` acceptance outcome. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-05`, `D-02` | `FR-VAL-01`, `FR-VAL-02` | `ValidateTicketCommand`, `ValidateTicketHandler`, `ValidationRecord` | `VAL-T01..05` | All 4 validity conditions verified; accepted validation consumes 1 journey (`VAL-S1`) |
| `SRC-05` | `FR-VAL-03` | `ValidationAttemptLog`, structured rejection reason codes | `VAL-T01`, `VAL-T04` | All 5 rejection reasons return exact code with zero occupancy/journey change (`VAL-S3`) |
| `SRC-10`, `D-03`, `ADR-002` | `FR-VAL-04` | `UX_Validation_Ticket_Trip_Date` + TX rollback on `23505` | `VAL-T03`, `VAL-T04` | 3 duplicate submissions yield 1 validation, 1 journey consumed, occupancy +1 (`VAL-S2`) |
| `SRC-06` | `FR-OCC-01` | Atomic SQL upsert on `TripOccupancy` inside validation TX | `VAL-T03`, `VAL-T04` | 3 distinct accepted validations produce occupancy = 3 (`VAL-S1`) |
| `SRC-06`, `D-05` | `FR-OCC-02`, `FR-OCC-03` | `GetTripOccupancyForStaffQuery`, `OccupancyLevelCalculator` | `VAL-T02`, `VAL-T05` | Staff sees exact numbers; passengers see `Low`/`Medium`/`High`/`Full` (`VAL-S4`) |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`FR-VAL-01` / `FR-VAL-04`** (validation acceptance & duplicate protection) — 3 acceptance scenarios without inventing new business rules:

1. **Rejected due to cancelled trip (`FR-VAL-01`):** Submitting an `Active` 10-journey ticket on a trip with an active `Cancellation` disruption returns `Accepted = false, ReasonCode = "trip_cancelled"` and leaves `RemainingJourneys = 10`.
2. **Duplicate submission idempotency (`FR-VAL-04`):** Submitting the same valid ticket twice for the same `(TripTemplateId, TripDate)` decrements `RemainingJourneys` only once and increments `TripOccupancy` only once.
3. **Same ticket valid on different trips:** Submitting the same multi-journey ticket on trip `T1` (`08:00`) and then trip `T2` (`10:00`) records 2 validations and consumes 2 journeys.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md`.
- **Human review:** Resolved the `FR-VAL-03` vs `FR-HIS-01` log/validation distinction and enforced atomic occupancy increments against concurrency races.
