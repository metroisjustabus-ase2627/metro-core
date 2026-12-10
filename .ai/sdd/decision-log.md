# Decision log — MetroIsJustABus

One place for every team decision that unblocks the SDD specifications. Each row points to the spec where the decision is written in full (`requirements.md` §4 of the feature, or `docs/spec/requirements.md` §8). Identical copy in `metro-core` and `metro-web`.

## Sign-off of 3 December 2026

- **What:** all decisions, assumptions and open questions that were marked *Proposed* or *Open* in the feature specs of `feature/sdd-specifications-and-fixes` (both repositories), the system-level decisions D-01..D-08 and answers Q-01..Q-04, and the `accounts-access` review findings F5..F9.
- **How:** the proposals were written by Pepe and Daniel in the specs (commits `dd66c4c`, `70f8b70` in `metro-core`; `8a2cc69` in `metro-web`). Filippo reviewed them against the course statement v1.1 and the professor's Milestone 2 feedback and accepted them **as proposed**, with no change. With three of the four team members in favour, the proposals are accepted; João is informed through the pull request and can reopen any row there.
- **Effect:** the `.status` files move from `pending team review` to `approved`, and tasks that were *Blocked* by these decisions become *Pending*. Implementation starts from the failing tests listed first in each `tasks.md` (TDD baseline recorded in `validation.md`).
- **AI involvement:** the checks for consistency across features and the bulk status update were done with Claude (claude.ai agent, model Claude Opus 5.5) and recorded in `.ai/logs/sessions/philipnick/2026-12-03.jsonl`. The acceptance itself is a human decision.

## Cross-feature decisions

These affect more than one feature, so they matter most for integration.

| ID | Accepted answer | Specs |
| --- | --- | --- |
| Q-01 | A ticket's validity starts at the first validation for time-based passes, and at acquisition for journey-based tickets. | core + web: `tickets`, `ticket-validation-occupancy` |
| Q-02 | `Metro.Notifications` owns subscriptions, notifications and processed messages (own schema and API). `metro-core` only publishes self-contained events. | core + web: `subscriptions-notifications`, `history-reporting` |
| Q-03 | A disruption notifies on creation, on a delay change of 5 minutes or more, and on closing. | core + web: `disruptions`, `subscriptions-notifications` |
| Q-04 | A schedule change notifies subscribers about trips in the next 7 days. | core + web: `disruptions`, `subscriptions-notifications` |
| NC-D1 | A scheduled trip is identified by (`tripTemplateId`, date) and computed when read, not stored per day. | core + web: `network-consultation`; used by disruptions, validation, occupancy, history |
| NC-D2 | Service day types are Weekday, Saturday and Sunday. A public holiday uses the schedule of its calendar day (no holiday table). `docs/spec/requirements.md` A-01 updated accordingly. | core + web: `network-consultation`, `network-maintenance` |
| SUB-D1 | `Metro.Notifications` validates the same JWT as `metro-core` and never calls the core at runtime. | core: `subscriptions-notifications` |
| HIS-D2 | Sent-notification history is served by `Metro.Notifications`, so a notifications outage affects only that tab. | core + web: `history-reporting` |

## Feature decisions

| ID | Accepted answer (short) | Specs |
| --- | --- | --- |
| ACC-D1 | E-mails are compared case-insensitively and stored lower-case (finding F5). | core: `accounts-access` |
| Q-ACC-01 | Staff deactivate accounts; hard delete is blocked for users with history. | core + web: `accounts-access` |
| F5..F9 | `accounts-access` review findings accepted (case-insensitive e-mail, 409 on concurrent duplicate, no hard delete, login/refresh scenarios, tests first). | core: `accounts-access/review.md` |
| WEB-ACC-D1 | The access token is kept in memory, never in `localStorage`. | web: `accounts-access` |
| NC-A1 | A trip starts and ends on the same day. | core: `network-consultation` |
| NC-D3 | Integration tests seed a fixed test network; production data comes only from `network-maintenance`. | core: `network-consultation` |
| NC-Q1 | Consultation by stop is included. | core + web: `network-consultation` |
| NC-Q2 | Any valid calendar date is accepted, past dates included. | core + web: `network-consultation` |
| OPS-D1 | Lines and stops are deactivated (`IsActive = false`), never deleted. | core + web: `network-maintenance` |
| OPS-D2 | Stop positions are 1-based and contiguous; times along a trip strictly increase. | core: `network-maintenance` |
| OPS-A1 | A new line must have `DefaultCapacity > 0`. | core + web: `network-maintenance` |
| DIS-D1 | A diversion can skip one or more stops. | core + web: `disruptions` |
| DIS-D2 | Overlapping delays: the most specific scope wins (Trip > Stop > Line > Period); ties take the largest delay. | core: `disruptions` |
| HIS-D1 | Schedules are versioned with `EffectiveFrom` / `EffectiveTo` instead of being overwritten. | core: `history-reporting` |
| HIS-D3 | History queries need `From <= To`, at most 366 days, and pagination (max 100 per page). | core + web: `history-reporting` |
| VAL-D1 | A full bus still accepts validations; available capacity never goes below 0 and the level shows Full. | core + web: `ticket-validation-occupancy` |
| VAL-D2 | Only Staff can call the simulated validator endpoint. | core + web: `ticket-validation-occupancy` |
| VAL-D3 | Rejected attempts are logged with the raw submitted IDs, without foreign keys. | core: `ticket-validation-occupancy` |
| TKT-D1 | A ticket copies the ticket-type attributes at purchase time. | core: `tickets` |
| TKT-D3 | Another passenger's ticket returns 403; a missing ticket returns 404. | core + web: `tickets` |
| TKT-D4 | Validity duration is stored in minutes. | core + web: `tickets` |
| WEB-PLT-D1 | The web client retries only idempotent GET requests (max 3, 5 s timeout each). | web: `platform-delivery-observability` |

## System-level decisions (`docs/spec/requirements.md` §8)

D-01..D-08 confirmed as written. A-01 changed to match NC-D2. Q-01..Q-04 answered as in the table above.

## Resolved Operational Items (Updated 2026-12-10)

- **DEI virtual machines (`PLT-T04`, `WEB-PLT-T05..T07`):** Provisioned on 2026-12-04 (`metro-dev` `10.17.0.231` and `metro-prod` `10.17.0.232`) with dedicated self-hosted runners (`dev` and `prod`), Blue-Green Nginx proxy, live monitoring, and live rollback verification (`4fdc161`, `e266139`).
- **Final delivery ownership split (`docs/final-delivery-plan.md`):** Confirmed by the team as **Part A — Daniel Ribeiro** (Backend features + System Design), **Part B — Pepe** (Automated tests + Requirements, Test Strategy, Traceability), **Part C — João** (Real `metro-web` frontend + AI/Agent Process), and **Part D — Filippo Nicotra** (CI/CDE/CD, DEI VMs, Monitoring, Blue-Green, Rollback + CI/CD, Deployment, Metrics).
