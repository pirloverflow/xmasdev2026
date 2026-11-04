---
name: speckit-xmasdev-sdd-task-guard
description: "Validate task traceability and enforce approved architecture and persistence rules"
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

Read the active assessment artifacts, specification, clarification log, plan,
supporting design artifacts, `tasks.md`, and:

- `.specify/memory/architecture/xmasdev2026-module-structure.md`
- `.specify/memory/database/xmasdev2026-database.md`

Read the constitution only when it is ratified and clearly applies to
XmasDev2026. Report and ignore placeholder or other-project content.

If no task list exists or either XmasDev2026 architecture memory is missing,
return `XmasDev Task Guard: BLOCKED`.

## Checks

- Each implementation task traces to a requirement, plan element, contract, AR/DB memory rule, or necessary validation activity.
- Tasks do not implement unresolved assumptions as facts.
- Tasks that depend on unanswered business decisions are blocked or explicitly deferred.
- Stakeholder-specific behavior is covered where specified.
- Material multilingual, multi-format, timing, ambiguity, and failure scenarios have validation tasks when in scope.
- Tasks implement the approved distributed/Aspire architecture without representing it as a business requirement.
- New services include the standard projects, solution/AppHost registration, ServiceDefaults, health checks, explicit contracts, and architecture tests required by the plan.
- Cross-service tasks use HTTP or Azure Service Bus and never add implementation-project references or shared database access.
- Persistence tasks use Azure SQL and EF Core with service-owned schemas, migrations, history, outbox/inbox, idempotency, and real SQL Server integration tests when applicable.
- AI tasks keep model integration in Infrastructure and do not grant AI business authority.
- Frontend tasks use approved APIs and do not connect directly to Azure SQL or Service Bus.
- Observability tasks propagate trace context, LetterId, WishId, message, correlation, and causation identifiers.
- The deliberate production failure has deterministic configuration, telemetry, end-to-end validation, and reset tasks.
- Tasks do not introduce unapproved identity, privacy, retention, access, scaling, or real-data rules.
- All fixtures, seeds, demos, and tests use synthetic fictional data.
- Business-policy decisions are not disguised as technical tasks.
- Testing tasks verify measurable outcomes, architecture boundaries, contract compatibility, duplicate delivery, migration behavior, and the Aspire-composed journey.
- Dependencies and ordering reflect actual prerequisites.
- No task silently expands scope beyond the approved specification and plan.

## Output

Report findings with severity, task identifier, violated check or AR/DB rule,
evidence, and correction. Identify blocked tasks separately.

Finish with `XmasDev Task Guard: PASS`, `PASS WITH WARNINGS`, or `FAIL`.
