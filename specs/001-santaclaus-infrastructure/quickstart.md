# Quickstart validation guide - SantaClaus

This guide validates the implementation against [plan.md](plan.md). It does not
deploy or start production services; live checks require the explicitly listed
local or cloud prerequisites.

Contract details:
[HTTP](contracts/http-api.yaml),
[messaging](contracts/messaging.md),
[event examples](contracts/integration-events.examples.json),
[live updates](contracts/realtime.md),
[state/concurrency](data-model.md).

## 1. Prerequisites and environment

- Selectively port the required Children baseline files from commit
  `28cc8fca426b652d97d7dbcf23d0a6dda4af8c66`; **do not merge branch history**.
  Preserve current specifications and integrate only directly required source,
  configuration, tests and approved architecture-memory alignment.
- .NET SDK 11.0.100, Docker with Linux containers, Aspire CLI **13.6.5**,
  and centrally pinned dependencies from research R09. The AppHost uses this
  CLI version; verify the installed version before running AppHost commands.
- Local SQL is explicitly SQL Server 2025. Event Hubs/Service Bus/Azurite
  emulators provide inner-loop transport checks, not Entra or cloud durability.
- Entra tenant and two app registrations for Santa Web/API; API scope
  `access_as_user`, role assignments for reader/reviewer/Santa/support,
  and a Web confidential-client certificate in the local certificate store
  or appropriate deployed secret store. Register the actual Web callback URI.
- Existing Foundry-managed Azure OpenAI deployment for `gpt-5.4-mini`
  version `2026-03-17`; verify actual model identity/capability before live use.
  No resource, quota or regional availability is provisioned/assumed here.
- Real Event Hubs and checkpoint Blob Storage are additionally required for
  opt-in live ownership/rebalance/retention/RBAC checks.

Do not paste tokens, keys, connection strings or private certificates into
chat, source files, command output or diagnostic logs. Set environment-specific
values outside the repository. AppHost passes only the required values to
each resource; Web receives no SQL/broker credentials.

### Configuration contract

| AppHost input/environment | Meaning |
|---------------------------|---------|
| `SANTA_TENANT_ID` | Single Entra directory, used for issuer/tenant validation. |
| `SANTA_WEB_CLIENT_ID` / `SANTA_API_CLIENT_ID` | Separate Web/API application IDs. |
| `SANTA_API_SCOPE` | Fully qualified delegated API scope ending in `access_as_user`. |
| `SANTA_WEB_CERT_THUMBPRINT` | Certificate credential lookup; never the private key contents. |
| `SANTA_AI_ENDPOINT` / `SANTA_AI_DEPLOYMENT` | Azure OpenAI resource endpoint and deployment name, not a Foundry project URL. |
| `SANTA_AI_MODEL_ID` / `SANTA_AI_MODEL_VERSION` | Expected/recorded provenance, initially `gpt-5.4-mini` / `2026-03-17`. |
| `SANTA_SEASON_YEAR` | Configured demonstration Christmas season, initially 2026. |
| `SANTA_USE_LOCAL_TRANSPORTS` | Explicit local emulator selection; live tests use supplied real resources. |
| `SANTA_EVENTHUBS_NAMESPACE` | Live-only Event Hubs fully qualified namespace; local mode uses Aspire's emulator connection. |
| `SANTA_CHECKPOINT_CONTAINER_NAME` | `SantaClaus:Intake:CheckpointContainerName`, default `santaclaus-intake-checkpoints`; active name in local and live modes, changed only by the explicit U3 procedure. |
| `SANTA_CHECKPOINT_CONTAINER_URI` | Live-only supplied checkpoint-container URI; its container name must match SANTA_CHECKPOINT_CONTAINER_NAME. Local mode uses the selected name in its explicit Azurite account. |
| `SANTA_SERVICEBUS_NAMESPACE` | Live-only fully qualified Service Bus namespace; local mode uses Aspire's emulator connection. |
| `CHILDREN_REPLAY_REQUEST_ID` | `Children:ReplayRequestId`, GUID identifying one durable operator intent; required with the following two inputs, otherwise all three unset. |
| `CHILDREN_REPLAY_FROM_UTC` | `Children:ReplayFromUtc`, inclusive UTC source-event selection bound; the selected manifest is frozen at first request creation. |
| `CHILDREN_REPLAY_REASON` | `Children:ReplayReason`, nonblank operator reason retained with the request; not business authority. |

