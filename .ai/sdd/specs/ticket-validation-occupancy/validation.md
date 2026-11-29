# Validation — `ticket-validation-occupancy` (`metro-core`, PL7 Working Baseline)

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Status:** Specification reviewed (PL6); **implementation and executable tests pending (PL7 Parts 2–4)**.

## Scope and Traceability

Target acceptance scenarios for PL7 implementation: `VAL-S1` through `VAL-S4`.

| Requirement / Scenario | Task | Code Location | Test Identifier | Final Result |
| --- | --- | --- | --- | :---: |
| `FR-VAL-01`, `FR-VAL-02`, `FR-OCC-01` (`VAL-S1`) | `VAL-T01..05` | Pending (`ValidateTicketHandler`, `TripOccupancy`) | `VAL_S1_ValidTicket_ConsumesJourneyAndIncrementsOccupancy` (planned) | **Not run (pending implementation)** |
| `FR-VAL-04` (`VAL-S2`) | `VAL-T01`, `VAL-T03`, `VAL-T04` | Pending (`UX_Validation_Ticket_Trip_Date`) | `VAL_S2_DuplicateValidationSameTrip_IsIdempotent` (planned) | **Not run (pending implementation)** |
| `FR-VAL-03` (`VAL-S3`) | `VAL-T01`, `VAL-T04` | Pending (`ValidateTicketHandler`) | `VAL_S3_AllFourConditions_ReturnExactReasonCodes` (planned) | **Not run (pending implementation)** |
| `FR-OCC-02`, `FR-OCC-03` (`VAL-S4`) | `VAL-T02`, `VAL-T05` | Pending (`OccupancyLevelCalculator`, `OccupancyController`) | `VAL_S4_OccupancyVisibility_DiffersByRole` (planned) | **Not run (pending implementation)** |

## Execution Evidence

Working directory: `metro-core` repository root (`Metro.sln`, .NET 10 SDK).

- **Initial Red baseline:** *Pending execution in PL7 Part 2 (`VAL-T01`)*.
- **Final Green command:** *Not yet executed*.

## AI Assistance and Human Decisions

- **Tool/model:** Antigravity agent (PL6 SDD specification generation + PL7 baseline setup).
- **Human decision:** Separated `ValidationAttemptLog` from `ValidationRecord` so `FR-VAL-03` ("record no validation") and `FR-HIS-01` ("accepted and rejected counts") remain consistent.

## Limitations and Reflection

- Feature awaits TDD implementation starting from `VAL-T01`.
