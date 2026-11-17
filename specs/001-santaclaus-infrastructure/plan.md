# Implementation Plan: SantaClaus - Ricezione e gestione delle letterine

**Branch**: `feature/santaclaus-infrastructure` | **Date**: 2026-11-17
**Spec**: [spec.md](spec.md)
**Input**: Scope B confirmed: complete SantaClaus, Elfi/Renne integration only.
**Status**: Phase 1 design complete; application implementation not started.

## Summary

Port the required Children baseline files without merging branch history,
as selected by the maintainer. Add the SantaClaus Blazor Interactive Server
Web and Minimal API host, layered libraries and publisher-owned independent
integration contracts. Keep .NET 11, Muflone, EF Core, SQL Server 2025,
shared `dbo` with isolated ownership, centralized migrations, file-based
Aspire and ServiceDefaults.

Children registers structured wishes and publishes versioned CloudEvents
directly to Event Hubs. SantaClaus durably receives before checkpoint,
evaluates through an in-process Agent Framework/Foundry adapter, supports
review and explicit Santa decisions, and publishes informational/authorized
Service Bus events separately. The web view combines authoritative snapshots
and SignalR version hints. Elfi and Renne remain external capabilities,
not additional services implemented by this feature.

Technical decisions and verified evidence are in [research.md](research.md).
The [carrier](../../.specify/memory/domain/santaclaus-domain-carrier.md)
retains domain/educational distinctions; no inferred AI output has business
authority.

## Technical Context

**Language/Version**: C#, .NET SDK 11.0.100, `net11.0`.

**Primary Dependencies**: Muflone 10.2.2; EF Core SqlServer/Design 11.0.0;
Aspire AppHost SDK/hosting 13.6.5; Event Hubs Processor 5.12.2; Blobs 12.30.1;
Service Bus 7.21.0; Agent Framework OpenAI 1.28.0; Azure.AI.OpenAI 2.1.0;
Azure.Identity 1.21.0; Microsoft.Identity.Web 4.18.0; SignalR.Client 11.0.0.
Preserve baseline OpenTelemetry/service discovery dependencies.

**Storage**: One application SQL Server 2025 database; module-owned tables
in `dbo`, distinct DbContexts, centralized migrations and separate migration
history tables. Blob Storage contains checkpoint/ownership metadata only.

**Testing**: Baseline xUnit/VSTest, real SQL Server 2025 integration tests,
contract/schema tests, deterministic WebApplicationFactory/Kestrel and Playwright,
Aspire-composed live integration checks. No EF InMemory relational certification.

**Target Platform**: Windows development with Linux containers; ASP.NET Core
server workloads. Local composition is the existing file-based AppHost.
Cloud provisioning/deployment is not delivered by this feature.

**Project Type**: Distributed web application with two business modules,
each having Web and WebApi; no new independently deployed AI/Elfi/Renne host.

**Performance Goals**: Correct receipt and recovery, no duplicate business
effects, consistent current views. No approved latency/throughput SLA.
Technical defaults: evaluation concurrency 1, overall AI deadline 60 seconds,
renewable lease 120 seconds renewed every 30 seconds; UI reconciliation
15 seconds. The durable-work retry budgets below are configurable technical
defaults, not business retry limits.

**Constraints**: Synthetic data only; explicit Santa authority; no inter-module
implementation references or SQL access; no inferred identities; no silent
failures, fabricated confidence, production test adapters or content telemetry.
Single WebApi/Web replica initially; scale-out live fan-out is not claimed.

**Scale/Scope**: Six stories, FR-001--FR-032, SC-001--SC-007. Structured
Children registration and transport alignment are included; complete warehouse,
inventory, production, packaging and shipping engines are excluded.

## Constitution Check

*GATE: evaluated before research and re-evaluated after Phase 1.*

The [constitution](../../.specify/memory/constitution.md), version 1.0.0,
explicitly adopts the Children layout, SQL Server 2025/EF, shared `dbo`,
separate context histories in central migrations and Event Hubs ingress.
These are constitutional rules, not per-plan exceptions. The historical
ratification-date TODO does not suspend their authority.

