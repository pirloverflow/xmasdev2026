# Pirloverflow.SaaS Module Structure - Architecture Memory

**Current baseline (2026-11-17)**: This memory is subordinate to
`.specify/memory/constitution.md` version 1.0.0. The approved solution is
`Pirloverflow.SaaS`, with Children and SantaClaus as business modules. The
architecture rules below are aligned to that baseline; prior incompatible
XmasDev2026 service-tree and transport examples are retained only as historical
context and are not requirements. The constitution's unknown original
ratification date remains unknown.

## Purpose

This file defines the approved solution, module, and project structure for
Pirloverflow.SaaS in the educational XmasDev2026 repository.

It is global architecture memory for Spec Kit agents, Copilot, implementers, and
reviewers. It preserves clear ownership and dependency boundaries while the
project demonstrates a distributed .NET system orchestrated by Microsoft
Aspire.

The domain artifacts answer:

```text
Who may make each fictional business decision?
What outcomes and history must the workflow preserve?
```

This file answers:

```text
Where does that behavior live in the solution?
How may components depend on and communicate with each other?
How is the complete system composed and observed?
```

Specifications, plans, tasks, source code, tests, and deployment artifacts that
introduce a component or business capability must comply with this file.

---

## File Location

This file belongs here:

```text
.specify/memory/architecture/xmasdev2026-module-structure.md
```

It is architecture memory, not a feature specification and not a substitute for
an approved service-boundary decision.

---

## Confirmed Project Context

The structure in this file supports these confirmed facts:

- the project is an explicitly fictional educational exercise;
- its primary outcome is teaching orchestration and observability with Microsoft
  Aspire;
- a distributed system, backend services, and frontend experiences are mandatory
  teaching constraints;
- the distributed structure is not presented as the necessary solution to a
  validated real-world Santa operation;
- the exercise includes a public letter-submission experience and an internal
  operational experience;
- the journey crosses APIs, illustrative AI processing, SQL Server 2025
  operations, Event Hubs ingress, and asynchronous Azure Service Bus messaging;
- participants must be able to follow one letter from submission through
  delivery;
- a deliberately introduced production failure must be diagnosable through
  logs, metrics, and distributed traces rather than source-code inspection;
- only synthetic fictional children and Christmas letters may be processed;
- AI agents may suggest or interpret, but may not establish or approve business
  rules;
- Santa remains the final authority for approval, cancellation, substitution,
  and Not Fulfilled outcomes;
- service boundaries and detailed implementation remain subject to an approved
  architecture plan.

---

## Architectural Style

The approved Pirloverflow.SaaS application is a small distributed .NET system
composed by Microsoft Aspire.

It is not:

- a modular monolith;
- a service per workflow stage;
- a service per fictional actor;
- a collection of projects that communicate through a shared database;
- an excuse to demonstrate every cloud pattern at once.

The system must contain enough independently running components to demonstrate
service orchestration, HTTP collaboration, asynchronous messaging, persistence,
failure handling, and end-to-end observability. It must remain small enough for
conference attendees to understand the complete journey.

The default rule is:

```text
Create the fewest service boundaries that preserve approved ownership,
data boundaries, independent runtime behavior, and the learning objective.
```

---

# Architecture Rules

## AR-000 - Precedence and Authority

The current project constitution, version 1.0.0, is authoritative for
architecture and persistence. Its authority does not depend on resolving the
historical ratification date. Subject to it and approved feature plans, this
file records shared solution structure and dependency boundaries.

This file constrains:

- specifications and clarification outcomes;
- implementation plans and generated tasks;
- repository and solution layout;
- project and package references;
- service contracts and communication;
- Microsoft Aspire composition;
- testing and architecture fitness functions;
- deployment component boundaries.

If a generated artifact conflicts with this file, it is architecturally
misaligned and must be corrected or accompanied by an approved architecture
decision that amends this memory.

---

## AR-001 - Module and Host Boundaries Must Be Explicit and Justified

The approved business modules live under:

```text
src/Children/
src/SantaClaus/
```

Children and SantaClaus each have a Web and WebApi host; their capabilities and
integration boundaries are recorded in the approved feature plan. Do not turn
workflow stages or fictional actors into independently deployed services
without an approved plan. Maintain the fewest-justified-services principle.

Plans document module/host ownership, data, contracts and the reason a separate
runtime is necessary:

