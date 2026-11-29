# Validation — `network-maintenance` (`metro-core`, PL7 Working Baseline)

- **Feature folder:** `.ai/sdd/specs/network-maintenance/`
- **Status:** Specification reviewed (PL6); **implementation and executable tests pending (PL7 Parts 2–4)**.

## Scope and Traceability

Target acceptance scenarios for PL7 implementation: `OPS-S1` through `OPS-S5`.

| Requirement / Scenario | Task | Code Location | Test Identifier | Final Result |
| --- | --- | --- | --- | :---: |
| `FR-OPS-01` (`OPS-S1`) | `OPS-T01..05` | Pending (`Metro.Domain/Network/`, `Metro.Application/Network/`) | `OPS_S1_CreateLine_PersistsOrderedStops` (planned) | **Not run (pending implementation)** |
| `FR-OPS-03` (`OPS-S2`, `OPS-S3`) | `OPS-T01`, `OPS-T04` | Pending (`CreateLineCommandValidator`, `UpsertScheduleCommandValidator`) | `OPS_S2_LessThanTwoStops_Rejected`, `OPS_S3_NonIncreasingTimes_Rejected` (planned) | **Not run (pending implementation)** |
| `FR-OCC-04` (`OPS-S4`) | `OPS-T02`, `OPS-T04` | Pending (`ScheduledTripTemplate`) | `OPS_S4_CapacityOverride_TakesPrecedence` (planned) | **Not run (pending implementation)** |
| `NFR-SEC-02` (`OPS-S5`) | `OPS-T05` | Pending (`StopsController`, `LinesController`, `SchedulesController`) | `OPS_S5_PassengerMutatingNetwork_Returns403` (planned) | **Not run (pending implementation)** |

## Execution Evidence

Working directory: `metro-core` repository root (`Metro.sln`, .NET 10 SDK).

- **Initial Red baseline:** *Pending execution in PL7 Part 2 (`OPS-T01`)*.
- **Final Green command:** *Not yet executed*.

## AI Assistance and Human Decisions

- **Tool/model:** Antigravity agent (PL6 SDD specification generation + PL7 baseline setup).
- **Human decision:** Recorded open assumption `OPS-A1` (`DefaultCapacity > 0`) explicitly instead of hiding it as a stakeholder requirement.

## Limitations and Reflection

- Feature awaits TDD implementation starting from `OPS-T01`.
