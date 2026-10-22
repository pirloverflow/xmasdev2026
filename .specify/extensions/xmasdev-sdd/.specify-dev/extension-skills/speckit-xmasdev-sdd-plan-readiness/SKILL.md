---
name: speckit-xmasdev-sdd-plan-readiness
description: Check whether a Christmas wish operations specification is ready for
  planning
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

Read the active assessment artifacts, constitution, active specification, clarification log, and requirements checklist when present.

## Readiness Criteria

Planning is ready only when:

1. in-scope stakeholder outcomes are explicit;
2. the relevant wish-to-delivery process stages are described without unsupported gaps being treated as facts;
3. assumptions and unknowns are labeled;
4. unresolved questions that would change the plan are answered, deferred, or placed out of scope;
5. success criteria are measurable and technology-neutral;
6. business behavior is separated from coordination and implementation choices;
7. no architecture style is mandatory unless an approved artifact requires it;
8. error, ambiguity, and exception behavior needed by the feature is specified or explicitly deferred;
9. planning can choose mechanisms without deciding eligibility, priority, substitution, production, or delivery policy.

## Output

List evidence for each criterion and all blocking questions.

Finish with:

- `XmasDev Plan Readiness: READY`, or
- `XmasDev Plan Readiness: BLOCKED`.
