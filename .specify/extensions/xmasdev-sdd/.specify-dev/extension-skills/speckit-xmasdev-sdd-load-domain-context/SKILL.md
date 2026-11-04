---
name: speckit-xmasdev-sdd-load-domain-context
description: "Load verified domain context and approved educational constraints before specification"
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
- `.specify/assessments/*/problem.md`
- `.specify/assessments/*/problem-definition.md`
- `.specify/assessments/*/concept.md`
- `.specify/assessments/*/shape.md`
- `.specify/assessments/*/decision.md`
- `.specify/memory/constitution.md`
- `.specify/memory/domain/**/*.md`
- `.specify/memory/architecture/xmasdev2026-module-structure.md`
- `.specify/memory/database/xmasdev2026-database.md`

Resolve the active assessment from the supplied slug. If none is supplied, use the only assessment or the most recently modified one. Report missing optional files.

The two XmasDev2026 architecture memories are required. If either is missing or
refers to another project, return `XmasDev Domain Context: BLOCKED`.

Use the architecture memories selectively at this stage: read their confirmed
project context and `Rules for spec.md`. Do not copy project layout, service
names, EF Core details, schemas, or messaging topology into the specification.

Use the constitution only when it is ratified and clearly applies to
XmasDev2026. If it is a placeholder or refers to another project, report a
warning and do not treat it as authoritative.

## Invariants

- Treat Santa Claus, elves, and children as stakeholders whose needs may differ.
- Preserve the business problem: interpreting wishes in many languages and formats, coordinating preparation, and completing delivery before Christmas Eve.
- Separate captured facts from assumptions and unresolved questions.
- Do not invent eligibility, prioritization, fulfillment, substitution, privacy, identity, production, or delivery rules.
- Keep approved educational architecture constraints separate from fictional business needs.
- Treat the distributed .NET system, Microsoft Aspire, Azure SQL, Entity Framework Core, Azure Service Bus, and the two frontend experiences as approved architecture constraints, not as evidence about the business problem.
- Treat AI as an illustrative adapter with no business authority.
- Do not choose service boundaries, schemas, message topology, or project structure during specification.
- Preserve the synthetic-data-only boundary and the requirement to retain original input and decision history.
- Do not convert a proposed solution into a business requirement.

## Output

Return a concise context summary with:

1. verified facts and their source;
2. stakeholder groups and explicitly stated needs;
3. known process stages, without filling gaps;
4. assumptions;
5. unresolved questions;
6. constraints and success measures that are explicitly supported;
7. approved educational architecture constraints, in a section separate from domain facts;
8. warnings where specification work could accidentally invent policy or leak implementation detail into the specification.

Finish with `XmasDev Domain Context: LOADED` or `XmasDev Domain Context: BLOCKED` and a reason.
