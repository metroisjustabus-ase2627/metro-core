# Validation — `network-consultation` (`metro-core`, PL7 Working Baseline)

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Status:** Specification reviewed (PL6); **implementation and executable tests pending (PL7 Parts 2–4)**.

## Scope and Traceability

Target acceptance scenarios for PL7 implementation: `NET-S1` through `NET-S5`.

| Requirement / Scenario | Task | Code Location | Test Identifier | Final Result |
| --- | --- | --- | --- | :---: |
| `FR-NET-01` (`NET-S1`) | `NET-T01`, `NET-T04`, `NET-T05` | Pending (`Metro.Application/Network/`, `Metro.Infrastructure.PostgreSQL.Dapper/`) | `NET_S1_ListLines_ReturnsActiveLinesWithOrderedStops` (planned) | **Not run (pending implementation)** |
| `FR-NET-02` (`NET-S2`, `NET-S3`) | `NET-T01..05` | Pending (`ServiceDayResolver`, `NetworkQueryRepository`) | `NET_S2_GetLineTrips_MatchesServiceDayType`, `NET_S3_GetStopTrips_OrderedByArrival` (planned) | **Not run (pending implementation)** |
| `FR-NET-03` (`NET-S4`, `NET-S5`) | `NET-T01..05` | Pending (`GetScheduledTripDetailHandler`, `TripsController`) | `NET_S4_GetTripDetail_ReturnsOrderedStops`, `NET_S5_InactiveOrBadDate_Returns404Or400` (planned) | **Not run (pending implementation)** |
| `NFR-AV-01` | `NET-T06` | Pending (`Metro.Integration.Tests`) | `NET_FaultIsolation_BrokerDown_ConsultationSucceeds` (planned) | **Not run (pending implementation)** |

## Execution Evidence

Working directory: `metro-core` repository root (`Metro.sln`, .NET 10 SDK).

- **Initial Red baseline:** *Pending execution in PL7 Part 2* — no production `Network` module exists in `src/` yet; tests will be written and executed first (`NET-T01`) before implementing handlers.
- **Final Green command:** *Not yet executed* (to be populated after `NET-T01..06`).

## AI Assistance and Human Decisions

- **Tool/model:** Antigravity agent (PL6 completion of `design.md`, `tasks.md`, `review.md`, and PL7 working `validation.md`).
- **Human decision:** Strictly separated unexecuted planned tests from real execution evidence (`PL7` Part 4: never claim unrun tests as passing).

## Limitations and Reflection

- Feature has not been implemented in code yet; this artifact serves as the PL7 Part 1 working baseline ready for TDD implementation.