| Module/host | Owned capability | Owned data | Inbound contracts | Outbound contracts | Why separate |
|---------|------------------|------------|-------------------|--------------------|--------------|
| `<name>` | `<capability>` | `<data>` | `<HTTP/messages>` | `<HTTP/messages>` | `<reason>` |


---

## AR-002 - Approved Repository Structure

The approved .NET baseline uses:

```text
/
├── Pirloverflow.SaaS.slnx
├── global.json
├── src/
│   ├── Directory.Build.props
│   ├── Directory.Packages.props
│   ├── Children/Pirloverflow.SaaS.Children.{Web,WebApi,Contracts,Domain,Application,Infrastructure}/
│   ├── SantaClaus/Pirloverflow.SaaS.SantaClaus.{Web,WebApi,Contracts,Domain,Application,Infrastructure}/
│   ├── Contracts/Pirloverflow.SaaS.{Children,SantaClaus}.IntegrationEvents/
│   ├── Pirloverflow.SaaS.Migrations/
│   ├── Pirloverflow.SaaS.ServiceDefaults/
│   └── Pirloverflow.SaaS.AppHost/apphost.cs
└── tests/
    ├── Directory.Build.props
    ├── Directory.Packages.props
    ├── Children/
    └── SantaClaus/
```

Rules:

- `Pirloverflow.SaaS.slnx` is the canonical .NET solution.
- Every .NET project belongs to the solution.
- `src\Directory.Build.props` and `src\Directory.Packages.props` define the
  shared source build and central package versions; test props import them.
- `src\Pirloverflow.SaaS.Migrations` centrally owns generated EF migrations.
- Production source lives under `src/`.
- Test source lives under `tests/`.
- Generated artifacts, local secrets, database volumes, and Aspire runtime state
  do not belong in source control.
- New modules or projects require explicit feature-plan scope; the approved
  layout is not replaced with the legacy `src/Services`, `src/Apps` or
  `XmasDev2026.*` examples below.

---

## AR-003 - Business Module Structure

The approved Children and SantaClaus module shape is:

```text
src/<Module>/
├── Pirloverflow.SaaS.<Module>.Web/
├── Pirloverflow.SaaS.<Module>.WebApi/
├── Pirloverflow.SaaS.<Module>.Contracts/
├── Pirloverflow.SaaS.<Module>.Domain/
├── Pirloverflow.SaaS.<Module>.Application/
└── Pirloverflow.SaaS.<Module>.Infrastructure/
```

Web owns the interactive experience; WebApi is the composition root and hosts
API/background lifecycles. Do not add a Worker, AI, Elfi or Renne host for the
approved SantaClaus feature.

SantaClaus tests use:

```text
tests/SantaClaus/
├── Pirloverflow.SaaS.SantaClaus.UnitTests/
├── Pirloverflow.SaaS.SantaClaus.IntegrationTests/
├── Pirloverflow.SaaS.SantaClaus.ContractTests/
└── Pirloverflow.SaaS.SantaClaus.EndToEndTests/
```

Children baseline tests remain under `tests/Children`; use them as source
compatibility evidence without rewriting their history.

---

## AR-004 - Project References Preserve Module Boundaries

Allowed references:

```text
Web                          -> same-module Contracts, ServiceDefaults
WebApi                       -> same-module Application, Infrastructure, Contracts, ServiceDefaults
Application                  -> same-module Domain, same-module IntegrationEvents
Infrastructure               -> same-module Application, Domain, independent IntegrationEvents
Domain                       -> Muflone and base .NET only
Contracts/IntegrationEvents  -> base .NET only
Migrations                   -> Children.Infrastructure, SantaClaus.Infrastructure
AppHost                      -> technical hosting packages; hosts are path-based
```

Test projects may reference the layers they test.

Forbidden references include:

```text
Domain         -> Application
Domain         -> Infrastructure
Domain         -> Api or Worker
Application    -> Infrastructure
Contracts      -> Domain, Application, Infrastructure, Api, or Worker
one service    -> another service's Domain, Application, Infrastructure,
                  Api, or Worker
frontend       -> any service Domain or Infrastructure project
```

The AppHost may reference deployable host projects as required by Aspire project
resources. It must not reference service Domain, Application, or Infrastructure
projects directly.

SantaClaus must not reference Children implementation projects, or vice versa.
Independent integration-event contracts are the cross-module compile-time
boundary. Within a module Web uses its WebApi. Children publishes CloudEvents
directly to Event Hubs for Santa intake; Santa uses Service Bus for Elfi/Renne
integrations. No cross-module SQL access or in-process calls are allowed.

