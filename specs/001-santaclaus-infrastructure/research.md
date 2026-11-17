# Research - SantaClaus

**Date**: 2026-11-17
**Scope**: [specification](spec.md), scope B. Read-only research; no restore,
agent invocation, cloud provisioning or application execution was performed.

## R01 - Source baseline and governance

**Decision**: Port only the required files from Children commit
`28cc8fca426b652d97d7dbcf23d0a6dda4af8c66`. Do not merge its branch history.
The maintainer selected this approach during planning.

**Rationale**: The current branch contains documentation, not the Children
solution, hosts or application source. Reuse its solution, shared settings,
AppHost, ServiceDefaults, migrations project, Children projects and relevant
tests; do not generate a competing scaffold. Preserve current feature artifacts.

The [carrier](../../.specify/memory/domain/santaclaus-domain-carrier.md)
records explicit maintainer decisions overriding obsolete architecture examples:
`Pirloverflow.SaaS`, .NET 11, SQL Server 2025, EF Core, `dbo`, centralized
migrations, event-only Children/SantaClaus collaboration and Event Hubs ingress.
Constitution version 1.0.0 now explicitly adopts these decisions; no per-plan
waiver is needed. Its original ratification date remains unknown without
suspending its authority. Align subordinate memories before implementation.

**Alternatives considered**: History merge, rejected by the maintainer;
independent scaffolding, rejected because it duplicates the requested baseline;
following obsolete module names or allowing cross-module SQL reads, rejected.

