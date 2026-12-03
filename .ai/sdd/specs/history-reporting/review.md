# Specification Review — `history-reporting` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/history-reporting/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Schedule overwriting breaks historical trip lookups (`FR-HIS-03`):** Editing a `Schedule` in place without effective date bounds alters yesterday's timetable in `network-consultation`. | AI | **Accept** — team sign-off 2026-12-03 | Introduced `Schedule.EffectiveFrom` / `EffectiveTo` (`HIS-D1`) so schedule updates close the prior version and open a new one. |
| **F2 — Cross-boundary notification history (`FR-HIS-02` vs `Q-02` & `CON-ARC-02`):** Querying sent notifications directly from `metro-core` DB violates boundary isolation if `Metro.Notifications` owns notifications; initial tasks did not mark this task blocked on `Q-02`. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 (`Q-02` accepted) | Separated notification history into `HIS-T05` and marked it `Blocked` by `Q-02` explicitly, preserving `NFR-AV-01` isolation (`HIS-D2`). |
| **F3 — Unbounded date-range query DoS risk & missing scenarios/traceability:** Initial spec lacked acceptance scenarios for issued tickets & sent notifications (`FR-HIS-02`), inverted `From > To` (`400`), and `NFR-SEC-02` (`403`), and omitted `NFR-SEC-02` from §2 Traceability Matrix. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Added `HIS-D3` (`From <= To`, max 366 days, pagination), added `HIS-S5` and `HIS-S6`, and added `NFR-SEC-02` to the Traceability Matrix. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-05`, `HIS-D3` | `FR-HIS-01` | `GetValidationReportQuery`, `HistoryQueryRepository`, `HistoryController` | `HIS-T01`, `HIS-T03`, `HIS-T04` | Accepted/rejected counts (with reason breakdown) filtered by period/line/trip/type (`HIS-S1`); inverted dates return `400` (`HIS-S6`) |
| `SRC-09`, `HIS-D2`, `Q-02` | `FR-HIS-02` | `GetDisruptionHistoryQuery`, `GetTicketIssuanceHistoryQuery`, `Metro.Notifications` history endpoint | `HIS-T01`, `HIS-T03`, `HIS-T04`, `HIS-T05` | Closed disruptions, issued tickets, validations, and sent notifications queryable by period (`HIS-S2`, `HIS-S5`) |
| `SRC-09`, `HIS-D1` | `FR-HIS-03` | `Schedule.EffectiveFrom/To`, `NetworkQueryRepository` date predicate | `HIS-T01`, `HIS-T02` | Past-date queries resolve historical schedule version (`HIS-S3`) |
| `SRC-09`, `SRC-15` | `NFR-DATA-01` | Docker named volumes `metro_dev_pgdata`, `metro_prod_pgdata` | `HIS-T06` | Historical data survives container recreation (`HIS-S4`) |
| `SRC-08`, `ADR-003` | `NFR-SEC-02` | `[Authorize("Staff")]` on `HistoryController` and notification history endpoint | `HIS-T04`, `HIS-T05` | Anonymous receives `401`; Passenger receives `403 Forbidden` (`HIS-S6`) |

## 3. Testability Challenge

Target requirement: **`FR-HIS-01`** (period validation activity report) — 3 acceptance scenarios without inventing new business rules:

1. **Period boundary filtering:** Only validations occurring within `[From, To]` are counted; earlier/later validations are excluded.
2. **Accepted vs rejected separation:** 4 accepted `ValidationRecord` rows and 2 rejected `ValidationAttemptLog` rows produce `AcceptedCount = 4`, `RejectedCount = 2`, and exact counts per rejection code.
3. **Authorization restriction (`NFR-SEC-02`):** Calling the validation report endpoint with a `Passenger` JWT returns `403 Forbidden`.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/history-reporting/` against SDD/TDD standards; add User Stories/quotes/I/O context and design alternatives, scenarios `HIS-S5`/`HIS-S6` (tickets/notifications history, `From > To` 400, `NFR-SEC-02` 403), add `NFR-SEC-02` to traceability matrix, and mark `HIS-T05` unblocked 2026-12-03 (`Q-02` accepted)."*
- **Review findings & human decision status:** Corrected premature `Reviewed` claim to `Draft — AI-reviewed, pending team sign-off`; `HIS-D1`, `HIS-D2`, `HIS-D3`, and `Q-02` await team confirmation. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