Architecture tests must enforce the reference matrix.

---

## AR-005 - Domain Projects Own Business Behavior

`Pirloverflow.SaaS.<Module>.Domain` contains business behavior owned by that
module:

```text
Aggregates/
Entities/
ValueObjects/
DomainEvents/
DomainServices/
Policies/
Exceptions/
```

Create only folders that contain implemented concepts.

The Domain project:

- models approved invariants and state transitions;
- uses the project's ubiquitous fictional language;
- keeps business decisions separate from technical retries and transport;
- raises internal domain events when useful;
- contains no EF Core, Service Bus, HTTP, Aspire, Azure AI, OpenTelemetry, or
  frontend dependencies;
- contains no dependency-injection registration;
- does not read configuration directly;
- does not serialize integration messages.

Domain behavior must not be reduced to setters while business rules live in API
endpoints, message handlers, EF configurations, prompts, or orchestration code.

---

## AR-006 - Application Projects Own Use Cases

`Pirloverflow.SaaS.<Module>.Application` coordinates the module's use cases.

It may contain:

```text
UseCases/
Commands/
Queries/
Handlers/
Abstractions/
Behaviors/
Validation/
Mappings/
```

Application code:

- invokes domain behavior;
- defines ports for persistence, messaging, time, AI, and external services;
- coordinates one service-owned transaction;
- performs authorization checks using approved actor/role information;
- validates use-case input beyond basic transport syntax;
- maps domain outcomes to contract-neutral application results;
- requests publication of integration messages without depending on Service Bus
  SDK types;
- contains no EF Core mappings, Service Bus clients, Azure AI SDK clients, or
  Aspire resource configuration.

Internal commands and queries are implementation details. Do not place them in
the public `.Contracts` project merely to reuse them.

---

## AR-007 - Infrastructure Projects Own Technical Adapters

`Pirloverflow.SaaS.<Module>.Infrastructure` implements Application ports and owns
technical integration.

Typical structure:

```text
Infrastructure/
├── Persistence/
│   ├── <ServiceName>DbContext.cs
│   ├── Configurations/
│   ├── Migrations/
│   └── Repositories/
├── Messaging/
│   ├── Consumers/
│   ├── Publishers/
│   ├── Outbox/
│   └── Inbox/
├── AI/
├── Integrations/
├── Observability/
└── DependencyInjection/
```

Only create folders needed by the service.

Infrastructure owns:

- EF Core mappings and migrations;
- SQL Server 2025 repositories and transaction implementation;
- transactional outbox and inbox/idempotency persistence;
- Azure Service Bus senders, processors, and message serialization;
- Azure AI and other external SDK adapters;
- resilient HTTP clients;
- technical telemetry enrichment;
- configuration binding for technical options;
- dependency-injection extensions for its adapters.

Infrastructure does not own business authority. A transport retry, SQL error,
model response, or external SDK result must not silently become a Santa decision
or another terminal business outcome.

Persistence must also comply with:

```text
.specify/memory/database/xmasdev2026-database.md
```

---

## AR-008 - Contracts Are Explicit and Publisher-Owned

`Pirloverflow.SaaS.<Module>.Contracts` contains module-specific HTTP/API
contracts. Independent publisher-owned integration events live in
`src\Contracts\Pirloverflow.SaaS.<Publisher>.IntegrationEvents`.

It may contain:

```text
Http/
Messages/
├── Commands/
└── Events/
```

Rules:

- A service owns and versions the contracts it publishes.
- Contracts contain serializable DTOs, identifiers, enums, and metadata only.
- Contracts do not expose domain entities, EF entities, database models,
  exceptions, SDK types, or internal handlers.
- Integration events are named in past tense and represent committed facts.
- Integration commands are imperative, have one intended owner, and do not
  pretend that a requested action already occurred.
- Domain events remain in Domain and are not published directly.
- Published messages are created explicitly from committed domain/application
  outcomes.
- Message contracts include stable message, correlation, causation, letter, and
  wish identifiers where applicable.
- Contracts carry only the data required by consumers.
- Synthetic letter or wish content may cross a boundary only when the receiving
  capability genuinely requires it and the contract documents that need.
- Breaking changes use a new versioned contract or endpoint; do not silently
  change an existing message's meaning.

Do not create a repository-wide business-contract dumping ground. Shared
contracts remain owned by the component whose fact or capability they describe.

