<!--
Sync Impact Report
Version change: unversioned -> unversioned (project-name correction only)
Modified principles: none; project references renamed to XmasDev2026.
Added sections: none.
Removed sections: none.
Follow-up TODOs: none.
-->

# XmasDev2026 Database & ORM — Architecture Memory

## Purpose

This file defines the mandatory database and data-access technology for XmasDev2026.

It is an architecture memory file used by Spec Kit agents, Copilot, and reviewers to preserve
a single, consistent persistence stack across the modular monolith.

The module-structure memory answers:

```text
Where must ownership live in the solution?
```

This file answers:

```text
Which database and which data-access technology must every module use?
```

A generated specification, plan, task list, or implementation that introduces persistence
must respect this file.

---

## File location

This file belongs here:

```text
.specify/memory/database/xmasdev2026-database.md
```

It is global architecture memory, not a feature specification.

---

## Decisions

Two decisions are fixed project-wide:

```text
Database engine : Microsoft SQL Server 2025
ORM             : Entity Framework Core
```

These decisions apply to every XmasDev2026 module — business modules (CrimeScene,
PoliceStation, Laboratory, Archive, MasterData), supporting modules (Sagas, Dashboards), and
any new module introduced by a future specification.

---

# Database Rules

## DB-000 — Database memory is authoritative

The rules in this file are authoritative for persistence technology in XmasDev2026.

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

## DB-001 — SQL Server 2025 is the only database engine

All XmasDev2026 persistence uses Microsoft SQL Server 2025:

- write-side persistence (aggregates, event streams, custody records);
- read-side persistence (read models, projections, dashboards);
- saga/process-manager state;
- any module-local lookup or reference data.

Do not introduce:

```text
EventStoreDB
MongoDB
PostgreSQL
SQLite (as a runtime store)
Cosmos DB
Redis (as a system of record)
```

or any other database engine, unless an explicit, documented architecture decision changes
this rule. Introducing a second engine "for convenience" in a plan or task list is a
violation, not a choice.

---

## DB-002 — Entity Framework Core is the only ORM

All data access goes through Entity Framework Core against SQL Server 2025.

- EF Core is the single mapping and query technology for both write-side and read-side
  persistence.
- Do not introduce Dapper, NHibernate, raw `SqlCommand`/ADO.NET data access, or a second ORM.
- Raw SQL is allowed only through EF Core's own facilities (`FromSql`, `ExecuteSql`,
  migration SQL) and only where a set-based operation or migration genuinely needs it.

The EF Core provider is `Microsoft.EntityFrameworkCore.SqlServer`. Its package version is
managed centrally in `src/Directory.Packages.props` like every other dependency.

---

## DB-003 — DbContext per module, owned by Infrastructure

Each module owns its persistence through its own `DbContext`, defined in the module's
Infrastructure project:

```text
src/<ModuleName>/XmasDev2026.<ModuleName>.Infrastructure/
├── <ModuleName>DbContext.cs
├── Configurations/            (IEntityTypeConfiguration<T> classes)
└── InfrastructureHelper.cs    (DbContext + repository DI registration)
```

Rules:

- One `DbContext` per module. Modules must not share a `DbContext`.
- A module's `DbContext` must not map entities owned by another module.
- Entity mapping lives in `IEntityTypeConfiguration<T>` classes, not in data annotations on
  domain types and not inline in `OnModelCreating` beyond applying configurations.
- `InfrastructureHelper.cs` registers the `DbContext` (via `AddDbContext` /
  `AddDbContextFactory`) and the repositories that wrap it.

### DB-003a — Migrations are centralized in a dedicated migrations project

*(Amendment, feature `008-consolidate-migrations`; promoted from opt-in to mandatory default
alongside DB-005.)* A module still owns its `DbContext` and its `IEntityTypeConfiguration<T>`
classes in its own Infrastructure project. The **generated migration files** for every module are
hosted together in a single dedicated migrations project, `XmasDev2026.Migrations`, under the
`/80 Infrastructure` solution folder, instead of in each module's own
`Infrastructure/Migrations/` folder.

Rules:

- `XmasDev2026.Migrations` references the module `Infrastructure` projects whose migrations it
  hosts, so it can reach their `DbContext`s and configurations. Module `Infrastructure` projects do
  **not** reference `XmasDev2026.Migrations` back (no cycle) — the link from `DbContext` to its
  migrations is the runtime `MigrationsAssembly` setting, not a compile-time reference:

  ```csharp
  services.AddDbContext<TContext>(options =>
      options.UseSqlServer(connectionString,
          sql => sql.MigrationsAssembly("XmasDev2026.Migrations")));
  ```

- `XmasDev2026.Migrations` MUST NOT reference `XmasDev2026.EventStore.SqlPersistence` and MUST
  NOT contain any `EventStoreContext` migration. The custody event store keeps its own migrations
  in its own project, on its own history, applied by its own command (see DB-007).