Map these inputs to validated per-host options; connection strings for local
SQL/emulators are generated/referenced by Aspire, not copied from documentation.
Live resource references use environment secret/configuration providers.
Missing required configuration fails explicitly. Do not select test inference
or fake human identity because a live dependency is absent.

## 2. Restore and build

PowerShell examples use the actual repository location. `global.json`,
solution and project paths are rooted in this repository.

```powershell
Set-Location -LiteralPath 'C:\Sviluppo\xmasdev2026'
dotnet --version
aspire --version
dotnet tool restore
dotnet restore 'C:\Sviluppo\xmasdev2026\Pirloverflow.SaaS.slnx'
dotnet build 'C:\Sviluppo\xmasdev2026\Pirloverflow.SaaS.slnx' --no-restore
```

Expected: SDK 11.0.100, Aspire CLI 13.6.5 and successful `net11.0` compilation
with the complete restored/locked package graph. The fact that packages
publish compatible assets is not a substitute for this build.
The local tool manifest must include `dotnet-ef` 11.0.0; it is not installed
or invoked during planning.

## 3. Run focused deterministic validation

```powershell
dotnet test 'C:\Sviluppo\xmasdev2026\Pirloverflow.SaaS.slnx' --no-build --filter '(FullyQualifiedName~SantaClaus|FullyQualifiedName~Children)&Category!=LiveIntegration&Category!=DeterministicUi'
```

Expected coverage, using the existing xUnit/VSTest convention:

| Case group | Required result |
|------------|-----------------|
| Registration and receipt | Stable request/letter/child/wish identities; same key/different body is conflict; no text splitting or historical upcast. |
| Real SQL constraints/transactions | One semantic inbox entry, one case/work item, atomic state/history/outbox, preserved append-only records and compatible migrations. |
| Replay and checkpoint | Crash before/after commit recovers; a blocked earlier event cannot be passed by a later checkpoint. |
| Evaluation | 89%/90%/null confidence, quantity omitted/1/10/11/invalid, malformed/refused/late output; no autonomous approval. |
| Human authority | Reviewer cannot approve; stale new intent is 412; identical committed retry returns original result; Santa clarification is not approval. |
| Cutoff | UTC boundary, decision/cutoff concurrency, required late exception and no authorization for cutoff outcome. |
| Outbox/downstream | Informational notice never starts fulfillment; repeated approval fact does not duplicate work; premature progress remains durable and later reconciles. |
| Delivery | Loading is not delivery; wrong child/approval or missing loading/Delivery Elf confirmation cannot mark Delivered; Santa correction preserves history. |
| Health/content safety | Stopped intake is not ready; unavailable inference retains work; diagnostics exclude original text/email/prompt/output/secrets. |

### A1 - Deterministic retry/recovery acceptance