---

## AR-009 - WebApi Hosts Are Composition Roots

The module's `WebApi` project is the API composition root; its Web project owns
the interactive user experience.

They own:

- process startup;
- dependency-injection composition;
- configuration sources;
- health endpoint exposure;
- endpoint or message-pump activation;
- authentication and transport-level authorization wiring;
- ServiceDefaults registration;
- graceful startup and shutdown.

API endpoints:

- translate HTTP input into Application requests;
- call Application use cases;
- translate results into HTTP responses;
- do not contain business decisions;
- do not access `DbContext` directly;
- do not send Service Bus messages directly;
- do not call another service's implementation classes.

The approved WebApi also owns hosted processors, durable dispatchers and health
endpoints; do not create a separate Worker merely to process background work.

Each deployable host must expose liveness and readiness health checks appropriate
to its dependencies.

---

## AR-010 - Frontends Use Service APIs, Not Infrastructure

The approved experiences are:

```text
src/Children/Pirloverflow.SaaS.Children.Web/
src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Web/
```

Their framework and internal structure are plan decisions.

Both frontends:

- communicate through approved HTTP APIs or an approved backend-for-frontend;
- never connect directly to application SQL;
- never publish directly to Azure Service Bus;
- never reference service Domain or Infrastructure projects;
- never embed business authority in client-only checks;
- preserve `LetterId`, `WishId`, and trace context when calling APIs;
- display safe problem responses without exposing stack traces or secrets;
- use synthetic fictional data only.

The public and operations experiences may share visual assets and generated API
clients. They must not share mutable application state or backend business
implementation.

---

## AR-011 - AppHost Orchestrates; It Does Not Own Behavior

`Pirloverflow.SaaS.AppHost` is the local distributed application composition
root, authored as `src\Pirloverflow.SaaS.AppHost\apphost.cs`.

It declares:

- backend service projects;
- frontend projects or frontend development servers;
- explicitly pinned SQL Server 2025 and migration commands;
- the approved Event Hubs, Blob/Azurite, Service Bus emulator and local
  development resources;
- external Foundry and Entra configuration references, not fake production
  adapters;
- migration resources;
- dependency ordering;
- health-check dependencies;
- stable resource names;
- configuration and secret references.

AppHost must not contain:

- domain logic;
- application handlers;
- database repositories;
- message consumers;
- business workflow coordination;
- test data embedded as production configuration;
- hard-coded credentials.

Resource names are stable, lowercase, and kebab-case. Renaming a resource is a
breaking developer-experience and deployment change and must be deliberate.

The AppHost models how components run together locally. Azure deployment
artifacts may map those resources to managed services, but they must preserve
the same component ownership and contracts.

---

## AR-012 - ServiceDefaults Is Technical and Universal

`Pirloverflow.SaaS.ServiceDefaults` configures technical behavior shared by deployable
.NET hosts:

- OpenTelemetry tracing, metrics, and logging;
- service discovery;
- standard HTTP client resilience;
- health checks;
- common trace/log enrichment;
- safe environment metadata.

It must not contain:

- domain types or business policies;
- service-specific options;
- EF Core models or migrations;
- Service Bus message contracts;
- application handlers;
- Santa, elf, wish, production, or delivery rules;
- references to service Domain, Application, or Infrastructure projects.

Every .NET API and Worker host references ServiceDefaults and invokes the same
standard registration entry point.

---

## AR-013 - Cross-Module Communication Uses Approved Event Contracts

For the approved Children/SantaClaus feature:

- Children publishes versioned CloudEvents directly to Azure Event Hubs; Santa
  consumes them with a hosted processor at WebApi startup.
- Santa publishes operational and fulfillment facts through Azure Service Bus.
- Web-to-WebApi interaction is HTTP and the authorized SignalR hub within the
  SantaClaus module.
- Cross-module collaboration uses publisher-owned integration-event contracts,
  never direct calls or shared-database access.

Do not communicate between services through:

- direct project references to implementation layers;
- shared database reads or writes;
- file-system handoffs;
- static in-process event buses;
- AppHost callbacks;
- frontend-mediated business coordination.

Asynchronous state-changing flows use the transactional outbox and idempotent
inbox rules from the database memory.

Message processing assumes at-least-once delivery. Consumers must tolerate
duplicates, preserve correlation, and make business side effects idempotent.

