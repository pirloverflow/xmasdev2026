---
name: speckit-xmasdev-sdd-plan-guard
description: "Detect domain, architecture, and persistence drift in a generated plan"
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

Read the active assessment artifacts, specification, clarification log, active
`plan.md`, and:

- `.specify/memory/architecture/xmasdev2026-module-structure.md`
- `.specify/memory/database/xmasdev2026-database.md`

Read the constitution only when it is ratified and clearly applies to
XmasDev2026. Report and ignore placeholder or other-project content.

If no plan exists or either XmasDev2026 architecture memory is missing, return
`XmasDev Plan Guard: BLOCKED`.

## Checks

- Every major plan element traces to a specification requirement, an explicit technical necessity, or a cited architecture/database memory rule.
- The plan does not turn assumptions or unknowns into business rules.
- Santa Claus, elves, and children are not collapsed into one generic user when their needs differ.
- Technical components do not acquire unapproved authority over eligibility, priority, substitutions, production, preparation, or delivery.
- Multilingual and multi-format handling remains aligned with the specified outcome.
- The distributed system, Aspire, Azure SQL, EF Core, Service Bus, AI integration, and frontend experiences are treated as approved educational architecture constraints, not business necessities.
- The plan includes the AR-001 service-boundary table and creates the fewest justified services; actors and workflow stages are not mapped mechanically to services.
- Projects, names, references, AppHost, ServiceDefaults, frontends, contracts, and runtime communication comply with AR-002 through AR-023.
- AI remains an Infrastructure adapter behind an Application port and receives no business authority.
- Data ownership, schemas, DbContexts, migrations, history, outbox/inbox, idempotency, and SQL Server integration tests comply with DB-001 through DB-014.
- Cross-service collaboration uses HTTP or Azure Service Bus, never shared database access or implementation-project references.
- Only synthetic fictional data is used; any proposal for real personal data blocks the plan pending explicit governance.
- Data privacy, retention, identity, and access choices not fixed by approved artifacts remain unresolved rather than invented.
- Failure handling does not create silent defaults or success-shaped fallbacks.
- The deterministic production-failure scenario, end-to-end correlation, health checks, and OpenTelemetry behavior are planned.
- Tests cover measurable success criteria, material exception paths, architecture boundaries, contracts, persistence, duplicate delivery, and the Aspire-composed journey.

## Output

Report findings with severity, plan location, source requirement or memory rule,
drift, and required correction.

Finish with `XmasDev Plan Guard: PASS`, `PASS WITH WARNINGS`, or `FAIL`.