- `XmasDev2026.Migrations` MUST NOT contain `DbContext` or `IEntityTypeConfiguration<T>` types —
  those stay in the owning module's Infrastructure project (this rule, first paragraph).
- This is the mandatory default for every module, including a brand-new module: a plan MUST NOT
  place generated migrations back inside a module's own `Infrastructure/Migrations/` folder. Any
  exception (a module kept on its own migration history) requires an explicit, documented
  architecture decision recorded here, not a silent per-plan choice.

---

## DB-004 — Domain stays persistence-ignorant

The existing layer rules (module-structure memory AR-010 / AR-015) extend to EF Core:

Forbidden references:

```text
Domain → Microsoft.EntityFrameworkCore.*
Domain → Microsoft.Data.SqlClient
Domain → XmasDev2026.<ModuleName>.Infrastructure
```

Consequences:

- Aggregates, entities, and value objects carry no EF attributes, no `DbSet` awareness, and
  no persistence-driven shape compromises.
- Command handlers depend on repository abstractions (for example XmasDev2026.EventStore.Core's
  `IRepository` or a module-owned repository interface), never on a `DbContext` directly.
- Read-model query services (ReadModel project) access data through abstractions registered
  by Infrastructure; the `DbContext` type itself is an Infrastructure concern.
- Architecture fitness functions must assert that Domain has no dependency on
  `Microsoft.EntityFrameworkCore` or `Microsoft.Data.SqlClient`, exactly as they already
  assert independence from other infrastructure frameworks.

---

## DB-005 — Shared schema, module-owned DbContexts, centralized migrations

Module isolation is NOT enforced inside the database with SQL Server schemas: every module
shares a single schema, `dbo`:

```text
CrimeScene    → schema [dbo]
PoliceStation → schema [dbo]
Laboratory    → schema [dbo]
Archive       → schema [dbo]
MasterData    → schema [dbo]
Sagas         → schema [dbo]
Dashboards    → schema [dbo]
```

Rules:

