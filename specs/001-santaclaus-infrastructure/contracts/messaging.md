# Messaging and evaluation contracts

Machine-readable envelopes:
[schema](integration-events.schema.json),
[synthetic chain examples](integration-events.examples.json).
Ownership/data rules: [data model](../data-model.md).

## Entities and routing

| Transport/entity | Producer | Consumer/subscription | Accepted types |
|------------------|----------|-----------------------|----------------|
| Event Hubs `children-letters` | Children | `santaclaus-intake` consumer group | `children.letter-submitted.v2` |
| Service Bus topic `santa-operations` | SantaClaus | `elves` | `santaclaus.letter-evaluated.v1`, `santaclaus.wish-approved.v1` |
| Service Bus topic `elves-operations` | Future Elfi capability | `santa-monitor` | `elves.fulfillment-progressed.v1` |
| Same topic | Future Elfi capability | `reindeer` | Same type, `stage=PackageReady` |
| Service Bus topic `reindeer-operations` | Future shipping capability | `santa-monitor` | `reindeer.shipment-progressed.v1` |

Set Service Bus application properties `ce_type`, `ce_source`, and `stage`
for operational facts. The Reindeer subscription filters by both type and
stage; other filters use accepted types. Topic-scoped producer identities
and receiver-scoped consumer identities are distinct. A type/source string
does not itself establish authority: validate the receiving entity's
configured producer boundary too.

No Elfi/Renne service is created here. Their publishers/consumers must
implement these contracts later; test publishers are explicitly synthetic.
The independent `SantaClaus.IntegrationEvents` project describes these
capabilities within the existing SantaClaus business module, not new modules.

## Wire conventions and application validation

- CloudEvents 1.0 structured UTF-8 JSON, transport content type
  `application/cloudevents+json`; `datacontenttype=application/json`.
- Event IDs, letter/wish/child/command references are GUIDs in these
  versioned application contracts. CloudEvents itself does not impose GUIDs.
- `source` is the canonical publisher URN; `id` is assigned once when the
  outbox fact is recorded. Re-sends preserve both and the serialized fact.
- `correlationid` equals `data.letterId`; `subject` is `letters/{letterId}`.
  Children `causationid` equals its request ID; approval causation is the
  accepted human command ID; progress causation is its predecessor fact.
- Times are UTC instants. Preserve W3C trace context if valid; reject invalid
  trace metadata without accepting it as a new business identity. Reject
  duplicate critical JSON keys rather than silently accepting the last value.
- Children entries have unique wish IDs and unique contiguous ordinals,
  all under the same child/letter reference. Neither names nor emails are
  matching keys. The request/event schema version is part of the content hash.
- A receiving envelope with matching source/id but a changed payload is a
  conflict, not a harmless duplicate. Likewise for a changed registration
  under the same `LetterId`, even if the event ID differs.
- The JSON schema verifies shape; application checks also verify cross-field
  equality, ownership, active approval, registered references and state.
- Service Bus `MessageId=CloudEvent.id`, `CorrelationId=LetterId`,
  `Subject=CloudEvent.type`. Do not copy full text/email into properties.
- Event Hubs partition key is canonical `LetterId`. No cross-partition FIFO
  is claimed. Initial position without checkpoint is Earliest. A recreated
  hub uses the coordinated fresh-container procedure below, not old offsets.

## Registration versioning

Children publishes `ChildrenLetterSubmittedV2` because the existing version-1
payload has no registered wishes or recipient reference. New version-2 UI
collects original letter plus declared wish entries and assigns identifiers
server-side in the accepted submission transaction. Optional omitted quantity
becomes `null` in the event; explicit invalid text is preserved.

The original C# version-1 type is not edited in place. Unsupported legacy
events are stored and flagged for source registration alignment, not silently
split into invented wishes. Replay does not mutate historical facts. An
explicitly corrected source registration must have its own reviewed contract;
this feature does not pretend an automatic historical upcast exists.

## Evaluation is not an authorization

`SantaLetterEvaluatedV1` records a completed accepted interpretation and which
registered wishes need review. The warehouse may display it but must not reserve,
produce or package anything because of it. Failed/invalid attempts do not
produce this successful-completion event.

`SantaWishApprovedV1` records one explicit Santa decision and the approved
gift/quantity. `decisionId` is the idempotency boundary for operational work;
an approval's retries do not create another request. Gifts/quantities differ
from the original only when Santa explicitly approved an alternative/exception.
`quantity > 10` requires a nonempty Santa quantity-exception reason.
After cutoff, approval requires the separately audited late-approval reason.

The inference adapter takes one registration/input revision and returns:

- Evaluation/attempt identity and model/deployment/instruction/schema provenance.
- One proposal per registered wish: same wish ID, interpreted gift, proposed
  quantity, completeness/ambiguity flags and reasons.
