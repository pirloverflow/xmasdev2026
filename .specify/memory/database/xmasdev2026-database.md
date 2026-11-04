# XmasDev2026 Database & Data Access - Architecture Memory

## Purpose

This file defines the mandatory persistence technology and data-access rules for
XmasDev2026 (Santa as a Service).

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
- the cloud target uses Azure SQL for persisted application data;
- the workflow crosses APIs, illustrative AI processing, database operations,
  and asynchronous Azure Service Bus messaging;
- one letter must remain traceable from submission through delivery;
- only synthetic fictional children and Christmas letters may be processed;
- the original letter, original wish wording, recommendations, decisions,
  reasons, failures, recovery attempts, and outcomes must remain traceable;
- architecture choices must not be presented as requirements proven by a real
  Santa operation.

The service boundaries and detailed data model are still design decisions for an
approved implementation plan. This memory constrains those decisions without
inventing additional business rules.

---

## Fixed Technology Decisions

The project-wide persistence stack is:

```text
Cloud relational database : Azure SQL Database
Local relational database : SQL Server container orchestrated by .NET Aspire
ORM / data access          : Entity Framework Core
Provider                   : Microsoft.EntityFrameworkCore.SqlServer
Asynchronous transport     : Azure Service Bus (not a database)
```

The default deployment topology is one Azure SQL Database for the educational
environment, with an owner-specific schema and `DbContext` for each service that
persists data. This keeps the demonstration affordable and approachable without
turning the database into a shared application model.

Changing the database engine, ORM, or default topology requires an explicit,
documented architecture decision. A feature plan must not make that change
silently.

---

# Database Rules

## DB-000 - Precedence and Authority

The project constitution, once ratified, has the highest authority. Subject to
that constitution, this file is authoritative for persistence technology and
data-access structure.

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

## DB-001 - Azure SQL Is the Relational System of Record

Persisted application state uses Azure SQL Database in Azure and a SQL Server
container during local development and integration testing.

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

Azure Service Bus carries commands and events. It does not replace durable
application persistence and must not be treated as the historical system of
record.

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

## DB-003 - Each Persisting Service Owns Its DbContext and Schema

Every service that owns persisted state owns:

- one primary application `DbContext`;
- its EF Core mappings;
- its migrations;
- its database schema;
- its database access registration;
- its transactional outbox and inbox/idempotency data when it publishes or
  consumes messages.

Use the approved service name to derive the schema and context names:

```text
<ServiceName>DbContext
<service_name> schema
```

The exact service names and boundaries belong in an approved architecture plan;
this memory does not create them.

Ownership rules:

- A service writes only to tables in its own schema.
- A service must not map another service's entities into its write model.
- A service must not query another service's tables directly, even when both
  schemas are in the same Azure SQL Database.
- Cross-service collaboration uses published contracts, APIs, or asynchronous
  messages.
- Cross-service reporting uses an explicitly owned projection/read model rather
  than operational joins across service schemas.
- Database foreign keys do not cross service-owned schemas.
- Shared EF entity assemblies and a shared cross-service `DbContext` are
  forbidden.

The single-database topology is a deployment optimization for the exercise, not
permission to bypass service boundaries. A future move to separate Azure SQL
databases must not require changes to domain ownership or service contracts.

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

- primary and foreign keys inside one service-owned schema;
- unique indexes for natural idempotency boundaries;
- check constraints for confirmed scalar invariants;
- optimistic concurrency tokens for concurrently updated workflow state;
- explicit precision, length, Unicode, and nullability mappings.

Do not encode unresolved policy as a check constraint, default, trigger, or
stored procedure. Open domain questions remain open until approved.

---

## DB-007 - Migrations Are the Only Schema-Change Mechanism

Every schema change is represented by a reviewed EF Core migration owned by the
service that owns the affected `DbContext`.

Rules:

- Migration files live with the owning service's Infrastructure/Persistence
  implementation; there is no centralized cross-service migrations project.
- Each context uses its own migration history table in its owned schema.
- Generated migrations are checked into source control.
- Use one migration per logical change with a descriptive name.
- Do not use `EnsureCreated()` in application or production paths.
- Do not apply untracked SQL scripts manually.
- Seed only deterministic reference or demonstration data explicitly required
  by an approved specification; do not seed invented business policy.
- Data migrations must be deterministic, reviewable, and safe to retry.

Local orchestration may run a dedicated migration resource before dependent
services start. Azure deployments apply migrations through a dedicated
deployment step, migration bundle, or one-shot migration worker. Normal request
handling must not race to migrate the database.

Destructive migrations require an explicit data-preservation decision and a
tested rollback or forward-recovery strategy.

---

## DB-008 - State Changes and Published Messages Use a Transactional Outbox

