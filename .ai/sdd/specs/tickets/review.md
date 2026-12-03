# Specification Review — `tickets` (`metro-core`)

- **Feature folder:** `.ai/sdd/specs/tickets/`
- **Reviewed artifacts:** `requirements.md`, `design.md`, `tasks.md`, `docs/spec/requirements.md` v2, `ADR-002`

## 1. Review Findings and Human Decisions

| Finding | Identified by (AI/Human) | Decision (accept/reject/defer) | Justification |
| --- | :---: | :---: | --- |
| **F1 — Retroactive price/journey edits on `TicketType`:** Updating a `TicketType` could silently alter remaining journeys or conditions on already-issued tickets if tickets only joined `TicketType`. | AI | **Accept** — team sign-off 2026-12-03 | Added `TKT-D1` snapshot fields (`TypeNameSnapshot`, `ValidityDurationMinutesSnapshot`, `RemainingJourneys`) on `Ticket` at purchase time (`FR-TKT-01`). |
| **F2 — Race condition in `AcquireTicketHandler`:** Check-then-insert without catching SQLSTATE `23505` returns `500` on parallel double-clicks (`FR-TKT-04`). | AI | **Accept (`ADR-002`)** | Enforced `UX_Ticket_Owner_IdempotencyKey (OwnerUserId, IdempotencyKey)` + SQLSTATE `23505` recovery returning `200 OK` with existing ticket. |
| **F3 — Unresolved `Q-01` (validity start time):** Time-based passes vs journey-based tickets differ on whether validity starts at purchase or first validation. | AI | **Accept** — team sign-off 2026-12-03 (`Q-01` accepted) | Modeled nullable `ActivatedAtUtc`, `ValidFromUtc`, `ExpiresAtUtc` and isolated `TKT-T06` as `Blocked` until team resolves `Q-01`. |
| **F4 — Ambiguous HTTP status codes, missing `ValidFromUtc`, `BuyerUserId` naming drift, and days-only duration:** Initial spec listed `200/201`, `400/409`, `403/404`, omitted `ValidFrom` needed by `ticket-validation-occupancy`, mixed `BuyerUserId`/`OwnerUserId`, restricted validity to whole days (`ValidityDurationDays`), and omitted `NFR-SEC-02` from scenarios and traceability matrix. | AI (Gemini 2.5 Pro) | **Accept** — team sign-off 2026-12-03 | Fixed exact HTTP status codes (`201` create / `200` replay, `409` withdrawn, `403` cross-passenger per `TKT-D3`), added `ValidFromUtc` and `ValidityDurationMinutes` (`TKT-D4`), unified `OwnerUserId`, and added `TKT-S5` + `NFR-SEC-02` matrix row. |

## 2. Feature-Level Traceability Matrix

| Project source or documented assumption | Requirement ID | Design element | Task ID | Acceptance criterion |
| --- | --- | --- | --- | --- |
| `SRC-04`, `SRC-08`, `TKT-D1`, `TKT-D4` | `FR-TKT-01`, `FR-TKT-02` | `TicketType`, `WithdrawTicketTypeCommand`, `TicketTypesController` | `TKT-T02..05` | Withdrawn type disappears from on-sale list; existing tickets keep snapshots (`TKT-S1`) |
| `SRC-04`, `D-01` | `FR-TKT-03` | `AcquireTicketCommand`, `AcquireTicketHandler`, `TicketsController.Acquire` | `TKT-T04`, `TKT-T05`, `TKT-T06` | On-sale purchase returns `201 Created` (`Active`); withdrawn type returns `409 Conflict` (`TKT-S1`, `TKT-S2`) |
| `SRC-10`, `ADR-002`, `TKT-D2` | `FR-TKT-04` | `UX_Ticket_Owner_IdempotencyKey` + SQLSTATE `23505` recovery | `TKT-T01`, `TKT-T03`, `TKT-T04`, `TKT-T05` | 3 identical acquisition calls return `201`, `200`, `200` with identical ticket ID and 1 DB row (`TKT-S2`) |
| `SRC-04`, `SRC-07`, `TKT-D3` | `FR-TKT-05`, `FR-ACC-03` | `ListMyTicketsQuery`, `GetMyTicketByIdQuery` scoped by JWT `ClaimTypes.Name` | `TKT-T04`, `TKT-T05` | Passenger sees own wallet; another passenger's ticket returns `403 Forbidden` (`TKT-S3`) |
| `SRC-05`, `Q-01` | `FR-TKT-06` | `Ticket.ResolveState(DateTime)` | `TKT-T01`, `TKT-T02`, `TKT-T06` | Transitions to `Exhausted` at 0 limited journeys and `Expired` past `ExpiresAtUtc`; unlimited never `Exhausted` (`TKT-S4`) |
| `SRC-08`, `ADR-003` | `NFR-SEC-02` | `[Authorize("Staff")]` on `TicketTypesController` mutating routes | `TKT-T05` | Anonymous returns `401`; Passenger returns `403 Forbidden` (`TKT-S5`) |

## 3. Testability Challenge

Target requirement: **`FR-TKT-04`** (idempotent ticket acquisition) — 3 acceptance scenarios without inventing business rules:

1. **Sequential retry returns identical ticket:** Sending two `POST /api/v1/tickets/acquire` calls with the same `Idempotency-Key` creates 1 row, returns `201 Created` then `200 OK`, and returns the same `TicketId`.
2. **Distinct keys issue separate tickets:** Sending two calls with different `Idempotency-Key` values (`k1`, `k2`) creates 2 distinct tickets (`201 Created` each).
3. **Cross-user key isolation:** Passenger A and Passenger B using the same `Idempotency-Key` string `"key-1"` each receive their own ticket because uniqueness is scoped by `(OwnerUserId, IdempotencyKey)`.

## 4. Short AI-Use Record

- **Tool/model:** Antigravity (`Gemini 2.5 Pro`).
- **Representative instruction:** *"Audit `.ai/sdd/specs/tickets/` against SDD/TDD standards and `ticket-validation-occupancy`; remove ambiguous HTTP codes (`200/201`, `400/409`, `403/404`), add `ValidFromUtc` and `ValidityDurationMinutes`, unify `OwnerUserId`, add `TKT-S5`, and mark `TKT-T06` unblocked 2026-12-03 (`Q-01` accepted)."*
- **Review findings & human decision status:** Corrected premature `Reviewed` status to `Draft — AI-reviewed, pending team sign-off`; `TKT-D1`, `TKT-D3`, `TKT-D4`, and `Q-01` await team confirmation. **Team sign-off 2026-12-03:** all decisions in `requirements.md` §4 accepted as proposed (`.ai/sdd/decision-log.md`).