| Gate | Pre-research | Post-design evidence |
|------|--------------|----------------------|
| SQL Server 2025 + EF only | PASS | State, history, inbox, jobs, outbox and quarantine use owned SQL tables. |
| DbContext/layer isolation | PASS | Project matrix below; no shared entities or cross-module joins. |
| `dbo` and central migrations | PASS, confirmed baseline | Separate context/history ownership; no application database added. |
| Children owns submission | PASS | Structured registration and source-assigned references in version 2. |
| Santa owns decisions | PASS | Token-authorized command boundary and append-only decisions. |
| Event-only module integration | PASS | Children -> Event Hubs -> Santa; no fallback receive endpoint. |
| Synthetic-only, original/history retained | PASS | Immutable source records, versioned outcomes, diagnostics allowlist. |
| Few justified services | PASS | Two SantaClaus hosts; jobs run inside WebApi. |
| Conflicting global layout/transport memories | PASS | Constitution 1.0.0 supersedes conflicting older examples; T001 aligns subordinate memories without amending policy. |
| Unresolved design/policy questions | PASS | Maintainer choices resolved in research R01/R02/R07; model/runtime strategy resolved in R06. |

No constitutional exception is required for this design. Before source
implementation, align subordinate memories to version 1.0.0 while preserving
historical decisions. Any actual policy change requires a separate explicit
constitutional amendment; T001 cannot grant a future waiver.

## Project Structure

### Documentation (this feature)

```text
specs\001-santaclaus-infrastructure\
  spec.md
  plan.md
  research.md
  data-model.md
  quickstart.md
  checklists\requirements.md
  contracts\
    http-api.yaml
    integration-events.schema.json
    integration-events.examples.json
    messaging.md
    realtime.md
```

`tasks.md` belongs to `/speckit-tasks` and is not generated here.

### Source Code (repository root)

```text
Pirloverflow.SaaS.slnx
global.json
.config\dotnet-tools.json       [dotnet-ef 11.0.0]
src\
  Directory.Build.props
  Directory.Packages.props
  Children\                    [selectively port and extend baseline]
    Pirloverflow.SaaS.Children.{Web,WebApi,Contracts,Domain,Application,Infrastructure}\
  SantaClaus\
    Pirloverflow.SaaS.SantaClaus.{Web,WebApi,Contracts,Domain,Application,Infrastructure}\
  Contracts\
    Pirloverflow.SaaS.Children.IntegrationEvents\
    Pirloverflow.SaaS.SantaClaus.IntegrationEvents\
  Pirloverflow.SaaS.Migrations\
  Pirloverflow.SaaS.ServiceDefaults\
  Pirloverflow.SaaS.AppHost\apphost.cs
tests\
  Children\                    [preserve applicable baseline tests]
  SantaClaus\
    Pirloverflow.SaaS.SantaClaus.UnitTests\
    Pirloverflow.SaaS.SantaClaus.IntegrationTests\
    Pirloverflow.SaaS.SantaClaus.ContractTests\
    Pirloverflow.SaaS.SantaClaus.EndToEndTests\
```

Brace groups above abbreviate separate projects, not literal directory names.
Create projects only with corresponding behavior/tests. No `src` directory
or solution from this tree exists yet on the current branch; porting is real
implementation work, not an assertion that the baseline is already wired.

**Structure Decision**: Follow the explicitly requested Children layout rather
than the obsolete `XmasDev2026` service tree. Web runs UI only; WebApi owns
application composition and background lifecycles. No separate Worker is needed.

### Dependency and runtime ownership

| Component | Allowed compile-time references | Responsibility |
|-----------|---------------------------------|----------------|
| SantaClaus.Web | SantaClaus.Contracts, ServiceDefaults | UI, OIDC, delegated HTTP/hub client per user circuit. |
| SantaClaus.WebApi | Application, Infrastructure, Contracts, ServiceDefaults | Minimal API, JWT policies, hub, hosted lifecycles and health. |
| SantaClaus.Application | Domain, SantaClaus.IntegrationEvents | Cases, transactions through interfaces, review/decision policy and neutral results. |
| SantaClaus.Infrastructure | Application, Domain, both independent IntegrationEvents projects | EF/repositories, transport mapping, inference and outbox adapters. |
| SantaClaus.Domain | Muflone and base .NET | Aggregate, value objects, registered wishes and business decisions. |
| Contracts / IntegrationEvents | Base .NET only | DTOs / public message schemas, never EF or aggregate types. |
| Migrations | Children.Infrastructure, SantaClaus.Infrastructure | Both contexts' generated migrations; no inverse project references. |
| AppHost | Technical hosting packages only | Path-based process/resources composition, no business references. |

