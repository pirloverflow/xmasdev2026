<!--
Sync Impact Report
Version change: unversioned -> 1.0.0.
Rationale: first versioned constitutional baseline; MAJOR semantic correction of
inherited module/layout prescriptions and the cross-module SQL read exception.
Modified principles:
- DB-000: constitutional authority and explicit amendment requirements.
- DB-001/DB-002: SQL Server 2025 and EF Core retained; transport storage scoped explicitly.
- DB-003/DB-004/DB-005: Pirloverflow.SaaS ownership, pure Domain and no cross-module SQL.
- DB-003a/DB-006/DB-006a: centralized Pirloverflow.SaaS.Migrations, separate context
  history tables, generated migrations and preservation of existing migration history.
- DB-007: Chain-of-custody data remains append-only -> Original evidence and decision
  history remain append-only; no foreign custody/event-store implementation is required.
- DB-008/DB-009: host-owned configuration and real-SQL validation retained and clarified.
Added sections: Core Principles; Architecture Constraints; Development Workflow and
Quality Gates; Governance; semantic version and amendment metadata.
Removed sections: incorrect file-location instructions; foreign business-module and
custody-event-store prescriptions; obsolete solution-folder/project naming; conflicting
module-local migration instructions; cross-module SQL read escape hatch.
Follow-up TODOs:
- TODO(RATIFICATION_DATE): the original adoption date is not recorded; do not infer it
  from commit dates or from this amendment.
- Re-evaluate dependent feature gates against this version in their own workflow;
  no feature artifact, memory, template or command is modified by this amendment.
This report is review scratch material and MUST be removed before committing the amendment.
-->

# XmasDev2026 Constitution

This constitution governs the educational XmasDev2026 project and its approved
`Pirloverflow.SaaS` solution. It preserves one persistence stack and explicit business
ownership without importing unrelated modules from earlier architecture examples.

The maintainer-requested amendment dated 2026-11-17 formally adopts the Children baseline
and the approved SantaClaus integration decisions. It does not assert that the planned
application is implemented, deployed or validated.

## Core Principles

### DB-000 - The constitution is authoritative

The rules in this file MUST constrain:

- specifications;
- clarification outcomes;
- implementation plans;
- generated tasks;
- source code;
- tests;
- architecture fitness functions.

Conflicting memories, examples, carriers and plans MUST NOT override this constitution.
An exception to a mandatory rule requires an explicit amendment recorded here before a
compliance gate can pass. A future alignment task is not an amendment or a waiver.

Earlier references to a database-only, unversioned constitution describe the previous
revision. They MUST NOT be used to disregard this version.

### DB-001 - SQL Server 2025 is the application database engine

All application-owned durable state MUST use Microsoft SQL Server 2025:

- write-side persistence and aggregate state;
- read-side persistence (read models, projections, dashboards);
- inboxes, quarantine, evaluation jobs, outboxes and process-manager state;
- original evidence, accepted evaluations and decision history;
- any module-local lookup or reference data.

Plans MUST NOT introduce:

```text
EventStoreDB
MongoDB
PostgreSQL
SQLite (as a runtime store)
Cosmos DB
Redis (as a system of record)
```

or another application database engine without an explicit constitutional amendment.

Broker messages, broker-internal storage and Blob ownership/checkpoints are transport
infrastructure, not a second application database. Blob Storage MUST NOT hold business
state in place of SQL. A Service Bus emulator's private SQL Server 2022 dependency MUST
NOT host application data or relax the application's SQL Server 2025 requirement.

### DB-002 - Entity Framework Core is the only ORM

All application database access MUST go through Entity Framework Core against SQL Server 2025.

- EF Core is the single mapping and query technology for both write-side and read-side
  persistence.
- Do not introduce Dapper, NHibernate, raw `SqlCommand`/ADO.NET data access, or a second ORM.
- Raw SQL is allowed only through EF Core's own facilities (`FromSql`, `ExecuteSql`,
  migration SQL) and only where a set-based operation or migration genuinely needs it.

