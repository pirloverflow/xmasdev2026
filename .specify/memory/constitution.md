<!--
Sync Impact Report
Version change: 3.0.0 -> 4.0.0 (fresh-environment Children demo exception)
Modified principles: DB-003b; plan and task persistence rules.
Added sections: none.
Removed sections: none.
Follow-up TODOs: confirm the original ratification date (not recorded in the source).
Affected artifacts: feature 005 plan and tasks.
Existing module boundaries, SQL Server and EF Core requirements are unchanged.
Feature 005 starts in an empty dedicated environment without data transition;
other workflows retain their transition guarantees.
-->

# Pirloverflow.SaaS Constitution

## Core Principles

### I. Children owns letter submission

The application has two business modules: `Children` and `SantaClaus`.
`Children` MUST allow a child to send a Christmas letter to Santa Claus and MUST own
the submission of that letter. An admitted submitted letter MUST be published as an
integration event containing the information SantaClaus needs to read it, except for
the best-effort Children demonstration explicitly authorized by DB-003b.
Children MUST NOT own or initiate gift production.

### II. SantaClaus owns letter reading and gift production

`SantaClaus` MUST consume submitted-letter integration events, allow Santa Claus to read
the received letters, and allow him to start production of the requested gifts.
Reading letters MUST use SantaClaus-owned state populated from events, not queries into
Children. Starting gift production is a SantaClaus responsibility and MUST NOT require
calling Children.

### III. Event-only integration and independent modules

Children and SantaClaus MUST communicate exclusively through integration events.
Neither module MAY reference the other's projects, assemblies, domain types, services,
repositories, or DbContext. Direct method calls, HTTP/RPC calls, facades, shared mutable
state, and cross-module database queries are forbidden.

Integration-event contracts MUST be independent of both modules' implementations.
Each module MUST own its event handlers and local state. Event consumers MUST tolerate
duplicate delivery without duplicating received letters or gift-production effects.
This isolation allows each module to evolve without depending on the other's internals.

## Persistence Constraints

### Purpose and authority

The following rules define the mandatory database and data-access technology for
Pirloverflow.SaaS. Specifications, plans, task lists, implementations, tests, and architecture
fitness functions MUST respect them together with the module boundaries above.

This constitution lives at `.specify/memory/constitution.md` and takes precedence over
conflicting architecture memories, examples, and earlier plans.

### Decisions

Two decisions are fixed project-wide:

```text
Database engine : Microsoft SQL Server 2025
ORM             : Entity Framework Core
```

These decisions apply to Children and SantaClaus and to any supporting persistence.
Introducing another business module requires an explicit constitutional amendment.

---

### Database Rules

### DB-000 — Persistence constraints are authoritative

The rules in this file are authoritative for persistence technology in Pirloverflow.SaaS.

They must constrain:

- specifications;
- clarification outcomes;
- implementation plans;
- generated tasks;
- source code;
- tests;
- architecture fitness functions.

Where an earlier memory file, research document, or plan names a different storage technology
(for example EventStoreDB or MongoDB) as an example or as a decision, this file supersedes it.
New plans must not wire EventStoreDB, MongoDB, or any other database engine.

If an artifact conflicts with this file, the artifact is architecturally misaligned.

---

### DB-001 — SQL Server 2025 is the only database engine

All Pirloverflow.SaaS persistence uses Microsoft SQL Server 2025:

- write-side persistence (letters, gift-production state, event streams);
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

### DB-002 — Entity Framework Core is the only ORM

All application database access MUST go through Entity Framework Core against SQL Server 2025.

- EF Core is the single mapping and query technology for both write-side and read-side
  persistence.
- Do not introduce Dapper, NHibernate, raw `SqlCommand`/ADO.NET data access, or a second ORM.
- Raw SQL is allowed only through EF Core's own facilities (`FromSql`, `ExecuteSql`,
  migration SQL) and only where a set-based operation or migration genuinely needs it,
  except for the package-provided Children event-store bootstrap under DB-003b.

