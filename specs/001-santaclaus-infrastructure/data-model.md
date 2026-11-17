# Data Model - SantaClaus

**Scope**: [spec.md](spec.md), [plan.md](plan.md).
All application tables use SQL Server 2025/EF Core, schema `dbo`.
Names prefixed `Children` or `SantaClaus` have that module as sole owner.
Foreign keys never cross module ownership. Blob checkpoints are technical
processor metadata, not domain state.

## Aggregate and consistency boundary

`LetterCase` is a Muflone aggregate containing registered wishes and current
business outcomes. `LetterId`, `WishId` and `ChildReference` are source-assigned
GUID value objects; `ChildReference` identifies the synthetic recipient of one
submission, not an inferred global child identity.

Three distinct versions:

- `AggregateVersion` (`int`): Muflone business-event version, restored with state.
- `CaseVersion` (`bigint`): monotonic view/command revision, incremented in
  every transaction changing any state displayed for a case.
- `RowVersion` (`rowversion`): EF optimistic concurrency token, never a clock
  or global ordering guarantee.

All writers update the parent case and its version in the same transaction
as affected owned rows. A detail/snapshot read uses one short serializable
transaction; no inference, broker or human wait occurs inside it.

## Children-owned registration changes

| Table | Keys and fields | Invariants |
|-------|-----------------|------------|
| `ChildrenLetters` | Existing `LetterId`, name/email/original text/submitted time; add nullable `ChildReference`, `SeasonYear`, `RegistrationVersion` for legacy rows | Version-2 rows require source reference and season. Existing rows/originals are not rewritten. |
| `ChildrenRegisteredWishes` | `WishId` PK; `LetterId` FK; `Ordinal`; `OriginalText`; nullable `OriginalQuantityText` | Unique `(LetterId, Ordinal)`; assigned once for an idempotent submission. Equal texts do not imply equal wishes. |
| `ChildrenSubmissionRequests` | Existing request identity; add request-body hash and contract version | Same key + same body returns the original receipt; different body is a conflict. |
| Existing integration-event/outbox tables | Append version-2 event and delivery attempts; add the owned durable-work retry fields below | Receipt, wishes, source event and pending dispatch commit atomically. Legacy event payloads remain immutable. |
| `ChildrenReplayRequests` | `RequestId` GUID PK; normalized FromUtc, reason, producer namespace/hub, request hash, captured UTC time, state and RowVersion | One durable receipt and fixed manifest per operator intent; no automatic new request on startup. |
| `ChildrenReplayItems` | Composite PK `(RequestId, EventId)`; owned FKs to request/source fact; nullable AssignedRetryCycle, state, safe error code and RowVersion | At most one assigned outbox cycle per manifest item; immutable membership, no copied payload or Santa FK. |

Use the existing synthetic child name/email as original data, not matching
keys. Version-2 input has one or more declared entries; semantic gift
recognition is not a submission requirement. `null` quantity means omitted;
empty/invalid explicit text is retained for review.

### Children replay request and manifest state (U2)

- Replay settings are a required-together triple: RequestId GUID, UTC FromUtc
  and nonblank reason. Request hash covers their normalized meaning plus the
  validated producer namespace/hub. Reusing the ID with a different body/target
  is an explicit conflict; process start time is never the request identity.
- Request state is `Pending`, `Running`, `Completed` or terminal `NeedsAttention`.
  Namespace is a normalized validated DNS name (`nvarchar(253)`); hub name
  is validated/normalized (`nvarchar(256)`). A filtered unique index on that
  target pair for Pending/Running backs the owned SERIALIZABLE target-range
  lock. Persist source-fact IDs and receipt in that same transaction.
- Manifest selection includes committed retained v2 facts at capture with
  OccurredAtUtc >= FromUtc; membership cannot grow after capture. Capture time
  describes the snapshot, not a globally ordered commit cursor.
- Item state is `Pending`, `Queued`, `Succeeded` or `NeedsAttention`.
  `AssignedRetryCycle` is null until admission; assignment and opening the new
  outbox cycle commit atomically. A replayed transaction sees the assignment
  and cannot increment that item's cycle again.
  A check enforces positive assigned cycles and nonnull assignment for
  Queued/Succeeded; ineligible items may fail with null assignment and a safe
  error, without changing the prior outbox cycle.
- Admission has no live lease and enforces the plan's work/remediation guards.
  Replaying Sent or pending/exhausted valid work is explicit operator intent,
  not an automatic restart. InvalidWork never becomes eligible through replay.
- Dispatch completion or exhaustion updates its matching item atomically.
  All successful items complete the request; all-terminal items with any
  failure make the request NeedsAttention. Reconcile from committed items on
  startup/each coordinator pass with request RowVersion, not a volatile
  final-item notification. Empty manifests report zero.