Technical retry exhaustion does not authorize rejection, cancellation,
substitution, or Not Fulfilled. It creates a diagnosable technical failure or an
escalation to an authorized business actor.

---

## AR-014 - Workflow Coordination Does Not Steal Business Authority

A process manager, saga, or orchestration service may coordinate a workflow only
when an approved plan establishes:

- the state it owns;
- the messages it consumes and produces;
- timeout and recovery behavior;
- idempotency boundaries;
- why choreography alone is insufficient.

Coordination components may decide what technical step to request next. They may
not make business decisions owned by Santa, PirlOverflow reviewers, production
elves, ElfOnTheShelf, or Delivery Elves.

In particular:

- Santa alone authorizes final approval, cancellation, substitution, and Not
  Fulfilled outcomes;
- PirlOverflow may recommend but not silently approve;
- technical recovery may resume or re-request work but not alter an approved
  gift;
- retry or dead-letter state is not a business outcome;
- the coordinator must not become a generic "god service" containing every
  workflow rule.

Do not create a dedicated orchestration service merely because the system uses
Aspire. Aspire composes runtime resources; it is not the business workflow
engine.

---

## AR-015 - AI Is an Adapter, Not a Domain Authority

Azure AI integration belongs behind an Application port implemented in the
owning module's Infrastructure project.

Rules:

- Domain projects do not reference Azure AI SDKs or prompt libraries.
- Application use cases define the information needed from interpretation.
- Infrastructure maps model responses into an explicit technical result.
- Prompts do not define or approve business rules.
- AI output is treated as a suggestion or interpretation with provenance.
- Confidence is stored only when supplied by a defined model response; the
  system must not invent a score.
- The approved threshold and validation rules remain domain/application policy,
  not prompt text.
- Ambiguous, incomplete, unrecognized, or low-confidence results follow the
  approved manual-review path.
- AI cannot create child identities, approve wishes, change quantities, select a
  substitution, or produce a terminal outcome.
- Model identifiers, prompt/version metadata, and processing identifiers are
  captured when required for the educational trace.

An AI agent may assist developers or fictional reviewers, but generated output
does not become confirmed policy without the designated authority.

---

## AR-016 - Data Ownership Matches Module Ownership

Every persisted record has exactly one owning business module.

The owning module:

- defines its EF Core model and tables in shared `dbo`;
- performs all writes;
- exposes required data through contracts;
- publishes facts needed by other services;
- protects history and idempotency.

Children and SantaClaus use separate DbContexts and own distinct tables in the
shared `dbo` schema of the approved SQL Server 2025 application database.
Centralized EF migrations live in `src\Pirloverflow.SaaS.Migrations`, with
per-context history tables. Physical co-location does not permit cross-module
reads, writes or foreign keys.

Frontends and other services must not query an owner's tables directly. Read
models that combine information are explicit owned projections built from APIs
or integration events.

Detailed database rules are authoritative in:

```text
.specify/memory/database/xmasdev2026-database.md
```

---

## AR-017 - Observability Is Part of Every Boundary

The exercise must make component collaboration and failure propagation visible.

Every deployable component must:

- use ServiceDefaults or an equivalent approved frontend telemetry setup;
- propagate W3C trace context over HTTP, Event Hubs and Azure Service Bus;
- include `LetterId` and `WishId` in structured scopes and trace attributes when
  applicable;
- preserve message, correlation, and causation identifiers;
- create spans around database, HTTP, Service Bus, and AI operations;
- expose health information;
- record retries, processing delays, and terminal technical failures;
- avoid logging complete letters, wishes, secrets, tokens, or connection
  strings.

Use durable business identifiers in addition to trace identifiers. A sampled or
expired trace must not be the only way to correlate a letter or wish.

Telemetry must let a participant answer:

```text
What happened?
Where did it happen?
Why did processing stop or slow down?
How did the distributed system respond?
```

The solution is not complete if those questions require opening source code.

---

## AR-018 - Validation and Errors Use One Consistent Contract

Transport syntax is validated at the host boundary. Use-case and business
validation belongs in Application and Domain respectively.

Do not duplicate the same business rule independently in endpoints, consumers,
frontends, and persistence mappings.

HTTP APIs use RFC 9457 Problem Details with a shared technical extension that
contains:

- a stable error code;
- the request trace identifier;
- validation details when safe;
- no stack trace, secret, prompt, complete letter, or internal exception text.

Each service owns its service-specific error codes. A small technical helper may
standardize serialization, but it must not become a shared business error model.

