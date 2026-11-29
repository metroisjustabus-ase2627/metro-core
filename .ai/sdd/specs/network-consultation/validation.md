# Validation — `network-consultation`

- **Feature folder:** `.ai/sdd/specs/network-consultation/`
- **Status:** Specification drafted & AI-reviewed (pending team sign-off); **implementation and executable tests not yet started (TDD baseline)**.

## Scope and traceability

Selected complete scenario(s) for implementation: `NET-S1` through `NET-S6` (minimum first target: `NET-S2` — trips of a line by service day type).

| Requirement / scenario | Task | Code location | Test identifier | Final result |
| --- | --- | --- | --- | :---: |
| `FR-NET-01`, `FR-NET-01.1` (`NET-S1`) | `NET-T01`, `NET-T04`, `NET-T05` | Not implemented yet (`Metro.Application/Network/`, `Metro.Infrastructure.PostgreSQL.Dapper/`) | `NET_S1_ListLines_ReturnsActiveLinesWithOrderedStops` (planned) | **Not run** |
| `FR-NET-02`, `FR-NET-02.2` (`NET-S2`) | `NET-T01`, `NET-T02` (Blocked), `NET-T03` (Blocked), `NET-T04` (Blocked), `NET-T05` | Not implemented yet (`ServiceDayResolver`, `NetworkQueryRepository`) | `NET_S2_GetLineTrips_MatchesServiceDayType` (planned) | **Blocked** (`NC-D1`, `NC-D2`, `NC-Q2`) |
| `FR-NET-02.1` (`NET-S3`) | `NET-T01`, `NET-T03` (Blocked), `NET-T04` (Blocked), `NET-T05` | Not implemented yet (`GetStopTripsByDateQuery`, `StopsController`) | `NET_S3_GetStopTrips_OrderedByArrival` (planned) | **Blocked** (`NC-Q1`) |
| `FR-NET-03`, `FR-NET-03.1` (`NET-S4`, `NET-S5`) | `NET-T01`, `NET-T03` (Blocked), `NET-T04` (Blocked), `NET-T05` | Not implemented yet (`GetScheduledTripDetailHandler`, `TripsController`) | `NET_S4_GetTripDetail_ReturnsOrderedStops`, `NET_S5_InactiveOrBadDate_Returns404Or400` (planned) | **Blocked** (`NC-D1`) |
| `NFR-AV-01` (`NET-S6`) | `NET-T06` | Not implemented yet (`tests/Metro.Integration.Tests/`) | `NET_S6_BrokerDown_ConsultationSucceeds` (planned) | **Not run** |

## Execution evidence

Working directory and prerequisites: `metro-core` repository root (`Metro.sln`, .NET 10 SDK, Testcontainers PostgreSQL 16).

- Initial command: *Not run — pending team sign-off on `NC-D1`, `NC-D2`, `NC-Q1`, `NC-Q2` and creation of `NET-T01` failing tests.*
  Result: No production `Network` module exists in `src/` yet; no tests executed.
- Final command(s): *Not run.*
  Result: Pending TDD implementation and test execution.

## AI assistance and human decisions

- Tool/model and representative instruction(s): Antigravity (`Gemini 2.5 Pro`) aligned `validation.md` to the standard validation evidence structure and reflected open blocking decisions accurately.
- Human review and significant decision(s): Pending human team sign-off on `NC-D1`, `NC-D2`, `NC-Q1`, `NC-Q2` before `NET-T01` starts.
- Artifact refinements, if any: Reconciled `NC-Q2` with `FR-HIS-03` and added `NET-S6` for `NFR-AV-01`.

## Limitations and reflection

- Feature is at the pre-implementation validation-baseline stage; no production code or tests exist yet, and `NET-T02..T04` remain explicitly `Blocked` until the team confirms `NC-D1`, `NC-D2`, `NC-Q1`, and `NC-Q2`.
