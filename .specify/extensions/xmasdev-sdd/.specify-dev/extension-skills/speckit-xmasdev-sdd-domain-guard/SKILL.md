---
name: speckit-xmasdev-sdd-domain-guard
description: "Validate a specification against domain facts and approved architecture boundaries"
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: xmasdev-2026
  source: extension:xmasdev-sdd
---

# Xmasdev Sdd Domain Guard Skill

# XmasDev Domain Guard

Run after `/speckit-specify`. Review; do not creatively expand the specification.

## User Input

```text
$ARGUMENTS
```

## Sources

Read the active assessment artifacts, the active `specs/*/spec.md`, its
clarification log when present, and:

- `.specify/memory/architecture/xmasdev2026-module-structure.md`
- `.specify/memory/database/xmasdev2026-database.md`

Read `.specify/memory/constitution.md` only when it is ratified and clearly
applies to XmasDev2026. Report and ignore placeholder or other-project content.

Resolve the active feature from `.specify/feature.json`, otherwise use the most
recently modified specification.

If no specification exists or either XmasDev2026 architecture memory is missing,
return `XmasDev Domain Guard: BLOCKED`.

## Checks

1. Santa Claus, elves, and children remain distinct stakeholders where relevant.
2. Requirements are traceable to captured facts or explicitly labeled assumptions.
3. Unknowns remain visible and are not silently resolved.
4. No unprovided business rule is introduced for wish interpretation, prioritization, acceptance, fulfillment, substitution, production, preparation, or delivery.
5. The specification distinguishes stakeholder outcomes from implementation mechanisms.
6. Multilingual and multi-format input is represented as a business concern without prescribing unapproved technology.
7. Christmas Eve is treated only as the stated deadline; intermediate timing rules are not invented.
8. The distributed system, Aspire, Azure SQL, EF Core, Service Bus, AI, and frontend constraints are identified only as approved educational/architecture constraints, never as business necessities.
9. Failure and ambiguity scenarios are identified as questions or requirements only when supported.
10. Success criteria are measurable and technology-neutral.
11. The specification does not prescribe services, projects, schemas, tables, ORM mappings, queues, topics, or message topology.
12. Only synthetic fictional data is in scope; real participant or child data is excluded.
13. Original letters, original wish wording, recommendations, decisions, reasons, and outcomes remain traceable when relevant.
14. AI interpretation never receives authority to approve, substitute, cancel, reject, or create another terminal business outcome.

## Output

Return a table with severity, location, violated check or memory rule, evidence,
and corrective action. Classify the result as:

- `PASS`: no violations;
- `PASS WITH WARNINGS`: only explicit assumptions or non-blocking gaps;
- `FAIL`: invented policy, stakeholder drift, hidden unknowns, or unsupported solution constraints.

Finish with `XmasDev Domain Guard: <RESULT>`.