- Nullable calibrated confidence and calibration reference, never an
  authoritative self-reported model score.
- Explicit refusal/invalid/failed outcome when structured output is unusable.

The application validates results, controls revision/lease fencing and routing,
and creates all durable state and messages. The agent has no tool granting
authorization and cannot choose an actor identity.

## Operational facts, ordering and confirmations

Each producer uses its own `producerStreamId` and monotonically increasing
`producerSequence` for a wish/approval. Enforce unique
`(source, producerStreamId, producerSequence)`. Do not compare sequences
from Elfi and Renne as if they were one global stream.

`predecessorEventId` links the actual business handoff, including across
producer boundaries:

```text
Santa approval
  -> Elfi ProductionPlanning
  -> Elfi InProduction [only when needed]
  -> Elfi GiftPreparation
  -> Elfi PackageReady
  -> Renne Loaded
  -> Renne InDelivery
  -> Delivery Elf confirmation
```

Bypassing production is a fact asserted by the responsible Elfi capability
under its approved stock/reservation policy, not a Santa projection decision.
A package can relate to multiple wishes; each affected wish gets its own
fact referencing the same package and correct approval. No one-package-per-
letter assumption is introduced.

Hold an early event pending until its predecessor, registered references and
active approval are available; acknowledge only after this durable storage.
Conflicting branches, changed child/package association or an obsolete approval
become visible conflicts, not a regression. The first planning fact references
the recorded approval event. Source event IDs remain searchable even after
the source outbox is marked sent.

`Delivered` additionally requires `loadingEventId` referencing the matching
recorded Loaded fact and `deliveryConfirmed=true` attested by a `DeliveryElf`.
Renne's logistics producer may carry this attestation but cannot invent the
role or replace Santa's authority over exceptions. A valid trace or authenticated
broker connection is not proof of actual delivery.

Santa corrects a confirmed result through the authorized HTTP command,
preserving original confirmation, actor and reason. A correction does not
queue another shipment automatically. Technical retries never produce
rejection/cancellation/Not Fulfilled.

## Acknowledgment, errors and recovery

- Event Hubs: commit successful intake/duplicate/quarantine before moving the
  safe partition watermark. Retry transient persistence failure on the current
  event; no later checkpoint may pass it.
- Service Bus: disable automatic completion. Commit inbox/application effects
  or a pending fact, then complete. Redelivery after a lost acknowledgment
  is idempotent.
- Invalid deterministic messages are quarantined; for Service Bus they may
  then be explicitly dead-lettered with a safe code. A DLQ entry is not a
  terminal business outcome.
- Configure Service Bus `MaxDeliveryCount=10` as a technical default; an
  exhausted message remains an operational escalation, not a rejected wish.
- Processing leases and dispatch attempts follow the
  [durable-work retry policy](../plan.md#durable-work-retry-policy): persisted
  attempt/time budgets, explicit error classes, cancellation, fencing and
  manual recovery guards. MaxDeliveryCount is not the SQL-work budget.
- Quarantine records use the [observation identity](../data-model.md#quarantine-observation-identity-u1),
  never a unique broker-position key. Retry the current SQL write with its
  existing QuarantineId; a new delivery creates a separate retained observation.
- Source replay uses original event IDs; consumer replay never edits the
  original fact. Children uses its durable operator request and manifest;
  startup resumes the same assigned cycles, not a new replay budget.
  Santa never queries that history directly.
- Emulator resets can lose broker data even with volumes. Real-cloud tests,
  not local volumes, certify retention, ownership, rebalancing and RBAC.

## Operator replay and checkpoint recovery contract (U2/U3)

The [source replay protocol](../plan.md#children-replay-requests-and-bounded-cycles-u2)
requires ReplayRequestId, ReplayFromUtc and ReplayReason together. Matching
intent returns/resumes the durable receipt; changed input under an existing
ID is a conflict. A distinct intent may open one bounded cycle per selected
valid source fact, including a previously sent fact. It never rewrites the
CloudEvent envelope/body, assigns new domain IDs or bypasses remediation guards.
No new HTTP operation or integration-event schema is introduced.

After confirmed broker recreation, first follow the
[checkpoint recovery barrier](../plan.md#broker-recreation-and-checkpoint-recovery-u3):
stop all affected publishers/receivers, keep SQL/old Blob evidence, select one
fresh dedicated container for every receiver replica, verify Earliest/readiness,
then restart source publishing/replay. All replicas retain that active container
on subsequent restarts. A source receipt saying Sent proves broker publication,
not receiver processing: let any old active intent settle, then explicitly
request a new at-risk-range replay including previously Sent/Succeeded items.
Resuming an old manifest does not rearm its successful items. Verify the
existing semantic IDs in Santa's inbox/cases separately.