The provider MUST be `Microsoft.EntityFrameworkCore.SqlServer`. Its package version MUST
be managed centrally in `src\Directory.Packages.props`, like other dependencies.

### DB-003 - DbContext per module, owned by Infrastructure

Each persisting business module MUST own one `DbContext`, defined in its Infrastructure
project:

```text
src\<ModuleName>\Pirloverflow.SaaS.<ModuleName>.Infrastructure\
  <ModuleName>DbContext.cs
  Configurations\
  InfrastructureHelper.cs
```

Rules:

- Modules MUST NOT share a `DbContext`.
- A module's `DbContext` MUST NOT map entities owned by another module.
- Entity mapping MUST live in `IEntityTypeConfiguration<T>` classes, not in data
  annotations on Domain types or inline in `OnModelCreating` beyond applying configurations.
- `InfrastructureHelper.cs` MUST register the `DbContext` (via `AddDbContext` /
  `AddDbContextFactory`) and the repositories that wrap it.

### DB-003a - Migrations are centralized in a dedicated migrations project

Generated migrations and context-specific model snapshots MUST be hosted in the single
project `src\Pirloverflow.SaaS.Migrations`, with assembly name `Pirloverflow.SaaS.Migrations`.
Module-specific directories inside that project preserve ownership; they are not separate
migration projects.

Rules:

- Migrations MUST reference the Infrastructure projects whose contexts they migrate.
- Infrastructure MUST NOT reference Migrations at compile time. The runtime
  `MigrationsAssembly` setting selects the centralized assembly without a reference cycle.
- `DbContext` and `IEntityTypeConfiguration<T>` types MUST remain in the owning module's
  Infrastructure project, not in Migrations.
- Generated migration files MUST NOT be placed in a module's own
  `Infrastructure\Migrations` directory.
- Runtime configuration, design-time configuration and migration commands MUST agree on
  assembly, target context, database connection and migration-history table.

**Explicit architecture decision, 2026-11-17:** Children and SantaClaus share `dbo` and
the central migration assembly, but MUST use separate EF history tables:

| Context owner | EF migration-history table |
|---------------|----------------------------|
| Children | `dbo.ChildrenEfMigrationsHistory` |
| SantaClaus | `dbo.SantaClausEfMigrationsHistory` |

Separate history tables do not authorize separate migration assemblies or databases.
This decision replaces the former `XmasDev2026.Migrations` naming and `/80 Infrastructure`
layout prescription and explicitly records the context-history distinction required by C1.
It preserves centralized migration ownership and requires no custody event-store project.

### DB-004 - Domain stays persistence-ignorant

Domain MUST NOT reference EF Core, `Microsoft.Data.SqlClient`, Infrastructure or Azure SDKs.

Consequences:

- Aggregates, entities and value objects MUST carry no EF attributes, no `DbSet` awareness and
  no persistence-driven shape compromises.
- Application command handlers MUST depend on repository/transaction abstractions, not on
  `DbContext` or transport/provider SDKs.
- Query services MUST use module-owned abstractions implemented by Infrastructure.
  A separate ReadModel project is not required.
- Muflone aggregates MUST retain domain behavior and explicit state restoration.
  Muflone does not mandate event sourcing or a separate event-store service.
- Architecture tests MUST assert the forbidden dependencies.

### DB-005 - Shared schema, module-owned DbContexts, centralized migrations

Application tables MUST share the single schema `dbo`; isolation is enforced by ownership,
not by per-module SQL schemas.

Children and SantaClaus MUST own distinct tables and contexts in that schema.

Rules:

