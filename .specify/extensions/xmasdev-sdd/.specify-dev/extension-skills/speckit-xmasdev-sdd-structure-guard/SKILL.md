---
name: speckit-xmasdev-sdd-structure-guard
description: Validate approved boundaries without assuming a distributed architecture
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: xmasdev-2026
  source: extension:xmasdev-sdd
---

# Xmasdev Sdd Structure Guard Skill

# XmasDev Structure Guard

Run after planning and task generation.

## User Input

```text
$ARGUMENTS
```

## Sources

Read the constitution, active specification, active plan, data model, contracts, and tasks. Read architecture memory if present.

## Checks

1. Structural boundaries correspond to approved responsibilities or cohesive technical concerns.
2. Stakeholder roles are not mistaken for deployable services or modules.
3. Process stages are not automatically converted into separate services.
4. A monolith, modular monolith, distributed system, or hybrid remains a planning decision justified by requirements and constraints.
5. Dependencies follow the ownership and direction documented in the plan.
6. Shared models do not erase materially different stakeholder concepts.
7. Cross-boundary contracts include explicit errors and do not invent business defaults.
8. Structure remains traceable from requirements to plan to tasks.
9. Any architecture rule not supported by an approved artifact is reported as a proposal, not enforced as domain fact.

## Output

Report violations with severity, artifact location, evidence, and correction.

Finish with `XmasDev Structure Guard: PASS`, `PASS WITH WARNINGS`, or `FAIL`.