Message consumers:

- classify transient and permanent technical failures explicitly;
- abandon/dead-letter according to approved retry configuration;
- record enough safe metadata for diagnosis;
- never convert a technical exception into an unauthorized business outcome.

---

## AR-019 - Testing Mirrors Architectural Boundaries

Testing responsibilities are:

```text
Unit tests          Domain and Application behavior without infrastructure
Integration tests   SQL Server 2025, Event Hubs/Service Bus adapters, AI test adapters, HTTP clients
Contract tests      Published HTTP and message compatibility
Architecture tests  Project references, naming, ownership, forbidden dependencies
End-to-end tests    Complete Aspire-composed fictional letter journey
```

Rules:

- Domain and Application unit tests do not start Aspire or infrastructure.
- Persistence tests use real SQL Server semantics as required by the database
  memory.
- Message tests verify serialization, idempotency, duplicate delivery, retry,
  and correlation behavior.
- AI tests use deterministic test adapters or recorded synthetic fixtures; they
  do not require nondeterministic live model output to certify domain rules.
- Contract tests detect breaking message and HTTP changes.
- Architecture tests enforce AR-003 and AR-004.
- End-to-end tests start the distributed application through Aspire's testing
  support and use only synthetic data.
- The confirmed deliberate failure has a deterministic end-to-end test.
- Tests prove that the failure can be diagnosed from telemetry without source
  inspection.

Tests must not collapse all components into one process in a way that bypasses
the boundaries being demonstrated.

---

## AR-020 - The Solution Registers Every Project and Component

Every .NET project is added to `Pirloverflow.SaaS.slnx` in a matching solution
folder:

```text
/10 Children
/20 Contracts
/30 SantaClaus
/80 Infrastructure
/90 Tests
```

Every deployable component is registered explicitly in AppHost.

Adding a new service requires, in the same logical change:

- its approved boundary and ownership description;
- standard projects and tests;
- solution registration;
- AppHost registration;
- health checks;
- ServiceDefaults registration;
- configuration and secret references;
- persistence and migration resources when applicable;
- inbound and outbound contract definitions;
- observability and correlation coverage;
- architecture-test updates.

A project that exists on disk but is absent from the solution or AppHost is an
incomplete component.

---

## AR-021 - Deliberate Failures Are Explicit Demo Infrastructure

The exercise includes a confirmed scenario in which an elf cannot produce a
gift and message retries become observable.

Fault injection must:

- be clearly named as a demonstration mechanism;
- be implemented at an approved Application or Infrastructure seam, not hidden
  inside domain policy;
- be deterministic for a known synthetic input or explicit demo control;
- be configurable and disabled by default outside the intended demo/test
  environment;
- produce safe structured telemetry and trace events;
- preserve normal idempotency and retry behavior;
- never corrupt durable data;
- never create a terminal business outcome without authorized domain action;
- have an end-to-end test and a documented reset path.

Random failures that make the conference demonstration unreliable are
forbidden. Catch-all exception swallowing or success-shaped fallback behavior is
forbidden.

---

## AR-022 - Shared Building Blocks Stay Small and Technical

`src/BuildingBlocks/` is optional and empty until duplication proves a shared
technical abstraction is necessary.

Allowed examples:

- contract serialization primitives;
- technical Problem Details support;
- messaging envelope primitives;
- strongly typed technical correlation helpers;
- test infrastructure used by multiple service integration tests.

Forbidden shared content:

- wish, letter, approval, production, inventory, delivery, or Santa business
  rules;
- service-owned domain entities or value objects;
- a shared repository abstraction tied to every service;
- a shared `DbContext`;
- a global application layer;
- a generic "utilities" project without a cohesive purpose.

Every shared project must document:

- its technical purpose;
- allowed consumers;
- forbidden dependencies;
- why duplication is more harmful than the coupling it introduces.

When uncertain, keep code with the owning service.

---

## AR-023 - Naming Uses Project and Capability Language

All .NET assemblies and root namespaces begin with:

```text
Pirloverflow.SaaS.
```

Service names use singular capability-oriented PascalCase names approved by the
architecture plan. Avoid vague names such as:

```text
Manager
Processor
Common
Core
Backend
Misc
Helpers
```

Use domain language for business types and technical language for infrastructure
types:

```text
Wish
SantaDecision
GiftReservation
DeliveryConfirmation

ServiceBusMessagePublisher
SqlOutboxDispatcher
AzureAiWishInterpreter
```

