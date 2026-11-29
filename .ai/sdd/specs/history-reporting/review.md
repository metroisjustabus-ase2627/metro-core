# Specification Review — `history-reporting` (`metro-core`, PL6)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Schedule overwriting breaks historical trip lookups (`FR-HIS-03`):** Editing a `Schedule` in place without effective date ranges alters yesterday's timetable in `network-consultation`. | AI | **Accept** | Introduced `Schedule.EffectiveFrom` / `EffectiveTo` (`HIS-D1`) so schedule updates close the previous version and open a new one. |
| **F2 — Cross-boundary notification history (`FR-HIS-02` vs `CON-ARC-02`):** Querying sent notifications directly from `metro-core` DB would violate component database isolation if `Metro.Notifications` owns notifications. | Human + AI | **Accept** | Kept notification history endpoint inside `Metro.Notifications` (`HIS-D2`), consistent with `Q-02` resolution. |
| **F3 — Unbounded date-range query DoS risk:** A staff query with `from=1900-01-01&to=2100-01-01` could scan excessive rows without validation. | AI | **Accept** | Added FluentValidation range check (`From <= To`) and pagination parameters on list history queries. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-05` | `FR-HIS-01` | `GetValidationReportQuery`, `HistoryQueryRepository`, `HistoryController` | `HIS-T01`, `HIS-T03`, `HIS-T04` | Accepted and rejected counts filtered by period, line, trip, ticket type (`HIS-S1`) |
| `SRC-09`, `HIS-D2` | `FR-HIS-02` | `GetDisruptionHistoryQuery`, `GetTicketIssuanceHistoryQuery`, `Metro.Notifications` history | `HIS-T03`, `HIS-T04` | Closed disruptions, tickets, validations, notifications remain queryable (`HIS-S2`) |
| `SRC-09`, `HIS-D1` | `FR-HIS-03` | `Schedule.EffectiveFrom/To`, `NetworkQueryRepository` date predicate | `HIS-T02` | Past-date queries resolve historical schedule version (`HIS-S3`) |
| `SRC-09`, `SRC-15` | `NFR-DATA-01` | Docker named volumes `metro_dev_pgdata`, `metro_prod_pgdata` | `HIS-T05` | Data survives container recreation (`HIS-S4`) |

## 3. Testability Challenge (PL6 Part 5 Step 4)

Target requirement: **`FR-HIS-01`** (period validation activity report) — 3 acceptance scenarios without inventing business rules:

1. **Period boundary filtering:** Only validations occurring within `[From, To]` are counted; earlier/later validations are excluded.
2. **Accepted vs rejected separation:** 4 accepted `ValidationRecord` rows and 2 rejected `ValidationAttemptLog` rows produce `AcceptedCount = 4, RejectedCount = 2`.
3. **Authorization restriction (`NFR-SEC-02`):** Calling the validation report endpoint with a `Passenger` JWT returns `403 Forbidden`.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity agent following `.ai/prompts/01-sdd-feature-spec.md`.
- **Human review:** Confirmed `EffectiveFrom/EffectiveTo` schedule versioning (`HIS-D1`) and preserved notification boundary isolation (`HIS-D2`).