The exercise uses asynchronous Azure Service Bus communication. A service that
changes durable state and publishes a message must not save the state and send
the message as two unrelated operations.

The owning service must:

1. save the business state change;
2. append the corresponding workflow/history record;
3. write an outbox message;
4. commit all three in one Azure SQL transaction;
5. publish the outbox message after commit;
6. mark the outbox message as dispatched without deleting the audit evidence
   needed for the exercise.

Do not use distributed transactions across Azure SQL and Azure Service Bus.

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

## DB-012 - Configuration and Access Follow Aspire and Azure Practices

Local development:

- the .NET Aspire AppHost declares the SQL Server resource and service-owned
  databases or connection references;
- the AppHost orchestrates the pinned SQL Server container and migration
  resources;
- connection details flow through Aspire resource references and configuration,
  not hard-coded values;
- local secrets use the supported developer secret store.

Azure:

- Azure SQL connection details come from deployment configuration;
- services use managed identity and Microsoft Entra authentication where
  supported;
- each service identity receives least-privilege access to its owned schema;
- a runtime service identity does not receive schema-owner or migration
  privileges;
- migration credentials are separate from normal runtime credentials;
- public database access is disabled when the approved deployment architecture
  provides private connectivity.

Connection resiliency must use bounded EF Core/SqlClient retry behavior. Retries
must not hide permanent configuration, authentication, authorization, schema,
or data errors.

---

## DB-013 - Testing Uses Real SQL Server Semantics

Unit tests for domain and application behavior remain infrastructure-free and
use test doubles at persistence boundaries.

Persistence tests run against a real SQL Server engine using the Aspire testing
host or a pinned container image.

Rules:

- Do not use the EF Core InMemory provider to certify relational behavior.
- Do not use SQLite to certify Azure SQL behavior.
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

The local SQL Server version and Azure SQL compatibility level must be pinned and
kept compatible; floating `latest` dependencies are not acceptable for
repeatable demonstrations.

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

Azure SQL service tier and capacity are deployment decisions supported by
measured demonstration needs, not invented production traffic.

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

Specifications must not present Azure SQL, Aspire, or a distributed system as a
business necessity. They are approved educational architecture constraints.

## Rules for `plan.md`

A plan that touches persistence must:

- name Azure SQL Database, local SQL Server through Aspire, and EF Core;
- identify the owning service for every table and projection;
- define the service's schema and `DbContext`;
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
- [ ] Create the owning service's DbContext and entity configurations.
- [ ] Configure the service-owned database schema and migration history table.
- [ ] Generate and review the EF Core migration.
- [ ] Add the Aspire SQL Server and migration resources.
- [ ] Configure Azure SQL access through managed identity and least privilege.
- [ ] Add transactional outbox and idempotent inbox processing.
- [ ] Add unique constraints and concurrency handling for retry-safe behavior.
- [ ] Add SQL Server integration tests for mappings, migrations, and constraints.
- [ ] Add redelivery tests proving that business side effects are not duplicated.
- [ ] Verify LetterId and WishId correlation across state, history, and messages.
- [ ] Verify that all test and demonstration records are synthetic.
```

Do not generate tasks for an alternative database, a second ORM, cross-service
database access, or real child data.

---

# Guardrail Expectations

Architecture and review guardrails should detect:

- a database provider other than EF Core SQL Server;
- a second ORM or direct ADO.NET repository;
- business tables in a shared `dbo` schema instead of an owner-specific schema;
- a shared cross-service `DbContext` or entity model;
- one service reading or writing another service's schema;
- foreign keys across service-owned schemas;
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

The proposed artifact introduces <violation>, but project memory requires
Azure SQL Database with Entity Framework Core, service-owned schemas, preserved
history, and retry-safe message processing.

Violates:
DB-<number> - <rule name>.
```

---

# Relationship With Other Project Artifacts

- The project README establishes Azure SQL, Azure Service Bus, Azure AI
  Services, Microsoft Aspire, and the distributed educational narrative.
- The Santa-as-a-Service problem definition establishes the fictional workflow,
  synthetic-data boundary, stable wish traceability, decision authority, and
  history-preservation requirements.
- Feature specifications define approved behavior and invariants.
- Implementation plans decide service boundaries and concrete data models while
  remaining inside this memory's technology and ownership constraints.
- If a future ratified constitution conflicts with this memory, the constitution
  prevails and this file must be amended explicitly.

---

# Final Principle

One relational platform, one owner for every record, and no lost history.

```text
XmasDev2026 persists application state in Azure SQL through Entity Framework Core.
Each service owns its schema and transactions.
Every letter and wish remains explainable across database changes and messages.
Only synthetic fictional data enters the system.
```
