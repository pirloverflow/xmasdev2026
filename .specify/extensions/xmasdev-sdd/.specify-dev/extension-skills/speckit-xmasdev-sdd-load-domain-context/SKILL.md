---
name: speckit-xmasdev-sdd-load-domain-context
description: Load verified Christmas wish operations context before specification
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: xmasdev-2026
  source: extension:xmasdev-sdd
---

# Xmasdev Sdd Load Domain Context Skill

# XmasDev Domain Context Loader

Run before `/speckit-specify`. Prepare context; do not generate the specification or choose a solution.

## User Input

```text
$ARGUMENTS
```

## Sources

Read, when present:

- `.specify/assessments/*/intake.md`
- `.specify/assessments/*/research.md`
- `.specify/assessments/*/problem-definition.md`
- `.specify/assessments/*/shape.md`
- `.specify/assessments/*/decision.md`
- `.specify/memory/constitution.md`
- `.specify/memory/domain/**/*.md`

Resolve the active assessment from the supplied slug. If none is supplied, use the only assessment or the most recently modified one. Report missing optional files.

## Invariants

- Treat Santa Claus, elves, and children as stakeholders whose needs may differ.
- Preserve the business problem: interpreting wishes in many languages and formats, coordinating preparation, and completing delivery before Christmas Eve.
- Separate captured facts from assumptions and unresolved questions.
- Do not invent eligibility, prioritization, fulfillment, substitution, privacy, identity, production, or delivery rules.
- Do not assume a distributed system, microservices, AI, automation, or any other architecture.
- Do not convert a proposed solution into a business requirement.

## Output

Return a concise context summary with:

1. verified facts and their source;
2. stakeholder groups and explicitly stated needs;
3. known process stages, without filling gaps;
4. assumptions;
5. unresolved questions;
6. constraints and success measures that are explicitly supported;
7. warnings where specification work could accidentally invent policy.

Finish with `XmasDev Domain Context: LOADED` or `XmasDev Domain Context: BLOCKED` and a reason.
