# Prompt Template 01 — Feature SDD Specification

- **Version:** 1.1
- **Phase:** `[spec]` / `[design]`
- **Aligned with:** ISO/IEC/IEEE 29148, Spec-Driven Development (`CON-PRC-04`, `ADR-005`)

```text
[spec] Create reviewed SDD feature specification for <feature-name> (<REQ-IDS>)

[ROLE / CONTEXT]
Act as a senior software engineer applying Specification-Driven Development (SDD) on MetroIsJustABus.
Read first: AGENTS.md, .ai/steering/*, docs/spec/requirements.md, and docs/adr/*.

[TASK DEFINITION]
Create .ai/sdd/specs/<feature-name>/ containing:
1. .status — SDD phase-gate file tracking approval state and blocking open questions.
2. requirements.md — User Stories, supporting project statement passages (section refs + short quotes), Actors/Inputs/Outputs/Dependencies, bounded scope, singular EARS requirements (one ID per row, ISO/IEC/IEEE 29148) with Origin tags (S/D/T), deterministic Given/When/Then scenarios, assumptions, decisions, and open questions.
3. design.md — component responsibilities, domain entities/data structures, sync/async boundary interaction & failure table, API/event contracts, sequence/component diagram, design decisions & alternatives considered, unresolved questions, and failure/security/consistency handling.
4. tasks.md — ordered atomic implementation and validation tasks with unique IDs, requirement/scenario traceability, dependencies, verifiable completion criteria, and explicit Blocked status for tasks gated by unresolved decisions.

[CONSTRAINTS]
- Do not invent business rules or present AI assumptions as stakeholder facts.
- Flag any unresolved open question (Q-01..Q-04) explicitly instead of guessing.
- Respect Clean Architecture (metro-core) / standalone Signals-first client-only architecture (metro-web).
- Canonical roles are strictly Passenger and Staff (ADR-003). All user-facing text is in English.
- Do not write implementation code yet (keep specification strictly separate from coding).

[OUTPUT FORMAT]
Structured Markdown files under .ai/sdd/specs/<feature-name>/ plus a concise list of ambiguities requiring human confirmation.

[SUCCESS CRITERIA]
Every requirement maps to a statement source or team decision, has at least one testable Given/When/Then scenario, and every design element serves a traced requirement.
```