The provider MUST be `Microsoft.EntityFrameworkCore.SqlServer`. Its package version MUST
be managed centrally in `src\Directory.Packages.props`, like other dependencies.

---

### DB-003 — DbContext per module, owned by Infrastructure

Except for the Children Muflone event store under DB-003b, each persisting business
module MUST own one `DbContext`, defined in its Infrastructure project:

```text
src/<ModuleName>/Pirloverflow.SaaS.<ModuleName>.Infrastructure/
├── <ModuleName>DbContext.cs
├── Configurations/            (IEntityTypeConfiguration<T> classes)
└── InfrastructureHelper.cs    (DbContext + repository DI registration)
```

Rules:

- Modules MUST NOT share a `DbContext`; DB-003b permits a package-provided context
  dedicated to the Children event store.
- A module's `DbContext` MUST NOT map entities owned by another module.
- Entity mapping MUST live in `IEntityTypeConfiguration<T>` classes, not in data
  annotations on Domain types or inline in `OnModelCreating` beyond applying configurations.
- `InfrastructureHelper.cs` MUST register the `DbContext` (via `AddDbContext` /
  `AddDbContextFactory`) and the repositories that wrap it.

### DB-003a - Migrations are centralized in a dedicated migrations project

*(Amendment, feature `008-consolidate-migrations`; promoted from opt-in to mandatory default
alongside DB-005.)* Except for the Children event store under DB-003b, a module still owns its
`DbContext` and its `IEntityTypeConfiguration<T>` classes in its own Infrastructure
project. The **generated migration files** for module-owned contexts are hosted together
in a single dedicated migrations project, `Pirloverflow.SaaS.Migrations`, under the
`/80 Infrastructure` solution folder, instead of in each module's own
`Infrastructure/Migrations/` folder.

Rules:

- `Pirloverflow.SaaS.Migrations` references the module `Infrastructure` projects whose migrations it
  hosts, so it can reach their `DbContext`s and configurations. Module `Infrastructure` projects do
  **not** reference `Pirloverflow.SaaS.Migrations` back (no cycle) — the link from `DbContext` to its
  migrations is the runtime `MigrationsAssembly` setting, not a compile-time reference:

  ```csharp
  services.AddDbContext<TContext>(options =>
      options.UseSqlServer(connectionString,
          sql => sql.MigrationsAssembly("Pirloverflow.SaaS.Migrations")));
  ```

- `Pirloverflow.SaaS.Migrations` MUST NOT reference `Pirloverflow.SaaS.EventStore.SqlPersistence` and MUST
  NOT contain any `EventStoreContext` migration. The event store of that separate project keeps
  its own migrations and history. The Muflone package bootstrap authorized for Children is
  governed by DB-003b and does not require a separate Muflone migration project.
- `Pirloverflow.SaaS.Migrations` MUST NOT contain `DbContext` or `IEntityTypeConfiguration<T>` types —
  those stay in the owning module's Infrastructure project (this rule, first paragraph).
- This is the mandatory default for every module, including a brand-new module: a plan MUST NOT
  place generated migrations back inside a module's own `Infrastructure/Migrations/` folder.
  The only exception authorized here is the Children Muflone event-store bootstrap in DB-003b;
  other exceptions require an explicit amendment.

### DB-003b — Children Muflone event-store exception

For the Children letter-registration event store, the module MAY use
`Muflone.Persistence.Sql` repository and registration APIs directly, including the
package-provided `EventStoreContext` and `AddEventstoreSqlPersistence(..., ensureSchema: true)`.
The package context is dedicated to Children; it MUST NOT be shared with SantaClaus or
access SantaClaus-owned tables. Children is not required to define `ChildrenDbContext`
solely to persist those events.

The package's schema bootstrap MAY create its own event-store tables at startup without
central EF migrations. This exception is limited to the package's event-store schema:
any other Children persistence MUST still comply with DB-003, DB-003a and DB-006.
If Children needs a separate module-owned context for other persisted state, it MAY
coexist with the dedicated Muflone context, without sharing either context across modules.
The exception does not authorize an additional database engine, ORM, or unrestricted
runtime schema changes.

