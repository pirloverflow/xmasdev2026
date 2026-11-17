# Pirloverflow.SaaS Database & Data Access - Architecture Memory

**Current baseline (2026-11-17)**: This memory is subordinate to
`.specify/memory/constitution.md` version 1.0.0. The approved stack is SQL
Server 2025, EF Core, shared `dbo`, module-owned contexts/tables, and the single
central `Pirloverflow.SaaS.Migrations` project. Earlier Azure SQL, per-service
schema and module-local migration prescriptions are superseded where they
conflict; their history remains in version control. The constitution's unknown
original ratification date remains unknown.

## Purpose

This file defines persistence technology and data-access rules for
Pirloverflow.SaaS in the educational XmasDev2026 repository.

It is global architecture memory for Spec Kit agents, Copilot, implementers, and
reviewers. It preserves a consistent persistence model across the distributed
educational exercise described by the project.

This file answers:

```text
Which database and data-access technology does the exercise use?
Who owns persisted data?
How are workflow history, messages, and retries kept consistent?
```

Specifications, plans, tasks, source code, tests, and deployment artifacts that
introduce persistence must comply with this file.

---

## File Location

This file belongs here:

```text
.specify/memory/database/xmasdev2026-database.md
```

It is architecture memory, not a feature specification and not a substitute for
an approved domain model.

---

## Confirmed Project Context

The persistence decisions in this file support these confirmed project facts:

- the project is an explicitly fictional educational exercise;
- the primary learning outcome is orchestrating and observing a distributed .NET
  system with Microsoft Aspire;
- the approved application engine is SQL Server 2025; a cloud target is not
  selected by this feature;
- the workflow crosses APIs, illustrative AI processing, database operations,
  Event Hubs ingress, and asynchronous Service Bus messaging;
- one letter must remain traceable from submission through delivery;
- only synthetic fictional children and Christmas letters may be processed;
- the original letter, original wish wording, recommendations, decisions,
  reasons, failures, recovery attempts, and outcomes must remain traceable;
- architecture choices must not be presented as requirements proven by a real
  Santa operation.

Children and SantaClaus are approved, separately owned modules. The feature
plan supplies detailed data design without inventing additional business rules.

---

## Fixed Technology Decisions

The approved application persistence stack is:

```text
Application database      : Microsoft SQL Server 2025
Local relational database : SQL Server 2025 container orchestrated by Aspire
ORM / data access          : Entity Framework Core
Provider                   : Microsoft.EntityFrameworkCore.SqlServer
Application schema         : dbo, with module-owned tables
Migrations                 : Pirloverflow.SaaS.Migrations
```

Children and SantaClaus use distinct DbContexts and own distinct tables in the
shared `dbo` schema. Their migrations are in the central migrations project
with separate context history tables. Event Hubs, Service Bus and Blob
checkpoints are transport infrastructure, not application databases.

Changing the database engine, ORM, or default topology requires an explicit,
documented architecture decision. A feature plan must not make that change
silently.

---

# Database Rules

## DB-000 - Precedence and Authority

The current project constitution, version 1.0.0, is authoritative for
persistence. Its authority does not depend on resolving the historical
ratification date. Subject to it and approved feature plans, this file records
the shared persistence technology and ownership boundaries.

This file constrains:

- feature specifications and clarifications;
- implementation plans and generated tasks;
- service and database design;
- source code and package selection;
- tests and local orchestration;
- deployment and migration workflows;
- architecture guardrails.

If a generated artifact conflicts with this file, the artifact is
architecturally misaligned and must be corrected or accompanied by an approved
architecture decision that amends this memory.

---

## DB-001 - SQL Server 2025 Is the Relational System of Record

All application-owned durable state uses Microsoft SQL Server 2025. Aspire
orchestrates the pinned SQL Server 2025 container in local development and
integration tests. Cloud deployment target/provisioning is not implied by this
feature's architecture memory.

This includes, where required by an approved feature:

- accepted letters and their registered wishes;
- interpretations and manual-review records;
- Santa's decisions and their reasons;
- production-planning and inventory-reservation state;
- production, preparation, loading, delivery, and confirmation state;
- failure, recovery, escalation, and correction history;
- transactional outbox and consumer idempotency records;
- service-owned projections or read models.