**Evidence**:
[Children tree](https://github.com/pirloverflow/xmasdev2026/tree/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66),
[Children constitution](https://github.com/pirloverflow/xmasdev2026/blob/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66/.specify/memory/constitution.md).
The local SDK list includes `11.0.100`; the installed Aspire CLI is `13.5.3`,
not the baseline `13.6.5`. No tool installation/update was performed.

## R02 - Registration and incompatible legacy events

**Decision**: The maintainer approved structured wish entries in Children,
alongside the original letter. Children assigns `LetterId`, a synthetic
per-submission `ChildReference`, and a stable `WishId` for each declared entry
before publication. This does not introduce a child directory or infer that
two submissions belong to the same person.

Use a new version-2 submission contract/event. Keep existing version-1 types
and data intact. No automatic extraction of registered wishes in SantaClaus,
email-derived identity, newline splitting, or version-1-to-version-2 upcast.
Historical version-1 events are durably classified as requiring registration
alignment and cannot authorize fulfillment. Their original content is retained.

Entries preserve `originalText` and nullable `originalQuantityText`. Quantity
is not parsed into a positive integer at submission: explicit invalid values
must reach review rather than be silently repaired. At least one declared
entry follows the existing letter-with-one-or-more-wishes baseline; an entry
may still be uninterpretable and require review.

**Rationale**: The existing DTO contains only name, email and free text.
Versioning avoids pretending it already contains registered wish identifiers.
Retries reuse the same request key and return the same registered identifiers.

**Alternatives considered**: Registering wishes in SantaClaus would change
approved ownership; requesting an external child identity would add unsupported
identity policy. Neither was selected.

## R03 - Small deployment and pure domain

**Decision**: Add SantaClaus Web and WebApi, matching Children. WebApi hosts
intake, durable evaluation processing, outbox dispatch, progress consumption,
cutoff processing and the SignalR hub. The evaluation service is an application
abstraction with an in-process Infrastructure adapter; remote inference still
uses Foundry. No independent AI, Elfi, Renne or per-stage service is added.

**Rationale**: Two hosts preserve UI/backend separation without adding runtime
boundaries solely to illustrate another pattern. Domain uses Muflone aggregates;
EF persists explicit state plus append-only history, not a new event store.
Restore aggregate state/version without raising new business events; domain
events remain internal, not wire contracts.

**Evidence**: Muflone `AggregateRoot` exposes protected `Id`, `Version`,
`Register` and `RaiseEvent`; its aggregate interface separates application of
events from the uncommitted-event collection. Package metadata confirms the
requested version, not a certified combined build:
[Muflone 10.2.2](https://api.nuget.org/v3-flatcontainer/muflone/10.2.2/muflone.nuspec).

**Alternatives considered**: Worker per activity, separate hosted Foundry agent
and event sourcing add unnecessary processes or storage semantics.

## R04 - Durable receipt before checkpoint

**Decision**: Use `EventProcessorClient` with one dedicated consumer group,
`santaclaus-intake`, and a dedicated checkpoint container for this hub/group.
Start from `EventPosition.Earliest` when there is no checkpoint. Replicas of
the same intake share group/container; their processor identifiers differ.

Atomically commit inbox, received aggregate, history and evaluation work in
SQL. Checkpoint only the highest consecutively handled position of a partition.
An event is handled only after successful intake, recognized duplicate, or
durable quarantine. Checkpoint cadence is bounded by 100 handled events or
5 seconds of active event processing; shutdown flushes only safe progress.
These are technical defaults, not throughput or recovery SLAs.

There is no SDK retry guarantee for a failed event handler. During transient
SQL failure keep the current callback pending, retry with capped exponential
backoff and jitter, and respect its cancellation token. Do not return over
unhandled data or checkpoint a later event. On cancellation return without a
checkpoint; a new owner can replay it. A deterministic invalid event is written
to SQL quarantine first. If that write fails, the same blocking/retry rule applies.
Unexpected faults signal the host supervisor and unhealthy intake; never rely
on a broad catch, console output, or throwing from the callback as recovery.

**Rationale**: Handler invocation is sequential per partition; progress past
an unhandled event loses its retry opportunity. Inference is outside this
callback. Duplicates after commit-before-checkpoint are absorbed by the inbox.
Use `(source, id)` for semantic deduplication. Quarantine uses a local observation
GUID reused only within the current callback's SQL retries; broker positions and
payload hashes are non-unique diagnostics. New callbacks retain new observations,
including identical or different poison bytes at reused positions after reset.
Position alone cannot identify broker generations or semantic republishing.

**Alternatives considered**: Checkpoint before commit, memory-only queues,
consumer group per replica and non-transactional receipt were rejected.

**Sources**:
[handler lifecycle and cancellation](https://github.com/Azure/azure-sdk-for-net/blob/Azure.Messaging.EventHubs.Processor_5.12.2/sdk/eventhub/Azure.Messaging.EventHubs.Processor/samples/Sample03_EventProcessorHandlers.md),
[partition processing](https://learn.microsoft.com/en-us/azure/event-hubs/event-processor-balance-partition-load),
[CloudEvents](https://github.com/cloudevents/spec/blob/v1.0.2/cloudevents/spec.md).

## R05 - Transport bounds, replay and local emulators

**Decision**: Send structured CloudEvents JSON; no claim-check store or chunking.
Children preflights the serialized event with the producer batch API before
committing an accepted version-2 submission. `TryAdd` failure becomes explicit
HTTP 413, labelled transport capacity, retaining the UI draft. If capacity
cannot be checked because the broker is unavailable, return an explicit
retryable 503, not an accepted receipt. No broker send occurs inside SQL.
The dispatcher checks again and retains/escalates an unsendable accepted event
if deployment capacity has changed; it never drops the outbox record.

**Rationale**: The actual encoded-event budget depends on broker tier and
metadata. Do not invent a maximum business letter length or approximate a
passing size solely from character count. Standard Event Hubs/emulator limits
and Service Bus emulator limits differ; downstream notifications omit full
letters, but their dispatchers must still validate capacity.

Retain source event/outbox evidence. Replay is bounded by Event Hubs retention;
there is no unlimited broker durability claim. Children owns recovery beyond
retention or after emulator reset: a one-shot dispatcher replay configured with
the required-together `Children:ReplayRequestId`, `Children:ReplayFromUtc` and
`Children:ReplayReason` settings selects retained version-2 facts into a durable
request/manifest. It republishes original identities under bounded assigned
cycles and appends attempts. Clear the settings after recovery; if retained,
the same RequestId only retrieves/resumes that intent. SantaClaus never reads
Children tables. R05b defines this contract and the receiver checkpoint barrier.

Use Event Hubs emulator `2.2.0` and separate checkpoint Azurite `3.35.0`,
as pinned by Aspire 13.6.5, for local AMQP smoke tests. Both Kafka and AMQP
are supported; the Kafka-only producer/consumer restriction concerns Kafka.
Do not assume event/entity persistence after emulator restart. Recreate
configured entities and use source replay. Service Bus emulator is likewise
not a durable production broker.

Retain SQL quarantine across the reset test. The observation identity in
[data-model.md](data-model.md#quarantine-observation-identity-u1) deliberately
avoids dependence on a discoverable broker-generation identifier or an operator
remembering to rotate one. The trade-off is explicit repeated poison observations,
not loss of evidence or duplicated accepted business work.

**Alternatives considered**: Claim-check requires a new content-access contract;
chunking adds reassembly; relying on emulator volumes for durable broker
history contradicts documented emulator limitations.

## R05a - Durable technical retry and escalation (A1)

**Decision**: Adopt the deterministic configurable defaults, classification and
manual-cycle guards in [the plan](plan.md#durable-work-retry-policy). Persist
attempt/time budgets with owned work; do not reset them at process restart.
SDK retries do not multiply a claimed attempt. Event Hubs receive callbacks
retain their separate until-commit-or-cancellation rule.

**Rationale**: An exhausted-work test requires an exact stopping condition.
Five evaluation attempts and eight outbox attempts within a 900-second cycle
are initial engineering defaults, not measured capacity claims or domain rules.
Explicit support cycles retain evidence and avoid automatic infinite recovery.

**Alternatives considered**: Unbounded durable-job retries hide escalation;
process-local counters lose the budget on restart; treating technical exhaustion
as rejection violates Santa's authority. Coordinate-unique quarantine cannot
preserve different observations after broker recreation.

**Sources**:
[Event Hubs quotas](https://learn.microsoft.com/en-us/azure/event-hubs/event-hubs-quotas),
[batch capacity](https://learn.microsoft.com/en-us/dotnet/api/azure.messaging.eventhubs.producer.eventdatabatch.tryadd),
[Event Hubs emulator](https://learn.microsoft.com/en-us/azure/event-hubs/overview-emulator),
[Service Bus emulator](https://learn.microsoft.com/en-us/azure/service-bus-messaging/overview-emulator),
[pinned Event Hubs image](https://github.com/microsoft/aspire/blob/v13.6.5/src/Aspire.Hosting.Azure.EventHubs/EventHubsEmulatorContainerImageTags.cs),
[pinned storage image](https://github.com/microsoft/aspire/blob/v13.6.5/src/Aspire.Hosting.Azure.Storage/StorageEmulatorContainerImageTags.cs).

## R05b - Durable replay intent and fresh checkpoint scope (U2/U3)

**Decision**: Adopt the plan's
[Children replay request protocol](plan.md#children-replay-requests-and-bounded-cycles-u2)
and [coordinated checkpoint recovery](plan.md#broker-recreation-and-checkpoint-recovery-u3).
Two Children-owned SQL tables retain intent and selected IDs; the existing
outbox owns send attempts. No new endpoint, host or cross-module SQL access is
needed. Default checkpoint-container naming becomes an explicit validated option.

**Rationale**: RequestId plus an immutable manifest separates a new authorized
replay from restart/resumption. Atomic item/cycle assignment prevents an
ambiguous commit or restart from resetting a bounded budget. Selecting event
IDs once avoids a moving timestamp cursor or destructive copying of facts.
Completed and failed requests retain their result until a distinct operator intent.

The SDK resumes the last checkpoint and coordinates ownership through its
checkpoint store. Reusing namespace/hub/group names is not proof that old
offsets belong to a recreated entity. A fresh dedicated container after the
receiver/publisher stop barrier provides an unambiguous no-checkpoint start.
The new container remains active on later ordinary restarts; SQL inboxes,
quarantine and source evidence remain intact.
An earlier source send receipt proves only publication to the old broker.
After active work settles, a new explicit request must cover the at-risk
range, including already Sent/Succeeded facts; resuming a partially successful
old request does not republish its completed items or prove receiver recovery.

**Alternatives considered**: Treating ReplayFromUtc or process start as a fresh
request loses durable intent. Reopening outbox work without an atomic receipt
can repeatedly renew budgets; a runtime-only cursor cannot resume a frozen
selection. Silently deleting checkpoints or rotating on every transient outage
risks concurrent consumers and hides the reason for recovery. No automatic
broker-generation detection or destructive shared-container reset is added.

**Evidence**:
[Event processor ownership and checkpoint resume](https://learn.microsoft.com/en-us/azure/event-hubs/event-processor-balance-partition-load).
The protocol is a design decision; no live reset or retention test was executed.

## R06 - Evaluation, model and confidence

**Decision**: Use `Microsoft.Agents.AI.OpenAI` with an Azure OpenAI model
deployment managed through Foundry, via `AzureOpenAIClient`, `GetChatClient`
and `AsAIAgent`. Use typed `RunAsync<T>` structured results, a linked operation
deadline and cancellation. The resource endpoint is an Azure OpenAI endpoint,
not a Foundry project URL. No agent tools may approve, persist or publish.

The initial model choice is `gpt-5.4-mini`, model version `2026-03-17`,
selected as a documented structured-output candidate. Deployment name, endpoint
and identity are environment configuration, not literals or resources provisioned
by this plan. A live validation gate must verify the configured deployment,
synthetic extraction results and availability before the live demonstration.
No region, quota, price or tenant capacity has been verified.

Confidence is `null` until independently calibrated for model, instructions,
schema and held-out examples. Model self-reported certainty is not calibration.
Initially uncertain live results go to review; direct progression additionally
requires explicit verified identification/completeness. Tests may supply
labelled calibrated fixtures to exercise the exact 89%/90% boundary. There is
no hidden production fallback to test responses or an alternative model.

Store provenance, response outcome, refusal/validation failures and attempts.
Validate references against registered wishes; invented, missing or repeated
wish references invalidate application of the result. A unique durable job and
lease/fencing token guard results; a crash may repeat inference, not acceptance
of a business effect. Superseded outputs remain history.

**Alternatives considered**: Hosted/multi-agent orchestration is unnecessary;
`Microsoft.Agents.AI.Foundry` stable 1.5.0 is a valid direct-inference provider
but adds a different project endpoint/SDK path; its newer connector was preview.
Larger models remain a future measured decision, not an automatic fallback.

**Sources**:
[provider](https://learn.microsoft.com/en-us/agent-framework/integrations/by-component/model-providers/azure-openai),
[typed results](https://learn.microsoft.com/en-us/agent-framework/agents/structured-outputs),
[model capabilities](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/concepts/models-sold-directly-by-azure#gpt-54),
[model lifecycle](https://learn.microsoft.com/en-us/azure/foundry/openai/concepts/model-retirement-schedule),
[content-safe telemetry](https://learn.microsoft.com/en-us/agent-framework/agents/observability).

## R07 - Authenticated human authority

**Decision**: The maintainer selected single-tenant Microsoft Entra ID.
Web uses OIDC authorization-code flow and a secure server cookie; WebApi/hub
validate delegated access tokens, issuer, tenant, audience, expiry and scope
`access_as_user`. Application roles are `Santa.Read`, `Santa.Review`,
`Santa.Decide`, `Santa.Support`; read accepts any of these, other operations
require their explicit role. Identity comes from validated claims, never the body.

Web obtains per-user API tokens server-side using Microsoft.Identity.Web.
Use certificate credentials from the environment/certificate store for the
confidential Web client. No singleton user token or shared user hub connection.
State-changing browser interactions retain antiforgery protection. WebApi is
bearer-only; anonymous access does not become an authenticated demo identity.
Test authentication exists only in test assemblies via explicit DI overrides.

**Alternatives considered**: Local Identity accounts were offered but not
selected; fake headers or anonymous production authorization were rejected.

**Sources**:
[web app calling an API](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-web-app-call-api-app-configuration),
[JWT validation](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-11.0).

## R08 - Live view is a reconciled projection, not a message log

**Decision**: Use an authorized WebApi SignalR hub and a per-circuit .NET
client in Web. Subscribe and await acknowledgment, buffer lightweight version
hints, then fetch an authoritative consistent snapshot. A hint is not a delta:
if its version exceeds the snapshot, fetch again; do not apply imaginary
intermediate state. Re-subscribe and reload on reconnect.

Poll the current case version, or refresh the current list, every 15 seconds
while visible and on circuit resume. This covers a lost final hint with no
later event. Never replace version V with a response older than V. Register
the handler before starting/subscribing; dispose connections with the circuit.

Each user is authorized for the operations group and requested letter group.
Groups are routing, not authorization. Initial deployment has one WebApi and
one Web instance; processor concurrency/idempotency tests still exercise
multiple consumers. Multi-replica live fan-out needs a separately approved
backplane/service or per-instance reconciliation design, not an implied
capability of the single-instance plan.

**Rationale**: Group membership is lost after reconnect; automatic reconnect
does not retry the initial start and eventually stops. Retry initial connection
explicitly and keep the stale/disconnected banner until snapshot recovery.
Close hub connections on token expiry; refresh delegated tokens on reconnect.

**Sources**:
[groups](https://learn.microsoft.com/en-us/aspnet/core/signalr/groups),
[client reconnect](https://learn.microsoft.com/en-us/aspnet/core/signalr/dotnet-client),
[scale-out](https://learn.microsoft.com/en-us/aspnet/core/signalr/scale),
[Blazor hosting](https://learn.microsoft.com/en-us/aspnet/core/blazor/host-and-deploy/server).

## R09 - Packages, local composition and validation gates

**Decision**: Keep baseline package versions; add the verified stable packages
below through central package management. File-based AppHost package directives
must use matching versions. No package is installed during planning.

| Dependency | Version selected | Evidence/qualification |
|------------|------------------|------------------------|
| .NET SDK / target | 11.0.100 / net11.0 | SDK installed; baseline global.json. |
| Muflone | 10.2.2 | Published net10.0 asset; consumed by compatibility. |
| EF Core SqlServer / Design / dotnet-ef | 11.0.0 | Published net11.0; Design remains development-only. |
| Aspire SDK and hosting integrations | 13.6.5 | Published; Event Hubs, Storage, SQL Server and Service Bus hosting packages. |
| Azure.Messaging.EventHubs / Processor | 5.12.2 | Published stable. |
| Azure.Storage.Blobs | 12.30.1 | Published stable. |
| Azure.Messaging.ServiceBus | 7.21.0 | Preserve Children baseline. |
| Microsoft.Agents.AI.OpenAI | 1.28.0 | Stable; compatible assets, not a native net11.0 asset. |
| Azure.AI.OpenAI | 2.1.0 | Stable; provider dependency graph must be restored/locked together. |
| Azure.Identity | 1.21.0 | Stable; development credential and production managed identity. |
| Microsoft.Identity.Web | 4.18.0 | Published stable, verified from NuGet index. |
| SignalR.Client / Mvc.Testing / JwtBearer | 11.0.0 | Published stable. |
| xUnit / runner / Test SDK / Playwright | 2.9.3 / 3.1.5 / 18.11.1 / 1.64.1 | Preserve baseline test stack. |

Use core SDK transport clients rather than adding Aspire client wrappers
unnecessarily; ServiceDefaults supplies telemetry/health integration explicitly.
Aspire hosting is retained. `AddCSharpApp` paths are relative to the AppHost
directory, not the shell; its experimental diagnostic requires a narrowly
documented suppression. Do not reference generated `Projects.*` types from
a file-only AppHost. Explicitly pin application SQL to SQL Server **2025**,
not the integration's 2022 default. A Service Bus emulator's private 2022
database is broker internals, never an application store.

For real Event Hubs, follow the processor README's conservative requirement:
Data Owner scoped to the individual hub, plus Blob Data Contributor scoped
to the checkpoint container; producer gets Data Sender. Aspire defaults are
broader and must not silently determine cloud grants. The SDK docs disagree
on whether Receiver alone suffices for metadata calls; this plan does not
promise that narrower untested configuration or auto-escalate permissions.
SQL, Service Bus and Foundry identities likewise receive only required scopes.

Live cloud ownership/rebalance, retention and RBAC tests are mandatory
opt-in acceptance checks; emulators do not certify them. Test-only factories
can host Kestrel for browser tests with deterministic inference/authentication.
The ordinary product hosts never expose those substitutions.

**Sources**:
[NuGet flat-container index](https://api.nuget.org/v3/index.json),
[file-based AppHost](https://aspire.dev/integrations/dotnet/c-file-based-apps/),
[CLI start](https://aspire.dev/reference/cli/commands/aspire-start/),
[processor prerequisites](https://github.com/Azure/azure-sdk-for-net/blob/Azure.Messaging.EventHubs.Processor_5.12.2/sdk/eventhub/Azure.Messaging.EventHubs.Processor/README.md),
[Kestrel test factory](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.mvc.testing.webapplicationfactory-1.usekestrel?view=aspnetcore-11.0).

## Resolution status

All design choices are resolved. Environment identifiers, credentials and
deployment names are required runtime inputs, not unresolved architecture.
Published assets and documentation were verified; combined compilation,
emulator operation and real-cloud behavior remain explicit implementation
validation gates, not results claimed by this research.