No SantaClaus implementation references a Children implementation, and vice
versa. Within-module HTTP Web -> WebApi does not relax that module boundary.

## Phase 0 - Research decisions

[research.md](research.md) resolves baseline integration, structured registration,
model/provider, package versions, authentication, durable processing, broker
limits, local/cloud validation and live-view consistency. Package publication
is verified; restoring/compiling the entire combined stack remains the first
code-validation gate. No production capacity has been certified.

## Phase 1 - Design

### Owned state and concurrency

Use [data-model.md](data-model.md). `LetterCase` is the Muflone aggregate;
each registered wish has independent review, decision and fulfillment axes.
Muflone aggregate version and UI `CaseVersion` are distinct counters.
Use SQL `rowversion` for optimistic concurrency and a monotonically incremented
`CaseVersion` for UI/If-Match. Read a detail snapshot in one short serializable
transaction over indexed SantaClaus-owned tables, with no network calls.

All commands first recognize a matching idempotency receipt, then check
If-Match and domain authority. Same command/body/actor returns the original
result; conflicting key reuse is 409, stale new commands are 412.
Commit changed state, history, outbound facts and UI hints atomically.
Original input, accepted evaluations, reviews and decisions are append-only.

### Intake, processing and publication

1. Children uses structured version-2 registration and a source-owned outbox.
   Capacity preflight precedes acceptance; actual send follows SQL commit.
2. WebApi starts Event Hubs processing without a UI or receive-HTTP call.
   It validates the envelope, source references and duplicate identity,
   then commits receipt/inbox/history/work. Checkpoint only contiguous safe
   progress. Durable quarantine is the only way past a rejected event.
3. A leased SQL job invokes the evaluator outside transactions. Completion
   checks lease token, input revision and existing outcomes before acceptance.
   Timeout/network/invalid/refused output remains a technical problem,
   not a fabricated successful assessment.
4. Evaluation completion queues an informational warehouse event. Only an
   explicit authorized Santa approval queues fulfillment authorization.
   The same SQL transaction creates a lightweight UI invalidation.
5. Dispatch with stable event IDs; record attempts and pending/in-flight/sent
   states. A send acknowledgment does not mean Elfi accepted the work.
6. Consume Elfi/Renne facts into inbox first. Hold causally premature facts
   pending their predecessor/approval rather than discarding them or
   guessing a later state; acknowledge after durable storage. Reconcile
   pending facts when dependencies arrive.

See [messaging contract](contracts/messaging.md) and its schemas/examples.
No global delivery order or exactly-once cross-system transaction is promised.

### Durable-work retry policy

This is the canonical A1 policy for evaluation jobs and both modules' outboxes,
including Santa UI hints. It does not impose a business deadline or replace
Service Bus `MaxDeliveryCount=10`.

| Work / options prefix | MaxAttempts | InitialDelaySeconds | MaxDelaySeconds | MaxElapsedSeconds | AttemptTimeoutSeconds |
|-----------------------|-------------|---------------------|-----------------|-------------------|-----------------------|
| Evaluation / `SantaClaus:Evaluation:Retry` | 5 | 2 | 30 | 900 | 60 |
| Santa outbox / `SantaClaus:Outbox:Retry` | 8 | 5 | 60 | 900 | 30 |
| Children outbox / `Children:Outbox:Retry` | 8 | 5 | 60 | 900 | 30 |

All five options must be positive integers; maximum delay must be at least
initial delay and elapsed budget at least the attempt timeout. Invalid options
fail startup explicitly. The evaluation timeout is the existing overall
60-second inference deadline, not another nested retry layer.
Each prefix also has non-secret `ConfigurationRevision` (initial value `initial`);
it must be nonblank and changed after a recorded configuration correction.
It is a deployment revision identifier, never credentials or a hash of secrets.

1. Persist the policy snapshot, cycle start and deadline on the first committed
   claim of a cycle. Queue residence before that claim is not elapsed execution
   time. Each committed claim increments the lifetime attempt number and cycle
   count, even if the process crashes before making an external call. Lease
   recovery retains the consumed count and records the interrupted attempt.
2. With UTC `TimeProvider`, after transient failure number `n` in the cycle,
   schedule `finishedAt + min(MaxDelaySeconds, InitialDelaySeconds * 2^(n-1))`.
   Durable retries use no jitter; test time is controllable. Honor a valid
   longer provider Retry-After instead of retrying early; invalid values produce
   a safe diagnostic and use the policy delay.