- Every table a module owns lives in the shared schema 'dbo' (set as the default schema of the
  module's `DbContext`).
- Each module owns exactly one `DbContext`, used to read and write that module's own entities
  (DB-003). Writes to a table always go through the `DbContext` of the module that owns it.
- A module's `DbContext` MAY be used read-only to load data from tables owned by a different
  module, when a plan explicitly calls for it (for example composing a read model or resolving a
  reference across modules). This is a read-only escape hatch, not a replacement for explicit
  contracts (integration events, facades, ACLs) where those are the better fit — a `DbContext`
  must never write to a table it does not own.
- No foreign keys across module-owned tables. Cross-module references are stored as strongly
  typed ID values (per AR-005 / AR-017), not as database-enforced relationships into another
  module's tables, even when a read-only cross-context query is used to resolve them.
- EF Core migrations for every module's `DbContext` are managed together in the single
  dedicated project `XmasDev2026.Migrations` (DB-003a), not scattered across per-module
  `Infrastructure/Migrations/` folders.

---

## DB-006 — Migrations are the only way to change the schema

- Every schema change is an EF Core migration, hosted in the centralized `XmasDev2026.Migrations`
  project per DB-003a (a module's own `Infrastructure/Migrations/` folder is not used unless an
  explicit architecture decision exempts that module).
- No hand-applied SQL scripts outside the migration pipeline, and no
  `EnsureCreated()` in production code paths.
- Migration application strategy (at host startup or via deployment pipeline) is decided per
  environment, but generated plans and tasks must include a migration task whenever they add
  or change persisted state.
- Migrations must be deterministic and reviewable: generated code checked in, one migration
  per logical change.

### DB-006a — Squashed, versioned baselines are permitted when re-baselining

*(Amendment, feature `008-consolidate-migrations`.)* "One migration per logical change" is relaxed
for a context that is deliberately re-baselined: its prior incremental migrations MAY be squashed
into a single migration representing the current model, named `V<n>_<Label>` (for example
`V1_Baseline`).

- Squashing is permitted only where no production migration history must be preserved (a
  development-stage database that can be rebuilt from scratch).
- The squashed migration MUST still be EF Core–generated, checked in, deterministic, and
  reviewable — never hand-written SQL.
- Squashing MUST NOT change the effective schema as a side effect; it re-expresses the same model
  as fewer files. Any schema decision made alongside a re-baseline (for example the DB-005a
  exception above) MUST be recorded explicitly, not silently folded into the squash.
- A new `V<n>_<Label>` baseline is cut only on an intentional re-baseline decision, not
  automatically per commit or per application release.

---

## DB-007 — Chain-of-custody data remains append-only

SQL Server does not weaken the custody guarantees (constitution Principle VII):

- Custody records (WHO/WHEN/WHERE/authority transitions, integrity-break records) are
  append-only tables: inserts only, no `UPDATE`/`DELETE` on custody history rows.
- Aggregate state changes remain domain events first; tables that store custody history are
  written by event-driven projections or by the event-persistence mechanism, never mutated
  in place by endpoint or facade code.
- Read models (Dashboards and module ReadModel projections) stay denormalized and must be
  rebuildable from the recorded events/history.
- Where tamper-evidence is required, prefer SQL Server ledger/append-only capabilities over
  hand-rolled mechanisms; the requirement itself comes from the feature's specification.

---

## DB-008 — Connection strings and configuration

- Connection strings are owned by the REST host configuration
  (`appsettings.json` / environment), never hard-coded in module code.
- The canonical connection string name is `SqlServer`; modules read it through
  `IConfiguration` inside their `InfrastructureHelper` registration.
- Modules share one SQL Server database (schema-separated per DB-005) unless an explicit
  architecture decision splits a module into its own database.
- Secrets (credentials) never live in the repository; use environment variables or the
  platform secret store.

---

## DB-009 — Testing rules

- Domain and command-handler tests remain infrastructure-free (constitution Principle III):
  fake/in-memory repository abstractions, no `DbContext`, no SQL Server.
- The EF Core InMemory provider must not be used to certify SQL Server behavior; it may not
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

# Rules for Spec Kit Artifacts

## Rules for `spec.md`

Specifications stay technology-agnostic: they must not name SQL Server or Entity Framework.
They describe outcomes (what is recorded, what must be immutable, what is queried), and this
file answers how those outcomes are persisted.

## Rules for `plan.md`

A generated plan that touches persistence must:

- name SQL Server 2025 and EF Core as the persistence stack (citing this file);
- place the `DbContext`, entity configurations, and migrations in the owning module's
  Infrastructure project (DB-003);
- declare the module schema (DB-005);
- keep Domain persistence-ignorant (DB-004);
- not introduce any other database engine or ORM (DB-001, DB-002).

A plan that wires EventStoreDB, MongoDB, Dapper, or any other store violates this memory.

## Rules for `tasks.md`

Expected persistence tasks in a task list include:

```markdown
- [ ] Add `Microsoft.EntityFrameworkCore.SqlServer` version to `src/Directory.Packages.props`.
- [ ] Create `<ModuleName>DbContext` in `XmasDev2026.<ModuleName>.Infrastructure`.
- [ ] Add `IEntityTypeConfiguration<T>` mappings under `Infrastructure/Configurations/`.
- [ ] Add the initial EF Core migration under the centralized `XmasDev2026.Migrations` project
      (DB-003a), not the module's own `Infrastructure/Migrations/` folder.
- [ ] Register the DbContext and repositories in `InfrastructureHelper.cs`.
- [ ] Extend architecture tests: Domain has no dependency on EntityFrameworkCore/SqlClient.
- [ ] Add SQL Server service container to CI for persistence-touching tests.
```

Do not generate tasks that add MongoDB collections, EventStoreDB streams, or a second ORM.

---

# Guardrail Expectations

A database guard must check that:

- no project references a database driver other than the EF Core SQL Server provider;
- no `DbContext` lives outside a module's Infrastructure project (DB-003a: migration *files* live
  in the centralized `XmasDev2026.Migrations` project by default; the `DbContext` itself never
  does);
- no `DbContext` writes to another module's tables (DB-005: read-only cross-context queries are
  allowed; a `DbContext` mapping another module's entities for read/write is not);
- Domain projects do not reference `Microsoft.EntityFrameworkCore` or
  `Microsoft.Data.SqlClient`;
- every persisted-state change comes with an EF Core migration;
- custody-history tables are written append-only;
- tests certifying persistence use real SQL Server, not the InMemory provider;
- the centralized migrations project does not reference, and does not contain migrations
  for, `XmasDev2026.EventStore.SqlPersistence` / `EventStoreContext` (DB-003a, DB-007).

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

# Relationship with Other Memories

- The module-structure memory (`AR-001`…`AR-018`) still governs where persistence code
  lives: Infrastructure owns wiring, Domain stays pure, ReadModel owns queries. This file
  only fixes which technology fills those slots.
- Where AR-010 lists "EventStore persister wiring; MongoDB collection setup" as example
  Infrastructure responsibilities, read them as "SQL Server / EF Core wiring" under this
  memory (DB-000 supersedes technology examples).
- Domain carriers (`BC-###`) still decide who owns each decision; nothing in this file moves
  business ownership between modules.

---

# Final Principle

One engine, one ORM, one place per module.

```text
Every byte XmasDev2026 persists lives in SQL Server 2025,
is mapped by Entity Framework Core,
and is owned by exactly one module schema.
```
