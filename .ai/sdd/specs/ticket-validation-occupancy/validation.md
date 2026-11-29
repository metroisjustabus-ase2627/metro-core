# Validation — `ticket-validation-occupancy`

- **Feature folder:** `.ai/sdd/specs/ticket-validation-occupancy/`
- **Status:** Specification drafted & AI-reviewed (pending team sign-off); **implementation and executable tests not yet started (TDD baseline)**.

## Scope and traceability

Selected complete scenario(s) for implementation: `VAL-S1` through `VAL-S5` (minimum first target: `VAL-S1` and `VAL-S2` — accepted validation with atomic occupancy increment and duplicate-validation idempotency).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-VAL-01`, `FR-VAL-02`, `FR-OCC-01` (`VAL-S1`) | `VAL-T01..05`, `VAL-T06` (Blocked) | Not implemented yet (`ValidateTicketHandler`, `TripOccupancy`) | `VAL_S1_ValidTicket_ConsumesJourneyAndIncrementsOccupancy` (planned) | **Not run** (`VAL-T06` **Blocked** by `Q-01`) |
| `FR-VAL-04` (`VAL-S2`) | `VAL-T01`, `VAL-T03`, `VAL-T04` | Not implemented yet (`UX_Validation_Ticket_Trip_Date`) | `VAL_S2_DuplicateValidationSameTrip_IsIdempotent` (planned) | **Not run** |
| `FR-VAL-03` (`VAL-S3`) | `VAL-T01`, `VAL-T03`, `VAL-T04` | Not implemented yet (`ValidateTicketHandler`, `ValidationAttemptLog`) | `VAL_S3_AllFiveReasonCodes_LoggedAndRejected` (planned) | **Not run** |
| `FR-OCC-02`, `FR-OCC-03` (`VAL-S4`) | `VAL-T02`, `VAL-T05` | Not implemented yet (`OccupancyLevelCalculator`, `OccupancyController`) | `VAL_S4_OccupancyVisibility_DiffersByRole` (planned) | **Not run** |
| `NFR-SEC-02` (`VAL-S5`) | `VAL-T05` | Not implemented yet (`ValidationsController`, `OccupancyController`) | `VAL_S5_PassengerCallingStaffValidationOrOccupancy_Returns403` (planned) | **Not run** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK, Testcontainers PostgreSQL 16).

- Initial command: *Not run — pending team sign-off on specification artifacts and creation of `VAL-T01` failing baseline tests.*
  Result: No `Validations` or `Occupancy` modules exist in `src/` yet; no tests executed.
- Final command(s): *Not run.*
  Result: Pending TDD implementation and test execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) aligned `validation.md` to the standard validation evidence structure and surfaced `Q-01` blocker (`VAL-T06`).
- Human review and significant decision(s): Pending human team sign-off on `VAL-D1`, `VAL-D2`, `VAL-D3`, and `Q-01`.
- Artifact refinements, if any: Fixed `unknown_ticket` logging (`VAL-D3`), removed `RowVersion`/atomic upsert conflict, clarified unlimited ticket handling, and added `VAL-S5` (`NFR-SEC-02`).

## Limitations and reflection

- Feature is at the pre-implementation validation-baseline stage; core validation/occupancy tasks can proceed after team specification sign-off while `VAL-T06` remains `Blocked` by `Q-01`.