3. Before claiming, and after failure or lease expiry, stop automatic work when
   the count reaches MaxAttempts, UTC reaches the cycle deadline, or the next
   due time reaches/exceeds that deadline. Atomically retain the work as
   `NeedsAttention`, clear its due time and record a safe budget-exhaustion
   problem/attempt. Associated Santa cases receive a version/UI hint; Children
   retains its own source-owned dispatch evidence, not a Santa table write.
   UiHint failures retain operational dispatch/attempt evidence only: no new
   case problem, case version or hint is created by hint bookkeeping.
4. No attempt starts at the deadline. Its cancellation deadline is the earlier
   of its timeout and remaining cycle budget. Outbox leases use the same
   120-second/30-second renewal defaults as evaluation. SDK/model automatic
   retries must be disabled so one committed claim is one external attempt.
   Service Bus receiver redelivery is a separate mechanism.
5. Persist budgets and due times across restarts. A lease token fences late
   results, and a new retry cycle cannot accept an old cycle's completion.
   No network call occurs inside the SQL claim/completion transaction.

Failure classification is explicit:

| FailureClass | Examples | Automatic action / manual eligibility |
|--------------|----------|---------------------------------------|
| `Transient` | Known network faults, timeout, HTTP 408/429/5xx, retryable broker faults, expired leases/process interruption; send acknowledgment lost | Retry within the persisted budget; after exhaustion support may start a new cycle. Unknown send outcome reuses the same event ID/body. |
| `Configuration` | Authentication/authorization, missing deployment/entity, encoded capacity failure | Immediate NeedsAttention. Retry only after a recorded corrective action and a changed, validated non-secret ConfigurationRevision; capacity also requires a successful encoded-batch preflight outside SQL. |
| `InvalidOutput` | Model refusal, malformed/schema-invalid response, invented/missing wish references | Immediate NeedsAttention, no success event. Retry only after the evaluator model/deployment/instruction/schema revision changes and validates; retained input/evidence remain unchanged. |
| `InvalidWork` | Invalid immutable outbound contract or source references | Immediate NeedsAttention/quarantine; no retry of the same invalid work through the support endpoint. Correction belongs to its owning workflow. |
| `Unexpected` | Unclassified/programming fault | Retain safe failure evidence, escalate and signal host supervision; no catch-all automatic retry. |

SQL/checkpoint/quarantine unavailability in an Event Hubs receive callback
remains an exception to bounded work cycles: retain that callback and retry
transient persistence failures with capped backoff/jitter until commit or
cancellation. Never exhaust a budget by returning over an unhandled event.

`Santa.Support` retry requires reason, current If-Match, a current eligible
`NeedsAttention` job/outbox and no active lease or accepted/sent result.
Evaluation jobs must also pass current input/human-revision guards. Later
human history does not itself invalidate a committed outbox fact or permit
changing its body; downstream causal/decision guards remain authoritative.
Recognize an identical committed command
before rechecking its old ETag. Ineligible work returns 409
`technical_retry_not_eligible`; stale new intent remains 412.
A successful command increments RetryCycle, resets only the cycle count and
cycle timing/policy snapshot for the next claim, and queues existing work.
It preserves lifetime attempts, identities, immutable bodies and all evidence;
it never invokes inference/send synchronously. A distinct authorized command
is required for every further exhausted cycle. Children replay remains its
separate operator-controlled, source-owned procedure defined below. UiHint dispatch is not
eligible for the case-problem retry command; periodic snapshot reconciliation
recovers a lost hint without recursive notifications.

### Children replay requests and bounded cycles (U2)

Replay is an operator configuration contract, not a new HTTP endpoint, service
or business decision. Supply `Children:ReplayRequestId` (GUID),
`Children:ReplayFromUtc` (UTC instant) and `Children:ReplayReason` (nonblank)
together, or omit all three. Missing/invalid members fail configuration
explicitly. A new GUID is required for each intentionally new replay.

Children persists a request receipt and immutable event-ID manifest in its
own `dbo.ChildrenReplayRequests` and `dbo.ChildrenReplayItems` tables:

1. In one owned SQL transaction, match RequestId before creating work.
   The same ID and normalized FromUtc/reason/producer namespace/hub return
   the stored request/progress; changed input fails explicitly with
   `children_replay_request_conflict`. A completed or failed request is not
   reopened by supplying its ID again.
