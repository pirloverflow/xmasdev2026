---
name: speckit-xmasdev-sdd-task-guard
description: Validate task traceability and prevent unresolved policy from becoming
  implementation work
compatibility: Requires spec-kit project structure with .specify/ directory
metadata:
  author: xmasdev-2026
  source: extension:xmasdev-sdd
---

# Xmasdev Sdd Task Guard Skill

# XmasDev Task Guard

Run after `/speckit-tasks`. Review tasks; do not implement them.

## User Input

```text
$ARGUMENTS
```

## Sources

Read the active assessment artifacts, constitution, specification, clarification log, plan, supporting design artifacts, and `tasks.md`.

If no task list exists, return `XmasDev Task Guard: BLOCKED`.

## Checks

- Each implementation task traces to a requirement, plan element, contract, or necessary validation activity.
- Tasks do not implement unresolved assumptions as facts.
- Tasks that depend on unanswered business decisions are blocked or explicitly deferred.
- Stakeholder-specific behavior is covered where specified.
- Material multilingual, multi-format, timing, ambiguity, and failure scenarios have validation tasks when in scope.
- Tasks do not introduce unapproved architecture, distribution, AI, automation, persistence, identity, privacy, retention, or access rules.
- Business-policy decisions are not disguised as technical tasks.
- Testing tasks verify measurable outcomes rather than only implementation details.
- Dependencies and ordering reflect actual prerequisites.
- No task silently expands scope beyond the approved specification and plan.

## Output

Report findings with severity, task identifier, violated check, evidence, and correction. Identify blocked tasks separately.

Finish with `XmasDev Task Guard: PASS`, `PASS WITH WARNINGS`, or `FAIL`.