Use the [canonical policy](plan.md#durable-work-retry-policy), a controllable
TimeProvider and test-only failing adapters with SDK retries disabled.

- Evaluation defaults consume at most five committed claims. Fail each attempt
  immediately: delays are 2, 4, 8 and 16 seconds; the fifth failure creates
  NeedsAttention, no sixth claim. Outbox defaults similarly permit eight claims
  with delays 5, 10, 20, 40, 60, 60 and 60 seconds.
- Restart after a claim/crash and between due times: lifetime/cycle counters,
  due time and policy snapshot survive. A crash before the external call still
  consumes the committed claim; stale completions cannot apply.
- Advance UTC to the 900-second cycle deadline with attempts remaining: no
  new call. A due time equal to/beyond the deadline, including Retry-After,
  escalates rather than violating the provider delay or starting another attempt.
- Timeout cancellation uses the earlier attempt/cycle deadline. Verify
  Configuration/InvalidOutput/InvalidWork do not consume automatic retry loops.
- Support denial, active/superseded/sent work and missing remediation cannot
  requeue. An authorized eligible command opens one new cycle with the same
  job/event/body; repeating that command does not open a second cycle.
  Lifetime attempts and prior evidence remain; decisions do not change.
- Expire the Event Hubs callback's persistence outage beyond 900 seconds:
  no durable-work budget may skip its event. It resumes only after commit or
  cancellation, without advancing an unsafe checkpoint.

### U1 - Quarantine across broker recreation

Keep SQL intact and process poison bytes A at known broker coordinates.
Recreate only the isolated test broker/entity and deliver different poison
bytes B at the same namespace/entity/partition/sequence. Expect two observations
with different QuarantineIds and intact original bytes/metadata/history.
Deliver A again through a new callback at those coordinates: retain a third
observation even though bytes/hash match. Conversely, retry a single callback's
SQL write after an ambiguous commit using its same QuarantineId: only that
observation is reused. No quarantine coordinate/hash index is unique, no
existing evidence is overwritten and no letter or evaluation job is created.
Use controlled transport fixtures for exact coordinate reuse; the isolated
emulator reset journey additionally verifies source-owned semantic replay.

### U2 - Durable Children replay acceptance

- Exhaust an accepted source event's eight-claim cycle and include a previously
  Sent v2 fact. Submit one explicit request triple with a new GUID. Inspect the
  durable receipt/manifest and verify exactly one assigned new cycle per item,
  original EventIds/bodies and preserved lifetime attempts.
- Concurrent/repeated creation with the same ID/body produces one manifest.
  The same ID with changed range/reason/target fails
  `children_replay_request_conflict`; another ID while the target has active
  work fails `children_replay_in_progress`. An active request whose persisted
  target differs from runtime configuration fails `children_replay_target_mismatch`
  before sending; it is not implicitly retargeted.
- Crash before and after the atomic item/cycle assignment, including an
  ambiguous commit acknowledgment. Restart with the same settings, then with
  settings unset: resume the same manifest, assigned cycles, counters and due
  times. Neither admission nor startup grants another fresh budget.
- Complete one item, exhaust another and leave another temporarily leased.
  The request waits for the lease/cycle to settle; all-terminal mixed results
  become NeedsAttention, not Completed. Repeating that terminal RequestId
  sends nothing; corrected intentional replay requires a new RequestId.
  Race final-item completions or lose their notification before restart;
  coordinator reconciliation must still settle the request from SQL evidence.
- Invalid immutable work cannot be forced through replay. Configuration/
  Unexpected recovery requires recorded correction/new validated revision;
  capacity needs a fresh successful preflight. No network wait occurs inside
  the SQL transaction that rechecks lease/row version and assigns a cycle.
  Ineligible items settle as NeedsAttention without an assigned new cycle,
  preserving their previous outbox state rather than leaving the request hung.
- A new submission after manifest capture is not silently added to that
  request; normal publication still handles it. An empty manifest explicitly
  reports zero. Neither outcome certifies receiver delivery by itself.
- Publish one manifest item successfully before a simulated broker loss but
  before Santa receipt. Resuming the old request does not rearm that successful
  item. After it settles, a new explicit request covering the at-risk range
  republishes that fact with its original ID, as required by U3.

### U3 - Coordinated broker-recreation runbook and acceptance

This procedure applies to an isolated local test setup or an explicitly
operator-prepared live recovery, not an automatic production reset.

1. Record the current namespace/hub/group, active container and source replay
   intent/progress. Using the dashboard/process controls, stop all
   `children-webapi` publishers and every `santaclaus-webapi` receiver replica.
   Verify shutdown/in-flight completion. Keep SQL and Azurite/Blob evidence.
2. In the isolated test broker, recreate only the affected hub/group while
   retaining SQL and the old checkpoint container, including a checkpoint
   beyond the new broker positions. Never delete or recreate supplied Azure
   entities as an implicit live-test action.
3. Explicitly create a new empty dedicated container, for example
   `santaclaus-intake-` followed by a fresh GUID in 32 lowercase hex digits.
   Set SANTA_CHECKPOINT_CONTAINER_NAME identically on every receiver; in live
   mode supply the matching URI and permissions. Do not copy old checkpoints
   or remove the previous container.
4. Start only receivers first. Verify their configured container, running
   processor/ownership and intake readiness. Verify all partitions start
   without a checkpoint in the new store, regardless of high positions still
   present in the old one. Foundry availability is not this readiness gate.
5. Start Children only after that barrier. Resume any persisted active intent
   with its existing cycles until terminal, then use a new replay request
   triple covering all at-risk source facts. Include items marked Sent/Succeeded
   before recreation: the old broker acknowledgment does not prove receipt,
   and old successful items do not rearm on resume. Verify source cycles as in
   U2, and all newly selected valid original event IDs become observable in Santa.
   Already received letters remain one case/job; new checkpoints use only the
   new container. Preserve both poison observations when coordinates are reused.
6. Restart again with the same active container and replay intent: continue
   from its checkpoints/progress, without another fresh store or retry budget.
   Clear the three replay settings after completion; the new checkpoint name/
   URI remains configured. Failed items require new corrected operator intent.

Also test ordinary process restart and healthy-hub retention replay: neither
rotates the container. A confirmed unusable checkpoint requires the explicit
stop/fresh-store barrier, not silent fallback after a network/auth failure.
Use controlled transport fixtures for exact old/new position assertions and
the isolated emulator for the integrated recovery. Source Sent is not proof
of consumer receipt; assert receiver IDs/case counts separately.

Contract tests must validate the published schemas/examples and negative
mutations, not just constant values. Real-SQL tests must use SQL Server 2025,
never EF InMemory or SQLite to certify transactions/concurrency.

Test-only inference and authentication are injected by test assemblies,
not shipped as a product fallback or anonymous development mode.

## 4. Browser and reconnect validation

After building the EndToEndTests project, install its declared browser
dependency only if missing, then run its deterministic UI subset:

```powershell
pwsh -File 'C:\Sviluppo\xmasdev2026\tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\bin\Debug\net11.0\playwright.ps1' install chromium
dotnet test 'C:\Sviluppo\xmasdev2026\tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\Pirloverflow.SaaS.SantaClaus.EndToEndTests.csproj' --no-build --filter 'Category=DeterministicUi'
```

The test factories use Kestrel and test-only identities/inference overrides.
They must not add an impersonation header/endpoint to the product host.
Prove all of the following:

1. Change state while initial snapshot loading is paused: displayed version
   eventually equals the committed one.
2. Lose the last hint and send no later event: periodic reconciliation
   still finds the current version.
3. Reconnect under a new connection ID: groups rejoin and state reloads.
4. Deliver older hints/HTTP responses: displayed state does not regress.
5. Deny/expire authorization: no reserved details or successful subscriptions.
6. Two wishes in different stages remain distinguishable; no whole-letter
   success is inferred from one approved/delivered wish.

## 5. Start the real application composition

In a dedicated terminal, after configuring the prerequisites:

```powershell
Set-Location -LiteralPath 'C:\Sviluppo\xmasdev2026'
aspire start --apphost 'C:\Sviluppo\xmasdev2026\src\Pirloverflow.SaaS.AppHost\apphost.cs' --isolated --non-interactive
```

Expected resources: Children and Santa Web/WebApi, SQL Server 2025, ordered
successful migration commands, Event Hubs/group, checkpoint storage and Service
Bus topics/subscriptions. File-based project paths resolve relative to the
AppHost directory. No duplicate AppHost, unexpected Azure provisioning or
additional AI/Elfi/Renne service should appear.

Use the dashboard endpoints/discovery for Web/API addresses rather than
hard-coded localhost ports. Check liveness and intake readiness separately;
open the authenticated Santa Web app and verify its assigned role.
For automated lifecycle checks reuse the baseline CLI helper's
`start --apphost ... --isolated --non-interactive` and matching `describe/stop`;
stop only that isolated application after validation.

## 6. End-to-end synthetic journey and fault diagnosis

1. In Children Web submit an original synthetic letter and at least two
   declared entries. Record the returned letter/wish IDs. The receipt means
   durable submission, not Santa approval.
2. Follow that letter's receive, SQL and evaluation activity using those IDs.
   The intake listener starts without visiting Santa Web.
3. Inspect the live evaluator result/provenance. Uncalibrated confidence
   stays null; uncertain wishes go through PirlOverflow review.
4. Sign in as Santa. Approve one wish and defer the other, recording reasons.
   Confirm the informational assessment event cannot start work and only
   the approved wish has a fulfillment authorization.
5. Use the explicit test publisher in contract/integration tests to provide
   external Elfi/Renne facts. Label them as synthetic external actors, not
   implemented departments. The
   [example chain](contracts/integration-events.examples.json) shows the
   dependencies; replace IDs consistently for the current case.
6. Intentionally suspend a test recipient or inference dependency, not an
   unrelated shared service. Observe retained pending work, cause, attempts
   and recovery. No technical failure rejects/cancels the wish.
7. Resume that dependency. Verify one logical authorization/work request,
   distinct package-ready/loading/shipping facts, and Delivered only after
   valid Delivery Elf confirmation.
8. Explain what happened, where the injected fault originated, why the
   process waited and how it recovered, using dashboard/log/trace information
   without inspecting source.

The deferred wish remains distinct throughout. Claims about a complete
warehouse/shipping implementation or live model accuracy are not inferred
from synthetic publishers or controlled evaluation fixtures.

## 7. Opt-in live integration acceptance

The focused durable-intake SQL tests can be run independently against SQL
Server 2025. They create and drop a uniquely named disposable database, so the
connection must have permission to create/drop databases; do not point this at
a shared or production server. The test database schema is created from the
current EF model; this does not certify generated/deployed migrations.

```powershell
$env:SANTACLAUS_INTAKE_TEST_SQL_CONNECTION_STRING = "Server=localhost,1433;User ID=sa;Password=<local-test-password>;Encrypt=False;TrustServerCertificate=True"
dotnet test 'C:\Sviluppo\xmasdev2026\tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Pirloverflow.SaaS.SantaClaus.IntegrationTests.csproj' --filter 'FullyQualifiedName~IntakeRecoveryTests'
Remove-Item Env:SANTACLAUS_INTAKE_TEST_SQL_CONNECTION_STRING
```

Without that variable the intake SQL cases are reported as skipped. These
tests exercise real SQL persistence, rollback, duplicate/conflict, cancellation
and quarantine evidence semantics. The suite also contains opt-in injected
transient SQL/quarantine-write retries, callback-ordering and redelivery cases,
replay-manifest/cycle cases, and fresh-checkpoint-container coverage. These
cases have not run without the required settings; injected failures do not
prove recovery from a physical SQL outage, and the orderly restart case does
not force a process crash between commit and checkpoint.

The transport restart case additionally requires a fresh, isolated local Event
Hubs hub with its dedicated consumer group, an existing partition ID, and an
Azurite connection string. Use a new empty hub for each run: the recovery tests
share one unique checkpoint container within a test run, while a later run's
fresh container would otherwise replay old hub events. The fixture deletes only
its unique test checkpoint container; it does not create, clear, or delete a
hub, and must not be pointed at a production hub or shared consumer group.

```powershell
$env:SANTACLAUS_INTAKE_TEST_SQL_CONNECTION_STRING = "Server=localhost,1433;User ID=sa;Password=<local-test-password>;Encrypt=False;TrustServerCertificate=True"
$env:SANTACLAUS_INTAKE_TEST_EVENTHUBS_CONNECTION_STRING = "<isolated-hub-connection-string>"
$env:SANTACLAUS_INTAKE_TEST_STORAGE_CONNECTION_STRING = "<local-azurite-connection-string>"
$env:SANTACLAUS_INTAKE_TEST_EVENTHUB_NAME = "children-letters-test"
$env:SANTACLAUS_INTAKE_TEST_CONSUMER_GROUP = "santaclaus-intake-test"
$env:SANTACLAUS_INTAKE_TEST_PARTITION_ID = "0"
dotnet test 'C:\Sviluppo\xmasdev2026\tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Pirloverflow.SaaS.SantaClaus.IntegrationTests.csproj' --filter 'FullyQualifiedName~Event_hub_replay_after_checkpointed_restart'
Remove-Item Env:SANTACLAUS_INTAKE_TEST_SQL_CONNECTION_STRING, Env:SANTACLAUS_INTAKE_TEST_EVENTHUBS_CONNECTION_STRING, Env:SANTACLAUS_INTAKE_TEST_STORAGE_CONNECTION_STRING, Env:SANTACLAUS_INTAKE_TEST_EVENTHUB_NAME, Env:SANTACLAUS_INTAKE_TEST_CONSUMER_GROUP, Env:SANTACLAUS_INTAKE_TEST_PARTITION_ID
```

The transport cases cover receive, checkpointed process restart, and durable
quarantine on the supplied transport. The fresh-container case does not
recreate the broker, and the restart case does not force an in-flight
commit/checkpoint crash. Physical SQL outage and ambiguous-commit recovery,
full U2 semantics, and broker-recreation acceptance remain unverified.

```powershell
dotnet test 'C:\Sviluppo\xmasdev2026\tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Pirloverflow.SaaS.SantaClaus.IntegrationTests.csproj' --no-build --filter 'Category=LiveIntegration'
dotnet test 'C:\Sviluppo\xmasdev2026\tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\Pirloverflow.SaaS.SantaClaus.EndToEndTests.csproj' --no-build --filter 'Category=LiveIntegration'
```

Explicitly selected live tests fail with a clear missing-configuration error
when credentials/resources are unavailable; they must not report a green
simulation. Use isolated synthetic entities and clean up only those entities.

Required checks:

- Real Event Hubs plus Blob Storage: consumer restart, ownership transfer/
  multiple processors, checkpoint replay and declared role scopes.
- Entra Web -> WebApi/hub delegated authority and token expiry.
- Real Foundry model/deployment, typed output, timeout/cancellation and absence
  of sensitive message capture; calibration is a separate measured activity.
- Real Service Bus acknowledgment/redelivery and the downstream idempotency
  contract; source replay uses original fact IDs.
- After emulator reset or retention incident, follow the U2/U3 procedures
  above; use supplied live resources without implicit recreation/provisioning,
  and distinguish source send evidence from receiver receipt.

No latency/throughput SLA, unlimited retention, exactly-once network delivery,
or real-child operational readiness is certified by these tests.

## 8. Measured acceptance gate

Record case counts and failures, not just a successful happy-path screenshot.
These are synthetic acceptance measures, not production SLAs:

| Criterion | Passing observation |
|-----------|---------------------|
| SC-001 | 100% of valid receive/replay/restart cases retain exactly one case and the unchanged original. |
| SC-002 | 100% of confidence/quantity boundary cases take the required route, with zero invented scores or AI approvals. |
| SC-003 | Exercise all five Santa outcomes on distinct wishes; unauthorized/concurrent/late-result cases produce zero undue authorizations. |
| SC-004 | Every valid approval yields one recognizable logical request despite send failure/replay; assessment-only notices yield zero fulfillment requests. |
| SC-005 | All latest states are consultable after opening/recovery, including lost-last-hint cases; zero false whole-letter approvals/deliveries. |
| SC-006 | A participant reconstructs one complete synthetic journey and one injected failure/recovery from the UI/dashboard without reading code. |
| SC-007 | Unauthorized access exposes zero reserved details/hints; diagnostic inspection finds zero full letter texts, emails or secrets. |

### Local validation record - 2026-11-17

- `dotnet test Pirloverflow.SaaS.slnx --no-restore` completed successfully:
  SantaClaus unit tests 15/15, Children unit tests 15/15, SantaClaus contract
  tests 7/7, Children integration tests 3/3, and SantaClaus end-to-end tests
  1/1. A subsequent focused run built the updated SantaClaus integration-test
  project and reported all 16 opt-in tests skipped because their SQL/transport
  settings were not supplied. The Children end-to-end project reported no
  discoverable tests.
- The isolated Aspire run reached SQL Server 2025 and local emulator readiness;
  the central `ChildrenRegisteredLettersV2` and `SantaClausIntake` migrations
  applied, and the Children WebApi reported Healthy. The SantaClaus WebApi
  exited before listening because `SANTA_TENANT_ID` was not configured as a
  valid tenant GUID. No identity was fabricated to bypass this requirement.
- The isolated AppHost was stopped after this check. Consequently automatic
  SantaClaus intake, the T017 SQL/transport recovery scenarios, U2/U3 replay
  acceptance, and the T032 MVP gate remain unverified. These results do not
  satisfy the synthetic journey or SC-001--SC-007 acceptance criteria.
