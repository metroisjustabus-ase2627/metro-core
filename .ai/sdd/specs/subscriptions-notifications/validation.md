# Validation — `subscriptions-notifications` (`metro-core` + `Metro.Notifications`, PL7 Working Baseline)

- **Feature folder:** `.ai/sdd/specs/subscriptions-notifications/`
- **Status:** Specification reviewed (PL6); **implementation and executable tests pending (PL7 Parts 2–4)**.

## Scope and Traceability

Target acceptance scenarios for PL7 implementation: `SUB-S1` through `SUB-S3`.

| Requirement / Scenario | Task | Code Location | Test Identifier | Final Result |
| --- | --- | --- | --- | :---: |
| `FR-SUB-03`, `FR-SUB-04` (`SUB-S1`) | `SUB-T01`, `SUB-T05` | Pending (`Metro.Notifications`) | `SUB_S1_DisruptionEvent_NotifiesOnlyMatchingSubscribers` (planned) | **Not run (pending implementation)** |
| `FR-SUB-06`, `NFR-REL-02` (`SUB-S2`) | `SUB-T01`, `SUB-T05` | Pending (`ProcessedMessages`, `EventConsumer`) | `SUB_S2_DuplicateDeliveryAndOverlap_NotifiesOnce` (planned) | **Not run (pending implementation)** |
| `NFR-AV-01`, `NFR-REL-03` (`SUB-S3`) | `SUB-T03`, `SUB-T06` | Pending (`OutboxRelay`, `Metro.Integration.Tests`) | `SUB_S3_BrokerAndNotificationsDown_CoreWorksAndRecovers` (planned) | **Not run (pending implementation)** |

## Execution Evidence

Working directory: `metro-core` repository root (`Metro.sln`, .NET 10 SDK).

- **Initial Red baseline:** *Pending execution in PL7 Part 2 (`SUB-T01`)*.
- **Final Green command:** *Not yet executed*.

## AI Assistance and Human Decisions

- **Tool/model:** Antigravity agent (PL6 SDD specification generation + PL7 baseline setup).
- **Human decision:** Resolved `Q-02` in design so `Metro.Notifications` owns subscriptions/notifications behind its own container boundary.

## Limitations and Reflection

- Feature awaits TDD implementation starting from `SUB-T01` and `SUB-T02`.