2. For a new request, materialize IDs of committed, retained version-2 source
   facts with OccurredAtUtc >= FromUtc into the manifest with the receipt.
   Use an owned SERIALIZABLE transaction and indexed target-range locking,
   with a filtered unique active-target index as the concurrency backstop;
   do not assume a timestamp/identity watermark proves commit order.
   Do not copy payloads into a second store.
   The manifest is fixed; later submissions use normal publishing and require
   a new explicit request if they must also be replayed.
3. Serialize request creation per producer target; only one request may be
   Pending/Running for that target. A different ID while one is active fails
   with `children_replay_in_progress`, never implicitly supersedes it.
   On startup resume persisted active work even if replay settings were cleared.
   Clearing settings is not cancellation; it only removes a request to create.
   An active request bound to a different configured namespace/hub causes
   explicit `children_replay_target_mismatch` before dispatch; restore the
   intended target, never silently retarget its assigned cycles.
4. Admit manifest items in bounded SQL batches. Wait for any live outbox lease;
   reconcile an expired lease as interrupted work without undoing its attempts.
   Validate immutable work and required remediation; perform capacity preflight
   outside SQL and recheck row version/lease when admitting.
   An ineligible item becomes NeedsAttention with a safe reason and no assigned
   cycle, leaving its old outbox work unchanged; it does not block the request
   indefinitely or force an otherwise forbidden retry.
5. In one transaction, a Pending item opens exactly one new outbox RetryCycle
   and records AssignedRetryCycle before becoming Queued. This explicit intent
   may replay an already Sent fact or replace a pending/exhausted technical
   cycle, but cannot bypass InvalidWork. Configuration/Unexpected failures
   require recorded correction and a changed validated ConfigurationRevision;
   capacity failure additionally requires a successful encoded-batch probe.
   Close the previous technical cycle in evidence, never erase its attempts.
6. Preserve EventId, source, occurred time, causation, letter/wish references
   and serialized body. Reset only cycle-local count/timing/policy for its
   first claim, retain lifetime attempts, and use the existing bounded
   Children outbox policy. Repeated admission/ambiguous SQL commit reads the
   assigned item and MUST NOT increment RetryCycle twice.
7. Normal dispatch atomically records Sent plus item Succeeded for that
   assigned cycle, or NeedsAttention plus its item failure. Request completion
   is derived from all manifest items: all succeeded means Completed; once all
   are terminal, any failure means terminal NeedsAttention. An empty manifest
   completes with an explicit zero count, not a claim that delivery was tested.
   The coordinator reconciles request state from committed items on startup/
   each pass, guarded by request RowVersion; a lost/racing final-item callback
   cannot strand a fully settled request as Running.
8. A restart resumes the manifest, assigned cycles, due times and budgets.
   It does not open a cycle per startup or regenerate the manifest. After
   terminal failure, corrected operator intent uses a new RequestId; the old
   request/history remains. This source operation does not use Santa.Support
   or read/write Santa tables. Remove the three settings after the operation;
   leaving them set merely retrieves the same durable receipt.

### Broker recreation and checkpoint recovery (U3)

An ordinary process restart reuses the active checkpoint container. Retention
replay on an existing healthy hub also keeps it: republished facts get new
positions after the receiver's current progress. Neither path rotates a store
because of an authentication, SQL, network or inference outage.

For confirmed hub/emulator recreation, or an explicitly diagnosed unusable
checkpoint, use this coordinated operator procedure before source replay:

1. Quiesce all Children outbox/replay publishers and stop every Santa receiver
   replica for the affected namespace/hub/group. Verify hosts and in-flight
   callbacks/sends have stopped. Keep SQL and existing Azurite/Blob data intact.
2. For recreation, make the configured hub/group available again. Create a
   fresh, empty dedicated checkpoint container, for example
   `santaclaus-intake-<recovery-guid-in-32-lowercase-hex>`. Keep the old container
   unchanged for diagnosis; never delete shared storage or reset application SQL.
3. Configure `SantaClaus:Intake:CheckpointContainerName` to that name on every
   receiver replica; default is `santaclaus-intake-checkpoints`. Local mode
   uses its existing Azurite account. Live mode also requires the supplied
   container URI to name that same container and the scoped permissions to it.
   Provision live resources explicitly, never as an implicit startup fallback.