Do not encode deployment technology into domain type names.

Message names reflect intent:

```text
InterpretWish       # command
WishInterpreted     # event
```

Do not use ambiguous generic messages such as `ProcessItem` or `StatusChanged`
when a domain-specific fact is available.

---

# Authority Placement Rules

## Santa Decisions

The service that owns Santa's decision capability owns:

- approval, rejection, clarification, and deferral decisions;
- approved alternatives;
- cancellation and approved-gift changes before the commitment boundary;
- authorized Not Fulfilled outcomes;
- decision history and rationale.

Another service may request a decision or publish information needed by Santa.
It must not persist a final Santa outcome on Santa's behalf by directly updating
the decision owner's data.

The architecture plan may place several cohesive Santa decision use cases in one
service. It must not scatter the same decision authority across unrelated
services.

## PirlOverflow Review

The component that owns manual review may:

- preserve interpretations and ambiguity;
- record recommendations and reasons;
- request clarification;
- suggest alternatives;
- escalate to Santa.

Its contracts and domain language must distinguish recommendation from decision.
No handler, AI adapter, or database default may turn a recommendation into
approval.

## Production and Inventory

The service that owns production planning and inventory operations owns:

- the decision between available inventory and production as approved for the
  fictional domain;
- reservation lifecycle;
- production work and recovery;
- production-related operational failure records.

It may not change Santa's approved gift. It requests or awaits an authorized
change when substitution is required.

## Preparation and Delivery

The service that owns preparation and delivery operations owns:

- preparation state;
- sleigh-loading state;
- delivery attempts;
- Delivery Elf confirmation;
- operational recovery inside its approved authority.

It may not infer delivery from loading alone and may not reverse a confirmed
outcome without the authorized correction path.

## AI Interpretation

AI interpretation belongs to the service that owns letter/wish interpretation.
It is an internal adapter and processing capability, not a standalone business
authority merely because it uses Azure AI.

Creating a separate AI service requires an explicit reason such as independent
runtime ownership or reuse across approved capabilities. "It calls an AI model"
is not sufficient by itself.

---

# Rules for Spec Kit Artifacts

## Rules for `spec.md`

Specifications describe behavior and ownership without prescribing:

- service count;
- project layout;
- AppHost resources;
- message topology;
- database schema;
- frontend framework.

A specification must:

- identify who may decide each outcome;
- distinguish recommendations, technical processing, operational actions, and
  final business decisions;
- identify information that crosses a capability boundary;
- preserve original input and decision history;
- identify duplicate and failure behavior where it affects outcomes;
- keep unresolved policy explicit.

Specifications must not present Aspire, Azure, AI, or a distributed system as
business necessities. They are educational and architecture constraints.

## Rules for `plan.md`

A plan must:

- cite this memory;
- map each approved behavior and persistent record to its owning module;
- use the approved AR-002/AR-003 repository and module structure;
- include the AR-004 reference matrix for new projects;
- define HTTP, Event Hubs and Service Bus boundaries as approved;
- identify publisher ownership and contract versions;
- define persistence ownership under the database memory;
- define AppHost resources and dependencies;
- define ServiceDefaults and OpenTelemetry propagation;
- define health checks;
- define frontend-to-API communication;
- define fault-injection placement for the deliberate failure;
- define unit, integration, contract, architecture, and end-to-end coverage;
- preserve the current constitution and explain any approved boundary extension.

A plan must not create one service per workflow stage without independent
justification.

## Rules for `tasks.md`

Expected structural tasks for an approved module include:

```markdown
- [ ] Create the approved `Pirloverflow.SaaS.<Module>` layer projects.
- [ ] Add module projects to `Pirloverflow.SaaS.slnx`.
- [ ] Implement and test the allowed project-reference graph.
- [ ] Register the approved Web/WebApi hosts in the file-based AppHost.
- [ ] Register ServiceDefaults, health checks, and OpenTelemetry.
- [ ] Define publisher-owned HTTP/Event Hubs/Service Bus contracts as applicable.
- [ ] Configure idempotent consumers for each approved transport.
- [ ] Configure module-owned tables, DbContext, and centralized migrations.
- [ ] Add transactional outbox/inbox processing where messages change state.
- [ ] Add UnitTests, IntegrationTests, and applicable ContractTests.
- [ ] Extend module architecture tests.
- [ ] Extend the Aspire-composed end-to-end journey.
- [ ] Verify LetterId, WishId, trace, message, and causation propagation.
```