Do not introduce another runtime system of record, including:

```text
PostgreSQL
MySQL
MongoDB
Cosmos DB
EventStoreDB
SQLite
Redis
in-memory persistence
```

Redis or another technology may be proposed later for a non-authoritative cache,
but it must not become the only copy of business state. Such an addition requires
an explicit plan and architecture review.

Azure Event Hubs and Azure Service Bus carry events and commands. Neither
replaces durable application persistence or becomes its historical system of
record. Blob Storage contains technical checkpoint/ownership metadata only.

---

## DB-002 - Entity Framework Core Is the Data-Access Standard

Application data access uses Entity Framework Core with
`Microsoft.EntityFrameworkCore.SqlServer`.

Rules:

- Do not add Dapper, NHibernate, direct `SqlCommand`/ADO.NET repositories, or a
  second ORM.
- Parameterized raw SQL is allowed only through EF Core facilities such as
  `FromSql`, `ExecuteSql`, or migration SQL, and only when a reviewed
  set-oriented operation cannot be expressed clearly and efficiently through
  normal EF Core APIs.
- Domain types must not depend on EF Core packages or SQL Server packages.
- Persistence mappings belong in `IEntityTypeConfiguration<T>` classes rather
  than data annotations on domain types.
- Package versions follow the repository's .NET package-management convention
  and must remain compatible across all services.
- EF Core design-time packages are development-only dependencies and must not be
  exposed transitively by runtime projects.

---

## DB-003 - Each Persisting Module Owns Its DbContext and Tables

Each persisting business module owns:

- one primary application `DbContext`;
- its EF Core mappings;
- its tables in the shared `dbo` schema;
- its database access registration;
- its transactional outbox and inbox/idempotency data when it publishes or
  consumes messages.
- its place in the centralized migrations assembly, without a separate
  module-local migrations project.

Use the approved module name to derive context and table ownership:

```text
<ModuleName>DbContext
<ModuleName>-owned tables in dbo
```

The exact service names and boundaries belong in an approved architecture plan;
this memory does not create them.

Ownership rules:

- A module writes only to its own tables in `dbo`.
- A module must not map another module's entities into its write model.
- A module must not query another module's tables directly, even though both
  own tables in the same application database.
- Cross-module collaboration uses published contracts, APIs, or asynchronous
  messages.
- Cross-module reporting uses an explicitly owned projection/read model rather
  than operational joins across module-owned tables.
- Database foreign keys do not cross module ownership.
- Shared EF entity assemblies and a shared cross-module `DbContext` are
  forbidden.

Shared schema/database placement does not permit bypassing module boundaries.

---

## DB-004 - Domain and Application Logic Stay Persistence-Ignorant

Domain projects must not reference:

```text
Microsoft.EntityFrameworkCore.*
Microsoft.Data.SqlClient
service Infrastructure projects
```

Consequences:

- domain entities and value objects carry no EF Core attributes;
- application handlers depend on service-owned repository or unit-of-work
  abstractions, not directly on a `DbContext`;
- infrastructure implements persistence abstractions and transaction handling;
- API endpoints do not contain persistence mapping or raw database logic;
- database-generated values must not silently define business policy;
- relational constraints enforce approved invariants but do not invent them.

Architecture tests must verify these forbidden dependencies once the solution is
scaffolded.

---

## DB-005 - Original Input and Decision History Are Preserved

The current operational state may be updated, but records needed to explain the
fictional journey must remain historically traceable.

At minimum:

- the accepted original letter content is immutable;
- the original wording of every registered wish is immutable;
- a `WishId` remains stable through approval, production, gift changes, and
  delivery;
- every wish retains its relationship to its original `LetterId` and synthetic
  child reference;
- interpretations and clarifications are added as new records and never replace
  the original text;
- manual-review recommendations preserve outcome, rationale, time, and actor;
- Santa decisions preserve outcome, rationale, time, and authority;
- gift changes, cancellations, corrections, and reversals preserve both the
  prior and replacement outcomes;
- failures, retries, recovery attempts, escalations, and final outcomes remain
  explainable;