4. Start receivers with only the new container. No checkpoint exists for any
   partition there, so Earliest applies, not an old offset/sequence reused
   under the same namespace/hub/group. Verify intake readiness/ownership and
   the configured container on all replicas before restarting publishers.
   Do not add a Children-to-Santa readiness call or normal startup dependency.
5. Start Children only after the receiver barrier. If a persisted replay is
   active, resume its existing cycles until terminal; never rearm its completed
   items. Then create a new explicit U2 request covering all retained source
   facts at risk, including facts marked Sent/Succeeded before recreation:
   those acknowledgments proved only publication to the old broker, not Santa
   receipt. An old manifest's resumption alone cannot certify reset recovery.
   Verify all selected valid original IDs in Santa and semantic uniqueness;
   subsequent checkpoints belong only to the new container.
6. Retain the new name/URI across subsequent restarts; it is the active store,
   not a temporary switch back to the stale container. All replicas must keep
   using it. No automatic container rotation, checkpoint copying, generation
   inference from sequence numbers or old-container cleanup is introduced.

For retention-only recovery, confirm the receiver has a valid current position
before republishing. If its checkpoint is unusable, use the same explicit
barrier/fresh-store procedure rather than silently resetting offsets.
Local tests retain SQL and old Azurite checkpoints and force lower reused broker
positions; supplied-resource live tests do not recreate Azure entities implicitly.

### Human workflow and commitment guards

Original text remains visible beside each proposal. PirlOverflow records the
five recommendation kinds; Santa records the five decision outcomes and alone
supplies clarification. Decisions normally target wishes awaiting a decision,
deferred, or resubmitted after clarification; a stale/committed request cannot
replace a recent decision or an approved gift implicitly.

The current command surface does not introduce a separate pre-preparation
cancellation/replacement workflow. Existing policy permitting such workflows
is not revoked, but their operational orchestration is outside the enumerated
cases in this specification. In particular a new decision cannot be used as
a shortcut to cancel/replace an approval after preparation has started.

The cutoff worker uses UTC `TimeProvider` and the configured Christmas season,
20 December 18:00. It serializes against the same case concurrency guard as
Santa's commands, records the pre-authorized policy outcome for pending/
deferred/clarification wishes and emits no fulfillment authorization.
Late approval requires an explicit Santa exception reason and new decision;
history remains. No technical failure runs the cutoff policy.

### Web, security and updates

The [HTTP contract](contracts/http-api.yaml) defines versioned submission,
read, recommendation, clarification, decision, delivery correction and technical
retry operations. RFC 9457 errors have stable codes and safe correlation.
App roles and delegated scopes are enforced server-side. No actor, approval
authority, tenant or group authorization is taken from client-supplied values.
Render original/model text as encoded text, never trusted HTML.

[Realtime contract](contracts/realtime.md) defines subscribe-before-snapshot,
version hints, reconnect and periodic reconciliation. No full letter is pushed.
An inaccessible/lost connection is shown as stale, not healthy. Single-instance
hosting avoids an unapproved backplane. Treat Blazor's browser circuit and
Web -> WebApi hub connection as two different authenticated lifecycles.

### Aspire resources and readiness

Keep the file-based AppHost and `AddCSharpApp` with paths relative to its
directory, for example `..\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\...csproj`.
Use names `children-web`, `children-webapi`, `santaclaus-web`,
`santaclaus-webapi`. Attach Web -> WebApi discovery/readiness only.

| Resource | Consumers | Initialization and readiness |
|----------|-----------|------------------------------|
| SQL Server 2025, database connection `SqlServer` | Children/Santa WebApi, migration commands | Pin 2025 image; distinct owned tables. |
| Central migrations | Two ordered `dotnet ef database update` command resources | Per-context design-time factories; each API waits for successful completion. |
| Event Hubs, hub `children-letters`, group `santaclaus-intake` | Children producer, Santa receiver | Entities configured before clients; Earliest without checkpoint. |
| Blob/Azurite, active CheckpointContainerName | Santa receiver | Default `santaclaus-intake-checkpoints`; validated configurable name/URI, fresh empty store only under the explicit U3 procedure. |
| Three Service Bus topics/subscriptions | Santa sender/monitor and future actors | Entity definitions and filters in messaging contract. |
| Foundry inference configuration | Santa evaluation adapter only | Real endpoint/deployment; failure degrades evaluation, never substitutes a fake. |
| Entra configuration/certificate | Santa Web/WebApi | Single-tenant applications, API scope and roles required. |

