---
name: speckit-xmasdev-sdd-structure-guard
description: "Validate distributed service boundaries against approved XmasDev2026 architecture memory"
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

Read the active specification, active plan, data model, contracts, tasks, and:

- `.specify/memory/architecture/xmasdev2026-module-structure.md`
- `.specify/memory/database/xmasdev2026-database.md`

Read the constitution only when it is ratified and clearly applies to
XmasDev2026. Report and ignore placeholder or other-project content.

If either XmasDev2026 architecture memory is missing, return
`XmasDev Structure Guard: BLOCKED`.

## Checks

1. The AR-001 boundary table justifies the fewest services needed for capability, data, integration, runtime, and educational concerns.
2. Stakeholder roles and workflow stages are not mechanically converted into services.
3. Repository layout, project naming, service layers, test projects, and solution registration follow AR-002, AR-003, AR-020, and AR-023.
4. Project references and cross-service dependencies follow AR-004 and use only publisher-owned contracts or generated HTTP clients.
5. Domain, Application, Infrastructure, Contracts, API/Worker, frontend, AppHost, and ServiceDefaults responsibilities follow AR-005 through AR-012.
6. Cross-service communication uses HTTP or Azure Service Bus and applies outbox/inbox and idempotency rules.
7. Workflow coordination and AI adapters preserve approved business authority.
8. Every persisted record has one service owner and follows the database memory's schema and migration rules.
9. Frontends use service APIs and do not access Azure SQL or Service Bus directly.
10. Health checks, trace propagation, LetterId/WishId correlation, and the deterministic fault scenario are structurally represented.
11. Shared building blocks remain small and technical; shared business kernels and shared DbContexts are absent.
12. Structure remains traceable from requirements to plan to tasks, while approved architecture constraints remain distinct from domain facts.
13. Any additional architecture rule not supported by an approved artifact is reported as a proposal rather than enforced.

## Output

Report violations with severity, artifact location, violated AR/DB rule, evidence,
and correction.

Finish with `XmasDev Structure Guard: PASS`, `PASS WITH WARNINGS`, or `FAIL`.