- delivery confirmation and any authorized amendment preserve the original
  record and the reason for change.

Append-only history tables are preferred for decisions and workflow transitions.
A service may maintain a mutable current-state row for efficient processing, but
the current state and its new history record must be saved atomically.

This rule requires auditable history; it does not mandate event sourcing.

---

## DB-006 - Database Constraints Protect Confirmed Invariants

EF Core mappings and migrations must enforce confirmed invariants where the
database can do so without creating new business rules.

Examples from the confirmed fictional domain include:

- a letter may contain multiple wishes;
- every registered wish has one stable identifier and references its original
  letter and synthetic child;
- quantity is a positive whole number and defaults to one when omitted;
- the initial maximum quantity is ten units per individual wish;
- a reservation is exclusive to one approved wish;
- duplicate processing must not create duplicate wishes, reservations,
  production requests, or deliveries;
- business timestamps are stored in UTC;
- required outcome, reason, authority, and timestamp fields are non-null when
  the corresponding business action requires them.

Use:

- primary and foreign keys inside the owning module's tables in `dbo`;
- unique indexes for natural idempotency boundaries;
- check constraints for confirmed scalar invariants;
- optimistic concurrency tokens for concurrently updated workflow state;
- explicit precision, length, Unicode, and nullability mappings.

Do not encode unresolved policy as a check constraint, default, trigger, or
stored procedure. Open domain questions remain open until approved.

---

## DB-007 - Central EF Migrations Are the Only Schema-Change Mechanism

Every schema change is represented by a reviewed EF Core migration for the
owning module's context. Generated migrations and snapshots live in the single
`src\Pirloverflow.SaaS.Migrations` project, under module-specific directories.

Rules:

- Migrations references each owning Infrastructure project; Infrastructure
  never references Migrations.
- Each context uses its own history table in shared `dbo`:
  `dbo.ChildrenEfMigrationsHistory` and `dbo.SantaClausEfMigrationsHistory`.
- Generated migrations are checked into source control.
- Use one migration per logical change with a descriptive name.
- Do not use `EnsureCreated()` in application or production paths.
- Do not apply untracked SQL scripts manually.
- Seed only deterministic reference or demonstration data explicitly required
  by an approved specification; do not seed invented business policy.
- Data migrations must be deterministic, reviewable, and safe to retry.

Local orchestration may run ordered migration commands before dependent
modules start. Future deployment application is outside this feature; normal
request handling must not race to migrate the database.

Destructive migrations require an explicit data-preservation decision and a
tested rollback or forward-recovery strategy.

---

## DB-008 - State Changes and Published Messages Use a Transactional Outbox

The application uses asynchronous Event Hubs and Azure Service Bus
communication. A module that changes durable state and publishes a message
must not save state and send the message as two unrelated operations.

The owning module must:

1. save the business state change;
2. append the corresponding workflow/history record;
3. write an outbox message;
4. commit all three in one SQL Server transaction;
5. publish the outbox message after commit;
6. mark the outbox message as dispatched without deleting the audit evidence
   needed for the exercise.

Do not use distributed transactions across SQL Server and a broker.

Delivery is at least once. Consumers therefore must be idempotent:

- identify messages with a stable `MessageId`;
- preserve `LetterId`, `WishId`, correlation, and causation identifiers where
  applicable;
- record processed-message/inbox state in the same transaction as consumer
  side effects;
- enforce unique constraints that prevent duplicate business effects;
- tolerate redelivery after a crash between processing and acknowledgment.

Exhausting technical retries must not automatically create a business rejection,
cancellation, substitution, or Not Fulfilled outcome. Those outcomes require the
authorized fictional business decision defined by the domain.

---

## DB-009 - Transactions Stay Inside One Service Boundary

A database transaction may update only data owned by one service.

Cross-service workflows use messages, idempotent consumers, and compensating
business actions where approved. They do not use:

- cross-schema write transactions;
- distributed database transactions;
- direct updates to another service's tables;
- database triggers that invoke another service's behavior.

Reservation, production, preparation, and delivery operations must define their
own atomic consistency boundaries in the feature plan. The database design must
not pretend that the complete distributed journey is one ACID transaction.