- Every table a module owns MUST live in `dbo` (set as the default schema of the
  module's `DbContext`).
- Reads and writes MUST go through the owning module's persistence abstractions.
  Cross-module SQL reads, writes, joins, shared contexts and use of another module's
  `DbContext` are forbidden, including read-only access.
- Cross-module references MUST use stable identifiers, not foreign keys into another
  module's tables.
- Necessary external facts MUST arrive through the approved integration contracts.
- Migrations MUST remain centralized as defined in DB-003a.

The former read-only cross-context escape hatch is explicitly withdrawn: a shared
database is not a shared business model or permission to bypass module contracts.

### DB-006 - Migrations are the only way to change the schema

- Every schema change MUST be an EF Core migration in the centralized
  `Pirloverflow.SaaS.Migrations` project.
- Hand-applied SQL scripts outside the migration pipeline and `EnsureCreated()` in
  production code paths are forbidden.
- Migration application strategy (at host startup or via deployment pipeline) is decided per
  environment. Plans and tasks MUST include migration work when they change persisted state.
- Migrations MUST be EF Core-generated, checked in, deterministic and reviewable, with one
  migration per logical change except for the explicit re-baselining rule below.
- Migration execution MUST identify the target context and preserve each context's history.
  APIs MUST NOT report database readiness before their required migrations complete.

### DB-006a - Squashed, versioned baselines require an explicit re-baseline

Prior incremental migrations MAY be squashed into an explicitly named, versioned baseline
only when no production migration history must be preserved and the database can be rebuilt.

- The squashed migration MUST still be EF Core–generated, checked in, deterministic, and
  reviewable — never hand-written SQL.
- Squashing MUST NOT change the effective schema as a side effect; it re-expresses the same model
  as fewer files. Any accompanying schema or governance decision MUST be recorded separately,
  not hidden in the squash.
- A re-baseline MUST be intentional, not automatic per commit or application release.
- Existing deployed histories MUST NOT be rewritten or replaced to accommodate a source port.
  Empty scaffolding MUST NOT be described as an existing migration chain.

### DB-007 - Original evidence and decision history remain append-only

- Original letter and registered-wish wording MUST remain immutable.
- Accepted evaluations, reviews, decisions and their corrections MUST retain append-only
  evidence of actor, UTC time, reason and relevant causation.
- Corrections MUST append history rather than update or delete the original evidence.
- Current aggregate state and derived views MAY be updated through domain behavior;
  append-only history MUST NOT be confused with a requirement for event sourcing.
- Business changes, history and required outbox records MUST commit atomically in the
  owning module's SQL transaction. External publication follows commit.
- Derived views MUST have a documented rebuild or reconciliation path from owned state
  and recorded facts.
- Where a feature requires tamper-evidence, its plan MUST evaluate SQL Server's native
  ledger/append-only facilities before proposing a custom mechanism.

This preserves the applicable integrity principle without requiring a forensic custody
domain, a custody event store or unrelated projections.

### DB-008 - Connection strings and configuration

- Backend hosts MUST own connection-string configuration; module code MUST NOT hard-code it.
- The canonical application database connection name MUST be `SqlServer`, resolved through
  host configuration in Infrastructure registration.
- Children and SantaClaus MUST share the application SQL Server database and `dbo` schema
  while retaining the ownership boundaries in DB-005.
- Aspire resource names and connection-name mapping MUST be explicit.
- Web hosts MUST NOT receive database or broker secrets.
- Credentials, tokens and private certificates MUST NOT be committed. Use environment
  configuration or the platform secret store.

### DB-009 - Tests must certify the technology they exercise

- Domain and command-handler unit tests MUST remain infrastructure-free:
  fake/in-memory repository abstractions, no `DbContext`, no SQL Server.
- The EF Core InMemory provider MUST NOT be used to certify SQL Server behavior; it MUST NOT
  appear in tests that validate persistence semantics.
- Integration tests that certify persistence MUST use real SQL Server 2025, normally a
  local container. CI persistence jobs MUST provision the same engine generation.
- Architecture tests MUST cover persistence/layer dependencies, module isolation,
  migration-project direction and the permitted storage stack.
- Emulator and test-adapter results MUST NOT be presented as evidence of live Azure
  ownership, retention, authorization or Foundry availability.

## Architecture Constraints

### Approved solution and module boundaries

The solution MUST follow the approved Children layout:

```text
Pirloverflow.SaaS.slnx
src\
  Directory.Packages.props
  Children\Pirloverflow.SaaS.Children.{Web,WebApi,Contracts,Domain,Application,Infrastructure}\
  SantaClaus\Pirloverflow.SaaS.SantaClaus.{Web,WebApi,Contracts,Domain,Application,Infrastructure}\
  Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\
  Contracts\Pirloverflow.SaaS.SantaClaus.IntegrationEvents\
  Pirloverflow.SaaS.Migrations\
  Pirloverflow.SaaS.ServiceDefaults\
  Pirloverflow.SaaS.AppHost\apphost.cs
```

Brace groups abbreviate separate projects, not literal directory names. Projects MUST have
corresponding behavior or a justified technical responsibility; this layout is not a claim
that those projects already exist on the active branch.

- Children and SantaClaus are the approved business modules. Elfi and Renne are integration
  actors/capabilities, not automatically authorized new modules or deployable services.
  Adding a business module requires an explicit constitutional amendment.
- Each module's Web MUST use its own Contracts and ServiceDefaults, not Domain,
  Application or Infrastructure. WebApi composes Application and Infrastructure.
- Application MUST use Domain and neutral abstractions. Infrastructure implements
  persistence, transport and inference adapters.
- Independent IntegrationEvents projects are the only shared module-specific compile-time
  contracts between the business modules. DTO/event projects MUST NOT expose aggregates,
  EF types or implementation references.
- The runtime baseline MUST remain .NET 11, Blazor Interactive Server, ASP.NET Core
  Minimal APIs, Muflone and the file-based Aspire AppHost with ServiceDefaults.
- The fewest justified Aspire-orchestrated processes MUST be used. SantaClaus WebApi
  initially hosts intake, evaluation, outbox, monitoring and SignalR lifecycles; a separate
  Worker or inference host requires an explicit runtime justification in the plan.

### Approved integration and decision authority

- Children MUST register the original submission and stable child/wish references.
  SantaClaus MUST NOT invent source identities or match them by email.
- Children MUST publish CloudEvents directly to Azure Event Hubs. SantaClaus MUST start
  its subscription with the backend host and stop it cleanly.
- A SantaClaus receive-HTTP endpoint or Service Bus-to-Event Hubs bridge MUST NOT replace
  that boundary. Web-to-own-WebApi HTTP does not authorize inter-module HTTP coupling.
- Microsoft Agent Framework with Foundry MUST provide evaluation proposals, not approval
  authority. Santa alone authorizes fulfillment; PirlOverflow may review and recommend.
- Informational evaluation and explicit approval MUST remain distinct facts. Operational
  notifications to Elfi and the Elfi-to-Renne handoff MUST use Azure Service Bus.
- Consumers MUST persist inbox/application state or quarantine before acknowledging safe
  progress. Outbound facts MUST use a transactional outbox and stable event identities.
- Technical retries, exhaustion and provider failures MUST NOT create business rejection,
  cancellation, approval or non-fulfillment decisions.
- SignalR updates MUST supplement authoritative HTTP snapshots, not replace durable state
  or be treated as proof of downstream processing.

### Configuration, identity and educational safety

- Only fictional children, letters and synthetic data are permitted.
- SantaClaus Web/API/hub access MUST use the approved Microsoft Entra ID identity boundary
  with server-side authorization. Client-supplied actor or role fields MUST NOT grant authority.
- Authentication and inference test adapters MUST remain test-only, never production fallbacks.
- Telemetry MUST use identifiers and safe diagnostic codes. Raw letters, emails, prompts,
  model responses, tokens and secrets MUST NOT be exported as telemetry.
- AppHost MUST make resources and configuration explicit. Local startup MUST NOT silently
  provision Azure resources.
- Package/model selection and compatibility evidence belong in feature plans; this
  constitution does not certify deployment availability, capacity or successful execution.

## Development Workflow and Quality Gates

### Specifications, plans and tasks

- Specifications MUST describe outcomes, ownership and invariants. They MAY record
  explicitly approved technology constraints without inventing new architecture.
- Plans MUST cite this constitution's version and identify owned contexts/tables, `dbo`,
  central migration assembly, per-context history, dependency directions and transports.
- Plans MUST keep contexts/configurations in Infrastructure and generated migrations in
  Migrations; those locations MUST NOT be conflated.
- Tasks that change persistence MUST include EF mappings, generated central migrations,
  Infrastructure registration and real-SQL validation. Dependencies MUST be managed centrally.
- Plans and tasks MUST include relevant contract, isolation, recovery and authorization
  verification without treating synthetic fixtures as functioning downstream departments.
- Unresolved constitutional conflicts MUST block a PASS gate and implementation.
  A plan MUST NOT mark a conflict justified solely by an intention to amend this file later.

### Review and evidence

Reviewers and architecture guards MUST verify:

- the SQL Server 2025/EF Core stack and DB-001 transport-storage distinction;
- ownership of contexts, mappings and tables, with no cross-module SQL access;
- Domain purity and the permitted layer/project reference directions;
- central migrations, separate context histories and no inverse Infrastructure reference;
- append-only original/decision evidence and atomic state/history/outbox changes;
- real SQL Server tests for persistence behavior and explicit limits of emulator evidence;
- explicit human authority, technical failure visibility and secret-safe observability.

Findings MUST name the violated rule and affected artifact. Design validation, source builds,
local runtime tests and live-service tests MUST be reported as distinct evidence levels.
No successful design review implies that application code or cloud resources already work.

## Governance

This file is the project constitution at `.specify\memory\constitution.md`, not a copy of the
database-memory file. It supersedes conflicting technical prescriptions in older architecture
and database memories. Their compatible isolation, layering and integrity guidance remains
applicable; their old service tree, Azure SQL/per-module-schema examples and HTTP/Service Bus-only
transport restriction MUST NOT override the explicit decisions here.

Domain carriers continue to define business responsibilities within these boundaries.
No legacy example authorizes unrelated business modules, custody workflows or an event store.

The 2026-11-17 amendment records the maintainer-approved
[SantaClaus carrier](domain/santaclaus-domain-carrier.md) and subsequent choices captured in
[research](../../specs/001-santaclaus-infrastructure/research.md). It adopts the
`Pirloverflow.SaaS` Children baseline, shared `dbo`, module ownership, central migrations
with separate context histories, Event Hubs intake and Service Bus operational events.
These are explicit constitutional decisions, not per-plan waivers.

Amendments MUST document the requested change, rationale, affected rules and compatibility
impact, and MUST receive explicit maintainer approval. They MUST update this file before
dependent compliance gates claim conformance. Templates and commands read the constitution
at runtime; their source files MUST NOT be changed by this constitution workflow.

Versioning MUST follow semantic versioning:

- MAJOR for backward-incompatible rule removals or redefinitions;
- MINOR for new principles/sections or materially expanded compatible guidance;
- PATCH for non-semantic clarifications and corrections.

The previous document was unversioned. Version 1.0.0 is the first versioned baseline and
records the semantic replacement of inherited incompatible prescriptions, not a claim about
an unknown earlier version. Every subsequent amendment MUST increment the version and
record its ISO amendment date. Plans and reviews MUST re-evaluate compliance when affected
rules change; this amendment does not retroactively grant a PASS to earlier feature gates.

TODO(RATIFICATION_DATE): The original adoption date is not recorded. Confirm it from an
authoritative project decision; neither the prior commit date nor this amendment date
establishes historical ratification. This missing historical date does not suspend the
mandatory rules explicitly adopted by the current amendment.

**Version**: 1.0.0 | **Ratified**: TODO(RATIFICATION_DATE) | **Last Amended**: 2026-11-17