- Persisted Pending/Running requests resume even without replay environment
  settings. A terminal request never opens more cycles; further operator
  recovery needs a new RequestId. Preserve receipts, manifests and prior attempts.
  A configured target mismatch fails explicitly before dispatch; replay cannot
  retarget persisted assigned work.
- Index request target/state for serialized admission and item request/state
  plus EventId/AssignedRetryCycle for progress updates. No cross-module query,
  second event copy, new database or business aggregate is introduced.

## Owned durable-work retry fields

Evaluation jobs and each module's outbox store these technical fields in their
own tables; this is a shared contract description, not a shared DbContext.
The [retry policy](plan.md#durable-work-retry-policy) defines values and transitions.

- `AttemptNumber` is a lifetime monotonic counter, never reset by support.
- `RetryCycle` starts at 1; `CycleAttemptCount` starts at 0.
- `CycleStartedAtUtc`, `CycleDeadlineUtc`, `RetryPolicySnapshot` are nullable
  before a cycle's first claim, then persisted atomically with that claim.
  The snapshot contains the five policy values and non-secret ConfigurationRevision.
- `FailureClass` and `FailureConfigurationRevision` are nullable before failure.
  FailureClass is `Transient`, `Configuration`, `InvalidOutput`, `InvalidWork`
  or `Unexpected`; evaluation provenance identifies the failed evaluator revision.
- CycleAttemptCount is charged when a claim commits, including a claim whose
  worker crashes before an external call. Restart/lease expiry does not reset it.
- Attempts retain retry cycle, lifetime number, policy/evaluator revision and
  safe failure classification; interrupted/failed/completed evidence is append-only.
- Support opens a new cycle without deleting past attempts; cycle count/timing/
  snapshot reset, lifetime identity/count and immutable payload do not.
  Children operator replay uses its own durable request/item admission with the
  same preservation rules, not the Santa.Support endpoint.
- `NextAttemptAtUtc` is null for `NeedsAttention` and terminal work. Eligibility
  checks the persisted count/deadline as well as lease and due time.

## SantaClaus-owned tables

### `SantaClausLetters`

- `LetterId` PK; `ChildReference`; `SeasonYear`.
- `ChildName`, `ChildEmail`, `OriginalText` (`nvarchar(max)`).
- `SubmittedAtUtc`, `ReceivedAtUtc` (`datetimeoffset`).
- `Source`, `SourceEventId`, `SourceRequestId`, canonical registration hash.
- `RegistrationVersion`, `InputRevision`, `AggregateVersion`, `CaseVersion`,
  `RowVersion`.
- `IntakeState`: `Registered` or `RegistrationProblem`.
- `EvaluationState`: `Pending`, `Running`, `RetryScheduled`, `Completed`,
  `NeedsAttention`.

Original fields and source registration are immutable after insertion. A
replayed identical registration is a no-op; a different registration for the
same letter is quarantined as a conflict. Hash input includes the versioned
canonical registration values, not transport position or trace IDs.

### `SantaClausWishes`

- `WishId` PK; `LetterId` owned FK; source `Ordinal`, original text/quantity.
- `ReviewState`: `PendingEvaluation`, `NeedsReview`, `ReadyForSanta`,
  `ClarificationPending`.
- `DecisionState`: `Pending`, `Approved`, `ApprovedAlternative`, `Rejected`,
  `ClarificationRequested`, `Deferred`, `NotFulfilledCutoff`.
- Nullable `ActiveDecisionId`, `AcceptedEvaluationId`, interpreted gift and
  normalized quantity.
- Nullable fulfillment phase: `ProductionPlanning`, `InProduction`,
  `GiftPreparation`, `PackageReady`, `Loaded`, `InDelivery`, `Delivered`,
  `AwaitingDeliveryConfirmation`, `NotFulfilled`.
- Nullable active `PackageId`, last applied operational event and original
  delivery-confirmation reference.

Review, decision, technical evaluation and fulfillment are separate axes.
No error value overwrites an approved/rejected business outcome. No single
letter outcome is inferred from one wish: the view returns counts per axis.

### `SantaClausEvaluationJobs`

- `JobId` PK; `LetterId` FK; `InputRevision`; unique `(LetterId, InputRevision)`.
- `Status`: `Pending`, `Leased`, `RetryScheduled`, `Succeeded`, `NeedsAttention`,
  `Superseded`.
- `AttemptNumber`, `NextAttemptAtUtc`, `LeaseToken`, `LeaseUntilUtc`,
  `LastSafeErrorCode`, `RowVersion`.

Claim/renew a lease in short SQL transactions. A worker accepts completion
only for its current lease token and unchanged input revision. A timed-out
worker cannot apply its result after another worker has taken over. Lease
expiry permits another attempt, not a second logical job or second approval.
Technical attempts can be retried by support without changing domain decisions.
The owned retry fields above bound claims; an exhausted, invalid or refused
attempt stays visible under the plan's explicit recovery guards.

### `SantaClausEvaluations` and `SantaClausWishProposals`

- Evaluation PK `EvaluationId`; `JobId`, attempt number, input revision,
  start/end time, model ID/version, deployment, instruction/schema versions.
- Outcome `Accepted`, `Invalid`, `Refused`, `Failed`, `Superseded`; safe
  failure code and protected original response evidence, never exported
  verbatim to diagnostics.
- Proposal key `(EvaluationId, WishId)`; interpreted gift description and
  optional catalog reference, proposed quantity, ambiguity/completeness flags,
  reasons and nullable independently calibrated confidence.
- Nullable `CalibrationId` identifies the calibration supporting a score.
  Confidence range is 0--100; no calibration means no authoritative score.

Every returned wish reference must belong to this registration. Unknown,
duplicate or missing references prevent acceptance of the result. Quantities
are positive integers when validated; omitted defaults to one. Explicit
invalid quantities and values over ten require review. An explicit Santa
quantity exception is distinct from model normalization.

### `SantaClausReviews`, `SantaClausDecisions`, `SantaClausHistory`

Reviews are append-only: review ID, wish/letter IDs, kind, actor claim reference,
reason, proposed interpretation/alternative, timestamp, input revision and
optional superseded review. Only Santa-authored clarification changes the
authoritative clarified input.

Decisions are append-only: decision ID, wish/letter IDs, one of the five
Santa outcomes, approved gift/quantity when applicable, actor, reason,
approval time, decision revision and explicit late/quantity exception reasons.
Cutoff policy application is an append-only history fact with the approved
policy reference, not a fabricated interactive Santa identity.

History records the immutable occurrence, affected wish, prior/new outcomes,
authority, reason, causation/event references and committed case version.
Corrections append new history; they do not erase the original record.

### `SantaClausInbox`, `SantaClausQuarantine`, `SantaClausOperationalFacts`

| Table | Key fields | Purpose |
|-------|------------|---------|
| Inbox | `Source` (known contract source, nvarchar(200)), `EventId` GUID unique pair; type, payload hash, letter ID, transport, received/applied times and broker coordinates | Deduplicate semantic events across replay/republishing. Unknown sources/IDs go to quarantine. |
| Quarantine | `QuarantineId` GUID PK generated once per callback/delivery; broker namespace/entity/partition/sequence where available, original bytes, metadata, payload hash, safe error code, status, first-seen time and resolution history | Durable observations; coordinates and hashes are non-unique diagnostic data. |
| OperationalFacts | Event ID FK; wish, child, approval, package references; producer source/stream ID/sequence, predecessor event ID, stage, occurrence time, actor attestation; `Pending`, `Applied`, `Conflict` | Retain premature facts until causal prerequisites arrive; never compare independent producer counters as global time. |

Inbox insertion is atomic with intake/application changes, or with durable
storage of a pending operational fact. The receiver can then acknowledge.
An application worker applies facts and creates history/UI hints atomically.
Missing dependencies are a visible waiting/problem state, not grounds for
inventing an outcome or losing the received fact.

#### Quarantine observation identity (U1)

Allocate QuarantineId locally and capture bytes, receive time and metadata once
before the first SQL write for that delivery. The payload hash is SHA-256 of
the original bytes, not a canonicalization of possibly invalid JSON.
Reuse that ID and immutable evidence during retries of the callback, including an
ambiguous commit acknowledgment. A matching PK and identical immutable bytes/
metadata returns the already committed observation; a mismatch is an explicit
integrity fault, never an overwrite.

A redelivery/new callback allocates a new ID, even with identical bytes or reused
broker coordinates after restart, deletion or recreation of an entity. Retain
both observations and their resolution histories. Coordinates, event IDs and
payload hashes MUST NOT have a quarantine uniqueness constraint or trigger a
destructive upsert. They may group observations diagnostically, not merge evidence.
This intentionally permits multiple observations of one poison event; it does
not create a second letter/job. Valid semantic duplicates still use the inbox.
No broker-generation ID or emulator persistence guarantee is assumed.

### `SantaClausOutbox` and `SantaClausDeliveryAttempts`

- Stable `EventId` PK; `LetterId`, optional wish, business causation, event type,
  transport destination (`ServiceBus` or `UiHint`), immutable serialized body,
  trace references, created time and committed case version.
- Mutable dispatch state `Pending`, `Leased`, `Sent`, `NeedsAttention`;
  lease token/expiry, next attempt and current safe error code.
- Append-only attempt ID, event ID, start/end, outcome and safe failure code.
- The owned retry fields and per-attempt cycle metadata above; policy snapshots
  and due times survive crashes and manual recovery preserves event IDs/bodies.
- One authorization event identity per accepted approval decision; evaluation
  notifications and approval authorizations have different identities/types.

Marking a Service Bus event sent changes the UI-visible publication status
and creates a new case version/UI hint. Marking a UI hint dispatched does
**not** create another hint or increment the displayed version, preventing
an infinite notification loop. A successfully dispatched hint does not prove
that a browser received it.

### `SantaClausCommandReceipts` and `SantaClausProblems`

Command receipt key `(ActorObjectId, CommandId)`; operation/target/body hash,
committed response status/body, letter/wish and timestamp. Record in the same
transaction as the command effects. Match idempotency before checking the
old If-Match of an identical successful retry. Reused key with another
operation/body fails explicitly.

Problems have ID, letter/optional wish, technical category, safe code, relevant
job/event reference, stage, opened/resolved time and current recovery state.
Recovery attempts append history and never decide rejection or non-fulfillment.

## Required indexes and data integrity

- Owned foreign keys only; `SantaClausWishes.WishId` and
  `(LetterId, Ordinal)` unique.
- Inbox `(Source, EventId)` unique; aggregate `LetterId` unique independent of
  source event identity. Compare canonical payload hashes on duplicate keys.
- Quarantine QuarantineId is the only observation uniqueness key; broker
  coordinates and payload hash have non-unique diagnostic indexes.
- Children replay RequestId and `(RequestId, EventId)` uniqueness enforce
  receipt/manifest idempotency; item assignment and outbox-cycle opening are atomic.
- Evaluation work unique per input revision; pending work indexed by
  `(Status, NextAttemptAtUtc, LeaseUntilUtc)`.
- Operational dependencies indexed by predecessor, approval and wish.
  Producer source/stream/sequence is unique within operational facts.
  Outbox eligibility similarly indexed; authorization identity unique by
  decision, not merely by broker duplicate-detection window.
- History indexed by letter and committed case version/time; list uses
  `(ReceivedAtUtc, LetterId)` for stable paging.
- Use a transactionally incremented case counter, not a global identity
  allocation as proof of commit ordering. No cross-case total order is needed.
- Enforce immutable originals/history through repository rules, EF save guards
  and integration tests. No runtime `EnsureCreated`, hand-applied schema SQL
  or EF annotations on domain types.

## State transitions and authority

| Current state / condition | Allowed transition | Authority and guard |
|---------------------------|--------------------|---------------------|
| Registered receipt | Evaluation pending | Intake commit, once per registration. |
| Pending work | Running -> completed/retry/problem | Lease owner; invalid output is not success. |
| Ambiguous/incomplete proposal | NeedsReview | Explicit validation, never automatic rejection. |
| Complete verified proposal | ReadyForSanta | Calibrated >=90% plus other checks, or explicit verified rules without invented score. |
| NeedsReview | Recommendation / Santa clarification | Reviewer recommends; Santa clarifies; preserve both. |
| ReadyForSanta / reconsidered deferred | Five decision outcomes | Santa role, matching case version, required reason. |
| Pending/deferred/clarification at cutoff | NotFulfilledCutoff | Confirmed season policy, serialized with decisions; no authorization event. |
| NotFulfilledCutoff | Explicit late approval | Santa exception reason, new history; no silent reversal. |
| Approved | ProductionPlanning -> InProduction or GiftPreparation | Trusted Elfi fact for the active approval; predecessor recorded. |
| GiftPreparation | PackageReady -> Loaded -> InDelivery | Responsible producer and causal facts; no gift change/cancellation shortcut. |
| Loaded/InDelivery | Delivered | Matching child/wish, prior loading and explicit Delivery Elf confirmation. |
| Confirmed outcome | Corrected outcome | Santa-only correction preserving original; no duplicate fulfillment. |

No cancellation or substitution is inferred from failure. The specification
does not add the independent operational workflow for pre-preparation changes.
Domain guards still reject attempts to reuse a decision as a post-preparation
replacement or cancellation.

## Migration and retention rules

Generated migrations live in `Pirloverflow.SaaS.Migrations`, with histories
`dbo.ChildrenEfMigrationsHistory` and `dbo.SantaClausEfMigrationsHistory`.
Infrastructure selects the migrations assembly at runtime; it does not reference
it back. Order migration command resources to avoid concurrent deployment DDL.

Existing Children rows remain representable as legacy registration. Add new
columns compatibly; do not fabricate historical wish/child IDs. No retention
duration was approved: this feature introduces no deletion job for originals,
decisions, event evidence or replay history. This is not a claim of a regulatory
retention policy or permission to process real children.

Replay receipts/manifests are included in preserved source evidence. Their
tables and retry fields belong in `ChildrenRegisteredLettersV2` under the
central migrations project, before T026 is accepted. Checkpoint recovery
rotates only the technical container reference under U3; it never resets SQL
or removes the old Blob store as an application retention job.
