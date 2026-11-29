# Validation — `network-maintenance`

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Status:** Specification drafted & AI-reviewed (pending team sign-off); **implementation and executable tests not yet started (TDD baseline)**.

## Scope and traceability

Selected complete scenario(s) for implementation: `OPS-S1` through `OPS-S5` (minimum first target: `OPS-S1` and `OPS-S2` — ordered line creation and `<2` stops validation).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-OPS-01` (`OPS-S1`) | `OPS-T01`, `OPS-T02` (Blocked), `OPS-T03`, `OPS-T04` (Blocked), `OPS-T05` | Not implemented yet (`Metro.Domain/Network/`, `Metro.Application/Network/`) | `OPS_S1_CreateLine_PersistsOrderedStops` (planned) | **Blocked** (`NC-D2`, `OPS-A1`) |
| `FR-OPS-02`, `FR-OPS-03` (`OPS-S2`, `OPS-S3`) | `OPS-T01`, `OPS-T04` (Blocked) | Not implemented yet (`CreateLineCommandValidator`, `UpsertScheduleCommandValidator`) | `OPS_S2_LessThanTwoStops_Rejected`, `OPS_S3_NonIncreasingTimes_Rejected` (planned) | **Blocked** (`OPS-A1`) |
| `FR-OCC-04` (`OPS-S4`) | `OPS-T02` (Blocked), `OPS-T04` (Blocked) | Not implemented yet (`ScheduledTripTemplate`) | `OPS_S4_CapacityOverride_TakesPrecedence` (planned) | **Blocked** (`OPS-A1`) |
| `NFR-SEC-02` (`OPS-S5`) | `OPS-T05` | Not implemented yet (`StopsController`, `LinesController`, `SchedulesController`) | `OPS_S5_PassengerMutatingNetwork_Returns403` (planned) | **Not run** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK, Testcontainers PostgreSQL 16).

- Initial command: *Not run — pending team confirmation of `OPS-A1` and `NC-D2` and creation of `OPS-T01` failing baseline tests.*
  Result: No `Network` domain/application/controller files exist in `src/` yet; no tests executed.
- Final command(s): *Not run.*
  Result: Pending TDD implementation and test execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) aligned `validation.md` to the standard validation evidence structure and surfaced `OPS-A1` and `NC-D2` blockers.
- Human review and significant decision(s): Pending human team sign-off on `OPS-D1`, `OPS-D2`, `OPS-A1`, and `NC-D2`.
- Artifact refinements, if any: Linked `A-01`/`NC-D2` explicitly and moved `OPS-T02`/`OPS-T04` to `Blocked`.

## Limitations and reflection

- Feature is at the pre-implementation validation-baseline stage; no production code or tests exist yet. Blocking `OPS-T02` and `OPS-T04` prevents implementing an unconfirmed `ServiceDayType` enum or optional capacity behavior.