---

## DB-010 - Correlation Is a First-Class Persistence Concern

The educational exercise must let a participant follow one letter across
services and asynchronous boundaries.

Persist and propagate:

- `LetterId` for the submitted letter journey;
- `WishId` for each independently processed wish;
- message `MessageId`;
- correlation and causation identifiers;
- relevant workflow stage;
- UTC occurrence and processing timestamps.

Business identifiers must appear on service-owned history and outbox records so
database activity can be correlated with OpenTelemetry traces and Service Bus
messages.

Use W3C trace context for technical tracing. Do not use a trace identifier as the
only durable business identifier because traces may be sampled or expire.

Do not store complete letter or wish text in trace attributes, log messages,
exception messages, or Service Bus metadata. Observability uses identifiers and
safe synthetic descriptors; the database remains the authoritative source for
the synthetic content.

---

## DB-011 - Only Synthetic Fictional Data Is Allowed

The project must not process real participant data, real child identities, or
real children's letters.

Database and test-data rules:

- all child identities, addresses, letters, wishes, and delivery details are
  visibly synthetic;
- sample data must not be copied from real people;
- development, test, demonstration, and telemetry environments use synthetic
  data only;
- secrets and connection strings never appear in seed data, migrations, source
  code, logs, or committed configuration;
- database exports and demo snapshots must contain only synthetic data;
- resetting a demo environment is an explicit environment operation, not a
  hidden business workflow.

These safeguards do not establish a production privacy or retention policy. If
the project ever proposes real personal data, work must stop until privacy,
safeguarding, consent, identity, access, retention, and deletion requirements
are explicitly approved and this memory is amended.

---

## DB-012 - Configuration and Access Follow Aspire and Environment Boundaries

Local development:

- the file-based Aspire AppHost declares the SQL Server 2025 resource and
  ordered central migration commands;
- connection details flow through Aspire resource references and configuration,
  not hard-coded values;
- local secrets use an appropriate developer secret store.

Any future deployment-specific identity, network or secret configuration must
be approved separately; this memory does not prescribe an Azure SQL service or
cloud deployment topology.

Connection resiliency must use bounded EF Core/SqlClient retry behavior. Retries
must not hide permanent configuration, authentication, authorization, schema,
or data errors.

---

## DB-013 - Testing Uses Real SQL Server Semantics

Unit tests for domain and application behavior remain infrastructure-free and
use test doubles at persistence boundaries.

Persistence tests run against SQL Server 2025 using the Aspire testing host or
a pinned container image.

Rules:

- Do not use the EF Core InMemory provider to certify relational behavior.
- Do not use SQLite to certify SQL Server behavior.
- Test mappings, constraints, indexes, concurrency, transactions, migrations,
  outbox dispatch, inbox deduplication, and retry-safe handlers against SQL
  Server.
- Verify that a clean database can migrate from zero to the latest schema.
- Verify upgrade migrations from any supported demonstration baseline.
- Verify redelivery does not duplicate reservations, production requests,
  workflow transitions, or delivery confirmations.
- End-to-end tests use synthetic data and prove that a letter and its wishes can
  be correlated across database records, traces, and messages.
- CI provisions the same class of SQL Server dependency used by local Aspire
  orchestration.

The SQL Server 2025 image must be pinned; floating `latest` dependencies are
not acceptable for repeatable demonstrations.

---

## DB-014 - Performance Work Must Be Evidence-Driven

The scenario's claim of millions of letters is fictional and not a verified
capacity requirement.

Therefore:

- do not shard, partition, add replicas, or introduce another data store based
  only on the story;
- add indexes for demonstrated query and constraint needs;
- use pagination for potentially unbounded administrative lists;
- avoid N+1 queries and unbounded entity graphs;
- use projections for read-heavy views rather than exposing EF entities;
- capture query timing through standard instrumentation;
- define load targets in an approved feature before claiming scale.

SQL Server capacity is decided from measured demonstration needs, not invented
production traffic.

---

# Rules for Spec Kit Artifacts

## Rules for `spec.md`