Plans MUST verify the actual package APIs, dependency injection, configuration,
schema ownership and database permissions. Except for the fresh-environment
demonstration below, they MUST provide a non-destructive transition for existing
event history and operational data and preserve event identity. Plans MUST include
tests for the package's real behavior.
Startup MUST fail explicitly if required schema or permissions are unavailable; it
MUST NOT report readiness before required initialization completes.

For the synthetic-data demonstration in feature `005-analyze-letter-events` only,
the maintainer authorizes best-effort processing: registration retries MAY create
distinct events, and analysis and integration-event delivery MAY be lost after a
failure without automatic recovery. Persistent analysis jobs and an outbox are not
required for this demonstration. Confirmed registration facts MUST remain durable,
and detected failures MUST be observable without exposing sensitive content.
SantaClaus MUST still tolerate duplicate deliveries without duplicating received
letters or gift-production effects. Other features do not inherit this exception.
The demonstration MUST use a dedicated, initially empty environment. It does not
require migration or transition checks for previous data or jobs. This exception
does not authorize deleting or modifying existing databases or resources. Any use
of existing data remains subject to the non-destructive transition requirement.

---

### DB-004 — Domain stays persistence-ignorant

The existing layer rules (module-structure memory AR-010 / AR-015) extend to EF Core:

Forbidden references:

```text
Domain → Microsoft.EntityFrameworkCore.*
Domain → Microsoft.Data.SqlClient
Domain → Pirloverflow.SaaS.<ModuleName>.Infrastructure
```

Consequences:

- Aggregates, entities and value objects MUST carry no EF attributes, no `DbSet` awareness and
  no persistence-driven shape compromises.
- Command handlers depend on repository abstractions (for example Pirloverflow.SaaS.EventStore.Core's
  `IRepository` or a module-owned repository interface), never on a `DbContext` directly.
- Read-model query services (ReadModel project) access data through abstractions registered
  by Infrastructure; the `DbContext` type itself is an Infrastructure concern.
- Architecture fitness functions must assert that Domain has no dependency on
  `Microsoft.EntityFrameworkCore` or `Microsoft.Data.SqlClient`, exactly as they already
  assert independence from other infrastructure frameworks.

---

### DB-005 — Shared schema, module-owned DbContexts, centralized migrations

Module isolation is NOT enforced inside the database with SQL Server schemas: every module
shares a single schema, `dbo`:

```text
Children   → schema [dbo]
SantaClaus → schema [dbo]
```

Rules:

- Every table a module owns MUST live in `dbo` (set as the default schema of the
  module's `DbContext`).
- Each module owns one `DbContext`, used to read and write that module's own entities
  (DB-003), except for the dedicated Children Muflone event-store context under DB-003b.
  Writes to a table always go through a context dedicated to the module that owns it.
- A module's `DbContext` MUST NOT read or write tables owned by another module.
  SantaClaus stores its own received-letter representation from integration events;
  it MUST NOT map or query Children-owned tables, even read-only.
- No foreign keys across module-owned tables. Cross-module references are stored as strongly
  typed ID values (per AR-005 / AR-017), not as database-enforced relationships into another
  module's tables. Cross-module information is resolved exclusively through events.
- EF Core migrations for module-owned contexts are managed together in the single
  dedicated project `Pirloverflow.SaaS.Migrations` (DB-003a), not scattered across per-module
  `Infrastructure/Migrations/` folders. DB-003b governs package-owned bootstrap.

---

### DB-006 — Migrations are the only way to change the schema

- Every schema change is an EF Core migration, hosted in the centralized `Pirloverflow.SaaS.Migrations`
  project per DB-003a, except the package-provided Children event-store bootstrap authorized in
  DB-003b.
- No hand-applied SQL scripts outside the migration pipeline, and no EF Core
  `Database.EnsureCreated()` in production code paths. The package bootstrap in
  DB-003b is the only authorized runtime schema-creation exception.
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
  as fewer files. Any schema decision made alongside a re-baseline MUST be recorded
  explicitly, not silently folded into the squash.
- A new `V<n>_<Label>` baseline is cut only on an intentional re-baseline decision, not
  automatically per commit or per application release.

---

### DB-007 — Recorded events remain immutable

SQL Server does not weaken the event-only integration boundary:

- Persisted event-history records are append-only: inserts only, no `UPDATE`/`DELETE`.
- Received-letter projections are populated by SantaClaus event handlers, never by
  Children writing directly into SantaClaus-owned tables.
- Event-derived read models stay denormalized and MUST be
  rebuildable from the recorded events/history.
- Where tamper-evidence is required, prefer SQL Server ledger/append-only capabilities over
  hand-rolled mechanisms; the requirement itself comes from the feature's specification.

---

### DB-008 — Connection strings and configuration

- Connection strings are owned by the REST host configuration
  (`appsettings.json` / environment), never hard-coded in module code.
- The canonical connection string name is `SqlServer`; modules read it through
  `IConfiguration` inside their Infrastructure registration. For DB-003b, the host
  MAY supply the same Children database connection through the configuration key
  required by the Muflone package; credentials MUST remain outside source control.
- Modules share one SQL Server database (shared schema, isolated ownership per DB-005) unless an explicit
  architecture decision splits a module into its own database.
- Secrets (credentials) never live in the repository; use environment variables or the
  platform secret store.

---

### DB-009 — Testing rules

- Domain and command-handler tests remain infrastructure-free:
  fake/in-memory repository abstractions, no `DbContext`, no SQL Server.
- The EF Core InMemory provider MUST NOT be used to certify SQL Server behavior; it MUST NOT
  appear in tests that validate persistence semantics.
- Integration tests that exercise real persistence run against real SQL Server 2025 — a
  local container is the standard approach:

  ```powershell
  docker run --rm -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=<dev-password>" -p 1433:1433 mcr.microsoft.com/mssql/server:2025-latest
  ```

- CI pipelines that run persistence-touching tests must provision a SQL Server service
  container.
- Architecture tests must cover the DB-004 forbidden references.

---

## Development Workflow

### Rules for `spec.md`

Specifications MUST assign letter submission to Children and letter reading and
gift-production initiation to SantaClaus. Cross-module interactions MUST be expressed
as events, never as direct calls or shared data access.

Specifications stay technology-agnostic: they must not name SQL Server or Entity Framework.
They describe outcomes (what is recorded, what must be immutable, what is queried), and this
file answers how those outcomes are persisted.

### Rules for `plan.md`

Plans MUST identify event producers, consumers, and independent integration contracts.
They MUST NOT introduce project references between Children and SantaClaus.

A generated plan that touches persistence must:

- name SQL Server 2025 and EF Core as the persistence stack (citing this file);
- place the module-owned `DbContext` and entity configurations in Infrastructure and
  generated migrations in `Pirloverflow.SaaS.Migrations` (DB-003, DB-003a), except
  for the Children Muflone event store under DB-003b;
- for DB-003b, document package configuration and bootstrap, context ownership,
  permissions, idempotency, recovery and verification; document the non-destructive
  transition except for the fresh-environment demonstration authorized by DB-003b;
- declare the module schema (DB-005);
- keep Domain persistence-ignorant (DB-004);
- not introduce any other database engine or ORM (DB-001, DB-002).

A plan that wires EventStoreDB, MongoDB, Dapper, or any other store violates this memory.

### Rules for `tasks.md`

Tasks MUST include coverage of letter submission, event consumption, letter reading,
and starting gift production when those behaviors are in scope. Architecture checks
MUST reject direct references and cross-module database access. Integration tests MUST
cover event-contract compatibility and duplicate delivery without duplicated effects.

Expected persistence tasks for module-owned contexts include:

```markdown
- [ ] Add `Microsoft.EntityFrameworkCore.SqlServer` version to `src/Directory.Packages.props`.
- [ ] Create `<ModuleName>DbContext` in `Pirloverflow.SaaS.<ModuleName>.Infrastructure`.
- [ ] Add `IEntityTypeConfiguration<T>` mappings under `Infrastructure/Configurations/`.
- [ ] Add the initial EF Core migration under the centralized `Pirloverflow.SaaS.Migrations` project
      (DB-003a), not the module's own `Infrastructure/Migrations/` folder.
- [ ] Register the DbContext and repositories in `InfrastructureHelper.cs`.
- [ ] Extend architecture tests: Domain has no dependency on EntityFrameworkCore/SqlClient.
- [ ] Add SQL Server service container to CI for persistence-touching tests.
```

Do not generate tasks that add MongoDB collections, EventStoreDB streams, or a second ORM.
For DB-003b, tasks MUST instead include the exception-specific verification and,
except for its fresh-environment demonstration, the non-destructive transition
required by that rule; do not require a separate `ChildrenDbContext` solely for
the Muflone event store.

---

### Guardrail Expectations

A database guard must check that:

- no project references a database driver other than the EF Core SQL Server provider;
- no application-owned `DbContext` lives outside a module's Infrastructure project;
  DB-003b permits the package-provided context dedicated to the Children event store;
- no `DbContext` reads or writes another module's tables (DB-005);
- Children and SantaClaus have no direct project, assembly, or runtime dependencies on
  one another, and communicate exclusively through integration events;
- Domain projects do not reference `Microsoft.EntityFrameworkCore` or
  `Microsoft.Data.SqlClient`;
- every persisted-state schema change comes with an EF Core migration, except the
  package-provided Children event-store bootstrap under DB-003b;
- persisted event-history tables are written append-only;
- tests certifying persistence use real SQL Server, not the InMemory provider;
- the centralized migrations project does not reference, and does not contain migrations
  for, `Pirloverflow.SaaS.EventStore.SqlPersistence` / `EventStoreContext` (DB-003a, DB-007).

Expected failure report when violated:

```text
CRITICAL — Persistence stack violation

The plan introduces <technology> for persistence, but project memory mandates
SQL Server 2025 with Entity Framework Core.

Violates:
DB-001 — SQL Server 2025 is the only database engine.
DB-002 — Entity Framework Core is the only ORM.
```

---

### Relationship with Other Memories

- The module-structure memory (`AR-001`…`AR-018`) still governs where persistence code
  lives: Infrastructure owns wiring, Domain stays pure, ReadModel owns queries. This file
  only fixes which technology fills those slots.
- Where AR-010 lists "EventStore persister wiring; MongoDB collection setup" as example
  Infrastructure responsibilities, read them as "SQL Server / EF Core wiring" under this
  memory (DB-000 supersedes technology examples).
- References in other memories to obsolete business modules do not expand the approved
  module roster. Children and SantaClaus ownership and event-only isolation are defined
  by this constitution and override conflicting cross-module access rules.

---

### Final Persistence Principle

One engine, one ORM, and isolated ownership per module.

```text
Every byte Pirloverflow.SaaS persists lives in SQL Server 2025,
is mapped by Entity Framework Core,
and is owned by exactly one module, even when the database schema is shared.
```

## Governance

This constitution is authoritative for application-module responsibilities and integration
boundaries. Conflicting memories, specifications, plans, and tasks MUST be identified during
review and aligned before implementation; they MUST NOT silently override these rules.

Amendments MUST document the requested change, rationale, affected artifacts, and any
required migration. Maintainer approval is required before adopting an amendment.
Versions use semantic versioning: MAJOR for incompatible principle changes or removals,
MINOR for new principles or materially expanded guidance, and PATCH for non-semantic
clarifications. Version 1.0.0 establishes the first recorded version of this constitution.

Every specification, plan, task review, and pull request MUST check compliance with module
ownership, event-only communication, absence of direct references, and persistence isolation.
The temporary Sync Impact Report MUST be removed before committing the amendment.

TODO(RATIFICATION_DATE): Confirm the original adoption date; the previous file did not record it.

**Version**: 4.0.0 | **Ratified**: TODO(RATIFICATION_DATE) | **Last Amended**: 2026-12-07