Expected composition tasks include:

```markdown
- [ ] Create or update `Pirloverflow.SaaS.AppHost` resources and dependencies.
- [ ] Create or update `Pirloverflow.SaaS.ServiceDefaults`.
- [ ] Wire module Web experiences only through their approved WebApi.
- [ ] Add deterministic demo failure configuration and reset behavior.
- [ ] Verify the failure is diagnosable in the Aspire Dashboard.
```

Do not generate tasks that:

- implement one service's behavior in another service's project;
- add direct cross-module database access;
- place business rules in AppHost, ServiceDefaults, frontends, or AI prompts;
- share Domain or Infrastructure projects between services;
- create a generic shared business kernel;
- bypass contracts with in-process calls;
- use real child or participant data.

---

# Guardrail Expectations

## Architecture Guard Must Check

Architecture tests and reviews must detect:

- projects outside the standard repository structure;
- assemblies not prefixed with `Pirloverflow.SaaS.`;
- missing solution registration;
- missing AppHost registration for deployable components;
- forbidden project references from AR-004;
- cross-module references to implementation projects;
- Domain dependencies on EF Core, Azure SDKs, Aspire, HTTP, or telemetry SDKs;
- Application dependencies on Infrastructure;
- contracts exposing domain or persistence types;
- shared database access across service boundaries;
- business behavior in endpoints, consumers, AppHost, ServiceDefaults, or
  frontends;
- AI adapters that authorize business outcomes;
- a workflow coordinator that owns another actor's decision;
- message consumers without idempotency and correlation;
- deployable hosts without ServiceDefaults or health checks;
- telemetry that cannot correlate letters and wishes;
- complete letter/wish content or secrets in logs;
- nondeterministic or always-enabled fault injection;
- missing unit, integration, architecture, contract, or end-to-end coverage;
- shared building blocks containing business policy.

## Expected Boundary Failure

If a plan creates one service per workflow stage without ownership or runtime
justification, report:

```text
CRITICAL - Unjustified service decomposition

The plan maps workflow steps directly to services without demonstrating
independent capability, data, integration, or runtime boundaries.

Violates:
AR-001 - Service boundaries must be explicit and justified.
AR-014 - Workflow coordination does not steal business authority.
```

## Expected Dependency Failure

If one service references another service's Domain or Infrastructure project,
report:

```text
CRITICAL - Cross-service implementation dependency

The service bypasses an explicit runtime contract and couples directly to
another service's implementation.

Violates:
AR-004 - Project references preserve layer boundaries.
AR-008 - Contracts are explicit and publisher-owned.
AR-013 - Cross-module communication uses the approved Event Hubs, Service Bus,
and in-module HTTP boundaries.
```

## Expected Authority Failure

If an AI adapter, retry handler, or workflow coordinator creates a Santa-only
outcome, report:

```text
CRITICAL - Business authority moved into technical infrastructure

A technical component creates a business decision reserved for Santa.

Violates:
AR-005 - Domain projects own business behavior.
AR-014 - Workflow coordination does not steal business authority.
AR-015 - AI is an adapter, not a domain authority.
```

---

# Relationship With Other Project Artifacts

- The project README establishes the distributed Azure and Aspire educational
  narrative.
- The Santa-as-a-Service problem definition establishes workflow stages,
  fictional actors, decision authority, synthetic-data boundaries, and the
  observability learning goal.
- The database memory defines SQL Server 2025, EF Core, module-owned tables in
  `dbo`, central migrations, history, outbox/inbox, and persistence testing.
- Feature specifications define approved behavior and invariants.
- Implementation plans refine the approved module boundaries without
  introducing unrelated business modules or changing constitutional rules.
- The current constitution prevails over historical or conflicting memory text;
  amend this file to keep its active guidance aligned.

Domain ownership and physical structure must agree:

```text
Domain artifacts answer: Who may decide?
This memory answers:     Which component owns and implements that decision?
Database memory answers: Which module owns the resulting records?
```

---

# Final Principle

Distributed does not mean fragmented.

```text
Create the fewest justified hosts and modules that preserve ownership and teach
the approved distributed journey.

Keep business behavior in Domain and Application.
Keep Azure, SQL, Event Hubs, Service Bus, AI, and telemetry in Infrastructure.
Keep AppHost and ServiceDefaults technical.
Communicate only through explicit contracts.
Make every boundary observable from submission through delivery.
```
