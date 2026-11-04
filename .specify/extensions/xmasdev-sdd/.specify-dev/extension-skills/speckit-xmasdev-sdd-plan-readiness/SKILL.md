---
name: speckit-xmasdev-sdd-plan-readiness
description: "Check whether a specification is ready for architecture-constrained planning"
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: xmasdev-2026
  source: extension:xmasdev-sdd
---

# Xmasdev Sdd Plan Readiness Skill

# XmasDev Plan Readiness

Run before `/speckit-plan`. Decide whether planning can proceed without inventing business decisions.

## User Input

```text
$ARGUMENTS
```

## Sources

Read the active assessment artifacts, active specification, clarification log,
requirements checklist when present, and:

- `.specify/memory/architecture/xmasdev2026-module-structure.md`
- `.specify/memory/database/xmasdev2026-database.md`

Read the constitution only when it is ratified and clearly applies to
XmasDev2026. Report and ignore placeholder or other-project content.

If either XmasDev2026 architecture memory is missing, return
`XmasDev Plan Readiness: BLOCKED`.

## Readiness Criteria

Planning is ready only when:

1. in-scope stakeholder outcomes are explicit;
2. the relevant wish-to-delivery process stages are described without unsupported gaps being treated as facts;
3. assumptions and unknowns are labeled;
4. unresolved questions that would change the plan are answered, deferred, or placed out of scope;
5. success criteria are measurable and technology-neutral;
6. business behavior is separated from coordination and implementation choices;
7. approved educational architecture constraints are available and are not represented as business requirements;
8. error, ambiguity, and exception behavior needed by the feature is specified or explicitly deferred;
9. planning can choose service boundaries and mechanisms without deciding eligibility, priority, substitution, production, or delivery policy;
10. persistence-affecting behavior identifies required ownership, traceability, duplicate handling, and history outcomes without prescribing a data model;
11. only synthetic fictional data is in scope;
12. the specification is technology-neutral enough for planning to apply the architecture and database memories without rewriting requirements.

## Output

List evidence for each criterion and all blocking questions.

Finish with:

- `XmasDev Plan Readiness: READY`, or
- `XmasDev Plan Readiness: BLOCKED`.
