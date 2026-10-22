---
name: speckit-xmasdev-sdd-domain-guard
description: Validate a specification against Christmas wish operations context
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

Read the active assessment artifacts, `.specify/memory/constitution.md`, the active `specs/*/spec.md`, and its clarification log when present. Resolve the active feature from `.specify/feature.json`, otherwise use the most recently modified specification.

If no specification exists, return `XmasDev Domain Guard: BLOCKED`.

## Checks

1. Santa Claus, elves, and children remain distinct stakeholders where relevant.
2. Requirements are traceable to captured facts or explicitly labeled assumptions.
3. Unknowns remain visible and are not silently resolved.
4. No unprovided business rule is introduced for wish interpretation, prioritization, acceptance, fulfillment, substitution, production, preparation, or delivery.
5. The specification distinguishes stakeholder outcomes from implementation mechanisms.
6. Multilingual and multi-format input is represented as a business concern without prescribing unapproved technology.
7. Christmas Eve is treated only as the stated deadline; intermediate timing rules are not invented.
8. No distributed-system, microservice, AI, or automation assumption is presented as mandatory without an approved source.
9. Failure and ambiguity scenarios are identified as questions or requirements only when supported.
10. Success criteria are measurable and technology-neutral.

## Output

Return a table with severity, location, violated check, evidence, and corrective action. Classify the result as:

- `PASS`: no violations;
- `PASS WITH WARNINGS`: only explicit assumptions or non-blocking gaps;
- `FAIL`: invented policy, stakeholder drift, hidden unknowns, or unsupported solution constraints.

Finish with `XmasDev Domain Guard: <RESULT>`.
