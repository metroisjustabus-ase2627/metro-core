# Metro Core

.NET API for the **MetroIsJustABus** system. Architecture and commands are in `README.md`.

## What to read when

- **Default (build / design / code):** read [`.ai/steering/`](.ai/steering/) first. Do not invent requirements that contradict it.
- **Milestone, delivery, grading, or “are we aligned with the statement?”:** read [`docs/spec/metro-is-just-a-bus.md`](docs/spec/metro-is-just-a-bus.md) (milestones, evaluation criteria, full constraints). If it conflicts with the PDF in the same folder, the PDF prevails.
- **Domain / architecture / distributed constraints while coding:** steering + the Technical Description and architecture sections of the statement as needed. Skip deadlines and grading unless the user asks about a delivery.

## Steering (SDD)

Permanent project context:
- [`.ai/steering/product.md`](.ai/steering/product.md) — product and scope
- [`.ai/steering/tech-stack.md`](.ai/steering/tech-stack.md) — stack and rationale
- [`.ai/steering/conventions.md`](.ai/steering/conventions.md) — code and API patterns
- [`.ai/steering/principles.md`](.ai/steering/principles.md) — non-negotiable rules

Feature specifications live under [`.ai/sdd/specs/`](.ai/sdd/specs/) (`<feature>/{.status,requirements.md,design.md,tasks.md,review.md,validation.md}`). Respect `.status` approval gates and unresolved open questions before implementing code (`CON-PRC-04`).

## Specification

System requirements v2 (FR, NFR, constraints, out of scope, decisions): [`docs/spec/requirements.md`](docs/spec/requirements.md). Use these IDs (FR-xxx-nn, NFR-xxx-nn, CON-xxx-nn) in specs, tests and commit messages. Identical copy in the other repository; when updating, update both.

Full course statement (v1.1, 2026-11-17): [`docs/spec/metro-is-just-a-bus.md`](docs/spec/metro-is-just-a-bus.md). Identical copy in `metro-web/docs/spec/`; when updating, update both.

The system must be distributed: a single REST backend with all functionality does not meet the statement.
