---
name: speckit-xmasdev-sdd-plan-guard
description: Detect business-rule and stakeholder drift in a generated plan
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: xmasdev-2026
  source: extension:xmasdev-sdd
---

# Xmasdev Sdd Plan Guard Skill

# XmasDev Plan Guard

Run after `/speckit-plan`. Validate the plan; do not redesign it.

## User Input

```text
$ARGUMENTS
```

## Sources

Read the active assessment artifacts, constitution, specification, clarification log, and active `plan.md`.

If no plan exists, return `XmasDev Plan Guard: BLOCKED`.

## Checks

- Every major plan element traces to a specification requirement or an explicitly documented technical necessity.
- The plan does not turn assumptions or unknowns into business rules.
- Santa Claus, elves, and children are not collapsed into one generic user when their needs differ.
- Technical components do not acquire unapproved authority over eligibility, priority, substitutions, production, preparation, or delivery.
- Multilingual and multi-format handling remains aligned with the specified outcome.
- The plan does not assume distribution, microservices, AI, automation, or real-time processing without justification.
- Data ownership, privacy, retention, identity, and access choices are marked as unresolved when not specified.
- Failure handling does not create silent defaults or success-shaped fallbacks.
- Tests and validation cover the measurable success criteria and material exception paths.

## Output

Report findings with severity, plan location, source requirement, drift, and required correction.

Finish with `XmasDev Plan Guard: PASS`, `PASS WITH WARNINGS`, or `FAIL`.