Do not provision Azure implicitly during local start; local hosting uses
explicit emulators, while live-test mode references supplied Azure resources.
AppHost supplies connection strings/configuration; Web receives no SQL/broker
secrets. `SqlServer` matching is explicit, not inferred from arbitrary resource
names. Migrations use centralized assembly and context-specific history tables;
Infrastructure never references the migrations assembly at compile time.

Liveness checks the process. Intake readiness requires valid intake settings,
SQL/migrations, running processor and checkpoint access. Evaluation health
reports unavailable Foundry separately; a runtime inference outage can retain
new work while intake remains available. Invalid required configuration fails
explicitly instead of masquerading as a healthy receiver.

### Validation and requirement traceability

| Requirements | Design / verification |
|--------------|-----------------------|
| FR-001--FR-006 | Version-2 intake, immutable registration, semantic inbox, poison quarantine, SQL-outage and checkpoint/restart tests. |
| FR-007--FR-012 | Durable leased jobs, structured validation, confidence/quantity boundaries, late-response fencing and review tests. |
| FR-013--FR-018 | Entra policies, idempotent optimistic commands, clarification/cutoff and commitment guard tests. |
| FR-019--FR-023 | Distinct evaluated/approved contracts, transactional outbox, send-crash replay and downstream contract tests. |
| FR-024--FR-028 | Consistent snapshots, per-wish counters, authorized hub, reconnect/lost-hint and delivery-correction browser tests. |
| FR-029--FR-032 | Correlated identifiers, safe telemetry, truthful readiness and one deliberately diagnosed failure. |
| SC-001--SC-007 | Repeatable scenarios and expected outcomes in quickstart; test adapters never certify live-cloud behavior. |

Enable only allowlisted telemetry. Explicitly disable agent/chat sensitive-data
capture, including environment-driven message-content capture; do not trace
raw prompts, completions, original text, emails, tokens or exception bodies.
Reject a configuration enabling `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT`
instead of silently exporting content despite application-level defaults.
Use IDs, safe error codes, stage, attempt and timing for diagnostics.

### Post-design gate

PASS for the scoped design against constitution 1.0.0; no baseline waiver.
Live model availability, correct installed CLI, restored combined dependencies
and real-Azure reliability are execution prerequisites with explicit checks,
not unverified success claims. All artifacts are design only.

Planning validation performed:

- All nine design outputs exist; local document links resolve, required plan
  sections are present and there are no unresolved clarification/template markers.
- JSON Schema Draft 2020-12 validates all nine event examples. Eight malformed
  variants are rejected; registration/correlation, producer sequences and the
  complete predecessor/loading chain are consistent.
- OpenAPI passes the official OpenAPI 3.1 meta-schema; local references and
  all 11 operation identifiers resolve. Request-shape checks cover the five
  decisions, mandatory approval data, quantity exceptions and retained invalid
  source quantity text.
- FR-001--FR-032 are traced above; the quickstart provides explicit measured
  acceptance gates for SC-001--SC-007.
- U2/U3 refinement adds only Children-owned replay metadata under central
  migrations and an explicit checkpoint-store option/runbook. It preserves
  constitution 1.0.0, shared `dbo`, immutable originals and module ownership;
  no new business module, endpoint, host or persistence technology is needed.
- Actual Git branch remains `feature/santaclaus-infrastructure`; feature
  discovery resolves this directory. No source was ported, no runtime/build
  validation was claimed, and task generation remains a separate command.

## Complexity Tracking

| Deviation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Children layout/`dbo`/Event Hubs vs obsolete global examples | Explicitly adopted by constitution 1.0.0 | Following superseded examples contradicts the current constitution and requested baseline. |
| Structured version-2 submission | Source-assigned wish/child references are mandatory and confirmed | Text splitting or Santa-created identities violates ownership. |
| SQL inbox, jobs, outbox, quarantine and UI reconciliation | Distinct crash windows and lossy hints require durable state | Memory queues, dual writes or push-only UI lose accepted work or state. |
| Children replay receipt and manifest | Bind explicit operator intent to exactly one bounded cycle per selected source fact | A process flag or timestamp alone cannot preserve selection/authorization across restarts or ambiguous commits. |
| Narrow experimental AppHost diagnostic suppression | Required file-based project composition in Aspire 13.6.5 | Replacing the AppHost or adding preview hosting packages violates the selected baseline. |