Feature specifications describe required outcomes and invariants without
choosing tables, schemas, EF Core types, or migration structure.

They must identify:

- what information is recorded;
- what original information must remain unchanged;
- which decisions and reasons must remain traceable;
- ownership and authorization;
- duplicate-processing expectations;
- unresolved policy that must not be encoded.

Specifications must not present SQL Server, Aspire, or a distributed system as a
business necessity. They are approved educational architecture constraints.

## Rules for `plan.md`

A plan that touches persistence must:

- name SQL Server 2025, local SQL Server through Aspire, and EF Core;
- identify the owning module for every table and projection;
- define the module's tables in `dbo` and its `DbContext`;
- use the central migrations project and distinct context history tables;
- keep domain and application logic persistence-ignorant;
- define migration creation and application;
- define the local Aspire resource and Azure configuration;
- define transaction boundaries;
- use the outbox/inbox pattern for state-changing message flows;
- preserve original input and decision history;
- define idempotency and concurrency behavior;
- include real SQL Server integration tests;
- use only synthetic fictional data.

A plan must not invent unresolved domain policy merely to complete a schema.

## Rules for `tasks.md`

Expected persistence tasks, when applicable, include:

```markdown
- [ ] Add the EF Core SQL Server provider using the repository package convention.
- [ ] Create the owning module's DbContext and entity configurations.
- [ ] Configure module-owned tables in `dbo` and its context history table.
- [ ] Generate and review the EF Core migration.
- [ ] Add the Aspire SQL Server and migration resources.
- [ ] Configure database access only for an explicitly approved runtime target.
- [ ] Add transactional outbox and idempotent inbox processing.
- [ ] Add unique constraints and concurrency handling for retry-safe behavior.
- [ ] Add SQL Server integration tests for mappings, migrations, and constraints.
- [ ] Add redelivery tests proving that business side effects are not duplicated.
- [ ] Verify LetterId and WishId correlation across state, history, and messages.
- [ ] Verify that all test and demonstration records are synthetic.
```

Do not generate tasks for an alternative database, a second ORM, cross-module
database access, or real child data.

---

# Guardrail Expectations

Architecture and review guardrails should detect:

- a database provider other than EF Core SQL Server;
- a second ORM or direct ADO.NET repository;
- tables that violate module ownership within shared `dbo`;
- a shared cross-module `DbContext` or entity model;
- one module reading or writing another module's tables;
- foreign keys that violate module ownership;
- EF Core or SqlClient dependencies in Domain projects;
- schema changes without an EF Core migration;
- `EnsureCreated()` in a runtime path;
- state changes and message publication without an outbox;
- non-idempotent message consumers;
- mutation or deletion of original letter/wish content or decision history;
- complete letter or wish content in logs or trace attributes;
- use of real personal or child data;
- persistence tests certified only with EF InMemory or SQLite;
- unapproved scale mechanisms justified only by the fictional "millions" claim.

Expected failure report:

```text
CRITICAL - Persistence architecture violation

The proposed artifact introduces <violation>, but project memory requires SQL
Server 2025 with Entity Framework Core, module-owned tables, preserved history,
and retry-safe message processing.

Violates:
DB-<number> - <rule name>.
```

---

# Relationship With Other Project Artifacts

- The constitution establishes SQL Server 2025, Azure Event Hubs and Service
  Bus, Azure AI
  Services, Microsoft Aspire, and the distributed educational narrative.
- The Santa-as-a-Service problem definition establishes the fictional workflow,
  synthetic-data boundary, stable wish traceability, decision authority, and
  history-preservation requirements.
- Feature specifications define approved behavior and invariants.
- Implementation plans decide service boundaries and concrete data models while
  remaining inside this memory's technology and ownership constraints.
- This memory and its historical notes remain subordinate to the current
  constitution; conflicts must be corrected here rather than waived by a
  feature plan.

---

# Final Principle

One relational platform, one owner for every record, and no lost history.

```text
Pirloverflow.SaaS persists application state in SQL Server 2025 through Entity
Framework Core. Each module owns its tables and transactions in shared `dbo`.
Every letter and wish remains explainable across database changes and messages.
Only synthetic fictional data enters the system.
```
