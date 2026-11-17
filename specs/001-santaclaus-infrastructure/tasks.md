---
description: "Executable implementation tasks for SantaClaus letter operations"
---

# Tasks: SantaClaus - Ricezione e gestione delle letterine

**Input**: [spec.md](spec.md), [plan.md](plan.md),
[research.md](research.md), [data-model.md](data-model.md),
[contracts](contracts/), [quickstart.md](quickstart.md).

**Scope**: Complete SantaClaus; necessary Children registration/publication
changes; Elfi/Renne integrations only. This file schedules implementation:
no application code is implemented by task generation.

**Tests**: Included for the explicit Independent Test/acceptance scenarios,
SC-001--SC-007 and planned automated validation. Write the focused tests first,
make their harness compile, demonstrate the missing behavior, then implement
it. Do not satisfy a test with a production simulation or placeholder success.

**Baseline**: Selective file port from Children commit
`28cc8fca426b652d97d7dbcf23d0a6dda4af8c66`; no branch-history merge.
The current branch has no application source/solution. In that commit the
Children Domain and central migrations projects are scaffolding, not an
already implemented aggregate/migration chain.

## Format: `[ID] [P?] [Story] Description`

- Every checkbox is an implementation/verification task with a stable ID.
- Paths in task descriptions are relative to the repository root and use
  Windows separators. These include files that implementation must create.
- EF-generated timestamped filenames are not guessed: migration tasks give
  their exact destination and logical migration name.
- `[P]` means eligible for a parallel batch **after its stated prerequisites
  are complete**, never permission to bypass them. Batches below use distinct
  files; shared DI, project manifests, DbContexts and migration snapshots
  are integrated serially.
- `[US1]`--`[US6]` map to the six specification stories.
- Quoted model constraints are normative excerpts from the data model.
  Do not introduce unstated field-length/business-volume limits.
- Use existing baseline patterns, package managers and EF migration tooling.
  No new runtime, database, event store, warehouse or shipping engine.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Establish the approved source baseline and build graph without
overwriting existing specifications/customizations.

- [X] T001 Verify `.specify\memory\constitution.md` version 1.0.0 and align subordinate `.specify\memory\architecture\xmasdev2026-module-structure.md` and `.specify\memory\database\xmasdev2026-database.md` with its approved Children/SantaClaus rules and research R01: SQL Server 2025/EF, `dbo`, central migrations, isolated ownership and Event Hubs ingress; retain history, do not invent ratification, reopen constitutional policy or apply foreign custody/module requirements.
- [X] T002 Selectively port `global.json`, `Pirloverflow.SaaS.slnx`, `src\Directory.Build.props`, `src\Directory.Packages.props`, the six `src\Children\Pirloverflow.SaaS.Children.*` projects, `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV1.cs`, ServiceDefaults, AppHost runtime/configuration files, the migrations project and applicable `tests\Children`/test build settings from the pinned commit; do not merge history or copy its governance/customization trees over current files.
- [X] T003 Scaffold the six planned `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.*` projects and `src\Contracts\Pirloverflow.SaaS.SantaClaus.IntegrationEvents\Pirloverflow.SaaS.SantaClaus.IntegrationEvents.csproj` with `--no-restore`; add them to `Pirloverflow.SaaS.slnx` and enforce the plan's reference matrix, including Contracts/base-.NET-only and no cross-module implementation references.
- [X] T004 Create the UnitTests, IntegrationTests, ContractTests and EndToEndTests projects under `tests\SantaClaus`, registering their concrete `.csproj` files in `Pirloverflow.SaaS.slnx`; preserve `tests\Directory.Build.props`, `tests\Directory.Packages.props` and xUnit/VSTest conventions, and reuse the technical helpers in `tests\Children\Shared\AspireCli.cs`/`AspireFixture.cs` through test-only linked sources where applicable.
- [X] T005 Pin the complete research R09 dependency matrix in `src\Directory.Packages.props`, `tests\Directory.Packages.props`, `global.json` and `src\Pirloverflow.SaaS.AppHost\apphost.cs`; generate `.config\dotnet-tools.json` for dotnet-ef 11.0.0, configure reproducible package locks, and verify SDK 11.0.100/Aspire CLI 13.6.5 instead of certifying the inspected CLI 13.5.3.

**Checkpoint**: Required source files and test projects exist, the versioned
Children v1 contract is unchanged, and the graph matches the plan. Restore/
combined compilation is verified at T015, not assumed from published packages.

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Shared configuration, interfaces, security, persistence wiring,
composition and deterministic test infrastructure.

**Gate**: Complete T015 before implementing any story. No production fake
identity/inference, anonymous Santa fallback or misleading intake readiness.

- [X] T006 [P] Implement validated Infrastructure options in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Configuration\SantaClausOptions.cs` and matching Children configuration, binding the quickstart environment inputs/`SqlServer`; apply all three prefixes/defaults and positive-integer/delay/deadline/ConfigurationRevision checks from plan's Durable-work retry policy; require ReplayRequestId GUID/UTC ReplayFromUtc/nonblank ReplayReason together, validate CheckpointContainerName/default and matching live URI, distinguish explicit local transports from supplied Azure resources, configure season/TimeProvider and reject enabled `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT`; leave Web auth options to T009 and shared DI edits to T015.
- [X] T007 [P] Define base-.NET-only versioned payload records in `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV2.cs` and `src\Contracts\Pirloverflow.SaaS.SantaClaus.IntegrationEvents\IntegrationEventsV1.cs` for all five schema variants; add the neutral serializer port in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Abstractions\IIntegrationEventSerializer.cs` and Infrastructure structured-CloudEvent implementation, preserving GUIDs, canonical sources, UTC/W3C metadata and exact wire names without referencing Azure SDKs from contracts.
- [X] T008 [P] Implement single-tenant delegated JWT policies in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Security\SantaAuthorization.cs`: validate issuer/tenant/audience/expiry and `access_as_user`; read accepts any `Santa.Read`, `Santa.Review`, `Santa.Decide`, `Santa.Support`, while each mutation requires its explicit role and actor claims never come from request JSON.
- [X] T009 [P] Configure OIDC authorization-code/certificate credentials, secure cookies, antiforgery and per-user delegated token acquisition in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Security\SantaWebAuthentication.cs` and `DelegatedApiTokenProvider.cs`; keep tokens server-side/scoped to the user circuit, with no shared token, fake header or local-account fallback.
- [X] T010 [P] Configure `SantaClausDbContext.cs`, `InfrastructureHelper.cs` and per-context design factories in the respective `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure`/`src\Children\Pirloverflow.SaaS.Children.Infrastructure` projects: `dbo`, EF SQL Server, `SqlServer`, assembly-discovered configurations, runtime central `MigrationsAssembly`, and separate `dbo.ChildrenEfMigrationsHistory`/`dbo.SantaClausEfMigrationsHistory`; Infrastructure must not reference Migrations back.
- [X] T011 Generate the ported v1 Children model's `ChildrenV1Baseline` EF migration under `src\Pirloverflow.SaaS.Migrations\Children` before changing its registration model; reference both Infrastructure projects from `src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj`, keep that project a library, and prove context-explicit design-factory CLI commands work without adding a migration runtime host or inverse references.
- [X] T012 Compose `src\Pirloverflow.SaaS.AppHost\apphost.cs` with path-based `AddCSharpApp`, the four named Web/WebApi hosts, explicitly pinned SQL Server 2025, ordered migration commands, Event Hubs 2.2.0/Azurite 3.35.0, hub/group/selected checkpoint container and all messaging topic/subscription filters; map quickstart's replay-request triple and active container name/URI into the owning hosts, without a new Children-to-Santa readiness dependency; APIs wait for their migrations, Web gets only API discovery, and the sole experimental diagnostic suppression stays narrow.
- [X] T013 [P] Add RFC 9457 safe errors and diagnostic allowlisting in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Errors\ProblemResponses.cs` and `src\Pirloverflow.SaaS.ServiceDefaults\SafeDiagnostics.cs`, reusing baseline helpers; expose stable codes/correlation without raw exception bodies, letter/email/prompt/output/secrets, and propagate the same rules to Children errors without changing unrelated behavior.
- [X] T014 Build isolated real-SQL/emulator fixtures and Kestrel test factories in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Fixtures\SantaClausFixture.cs` and `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\Fixtures\SantaWebFactory.cs`; reuse ported CLI lifecycle helpers, inject identities/inference only from test assemblies, label `DeterministicUi`/`LiveIntegration`, and fail explicitly when selected live prerequisites are missing.
- [X] T015 Wire foundational registrations/public test assembly markers in the Santa Web/WebApi `Program.cs` files, add graph/persistence-boundary checks in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\ArchitectureTests.cs`, and restore/build `Pirloverflow.SaaS.slnx`; verify no Domain EF/Azure/auth dependencies, implementation cross-references, migration cycle, second application store or installed-CLI mismatch is hidden.

**Checkpoint**: Combined stack compiles, foundational architecture checks pass,
local resources/migration ordering are reproducible, and test substitutions
cannot be selected through product configuration.

## Phase 3: User Story 1 - Ricevere le letterine senza perderle (Priority: P1) - MVP

**Goal**: Children registers and publishes stable v2 submissions; Santa starts
intake automatically and durably preserves one case/work item before checkpoint.

**Independent Test**: Without visiting Santa Web, submit a synthetic letter,
replay its event with the same and a new event ID, interrupt before/after commit,
block SQL, then resume. Exactly one unchanged case and logical evaluation job
must remain; poison/conflicting/legacy events are durably reported.

### Tests for User Story 1

- [X] T016 [P] [US1] Add v2 wire/registration and v1-compatibility tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\ChildrenSubmissionContractTests.cs`, validating schemas/examples, duplicate critical JSON keys, cross-field references, changed payloads, immutable v1 types and retained invalid raw quantities; reuse a schema validator or centrally pin a test-only Draft 2020-12 validator rather than hand-writing partial validation.
- [ ] T017 [P] [US1] Add real-SQL/transport recovery tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\IntakeRecoveryTests.cs` for commit/checkpoint crash windows, republished semantic duplicates, conflicting originals, SQL/quarantine-write outage, cancellation and a blocked earlier event followed by a valid one; retain two different poison payloads and a third identical redelivery at reused broker coordinates, reusing one QuarantineId only on same-callback SQL retries; implement quickstart U2 cases for concurrent request identity/conflict, frozen manifest, Sent/exhausted-work admission, remediation guards, ambiguous commit, restart with/without settings and terminal-intent no-rearm; implement U3 fixtures retaining old high-position checkpoints and SQL across lower-position broker recreation, coordinated fresh-container startup and ordinary restart reuse; verify no skipped watermark, renewed budget, lost case or duplicate job.

### Implementation for User Story 1

- [X] T018 [P] [US1] Create source-owned registration in `src\Children\Pirloverflow.SaaS.Children.Domain\Letter.cs`/`RegisteredWish.cs` and new `src\Children\Pirloverflow.SaaS.Children.Contracts\SubmitLetterV2Request.cs`/`SubmissionReceiptV2.cs`: assign letter/recipient/wish GUIDs once, preserve original text, require one or more declared entries, and preserve the model rule "`null` quantity means omitted; empty/invalid explicit text is retained for review."
- [X] T019 [P] [US1] Implement the Muflone receive aggregate/value objects in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Domain\LetterCase.cs`/`RegisteredWish.cs`, with state restoration that raises no new events; preserve "`LetterId`, `WishId` and `ChildReference` are source-assigned GUID value objects" and "not an inferred global child identity", immutable originals and distinct wish axes rather than one whole-letter outcome.
- [X] T020 [US1] Extend `ChildrenLetters`, `ChildrenRegisteredWishes`, `ChildrenSubmissionRequests` and `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\LetterConfiguration.cs` plus `RegisteredWishConfiguration.cs`: "add nullable `ChildReference`, `SeasonYear`, `RegistrationVersion` for legacy rows", "Version-2 rows require source reference and season", "`WishId` PK; `LetterId` FK; `Ordinal`; `OriginalText`; nullable `OriginalQuantityText`", "Unique `(LetterId, Ordinal)`" and "Equal texts do not imply equal wishes"; extend source outbox retry fields and add `Persistence\ChildrenReplayRecords.cs`, `Configurations\ReplayRequestConfiguration.cs`/`ReplayItemConfiguration.cs` for owned `ChildrenReplayRequests`/`ChildrenReplayItems`: RequestId GUID PK, immutable request hash/target/range/reason/manifest, `(RequestId, EventId)` PK and owned FKs, nullable AssignedRetryCycle, explicit states/RowVersion and target-active/item-progress indexes; preserve existing originals/events/attempts and every model invariant.
- [X] T021 [US1] Map `SantaClausLetters`/`SantaClausWishes` in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Configurations\LetterCaseConfiguration.cs`/`WishConfiguration.cs`: "`LetterId` PK; `ChildReference`; `SeasonYear`", "`ChildName`, `ChildEmail`, `OriginalText` (`nvarchar(max)`)", "`SubmittedAtUtc`, `ReceivedAtUtc` (`datetimeoffset`)", source/request/hash/revision fields, "`AggregateVersion` (`int`)", "`CaseVersion` (`bigint`)" and "`RowVersion` (`rowversion`): EF optimistic concurrency token, never a clock or global ordering guarantee"; preserve "`IntakeState`: `Registered` or `RegistrationProblem`", "`EvaluationState`: `Pending`, `Running`, `RetryScheduled`, `Completed`, `NeedsAttention`", "`WishId` PK; `LetterId` owned FK; source `Ordinal`, original text/quantity", "Nullable `ActiveDecisionId`, `AcceptedEvaluationId`, interpreted gift and normalized quantity", owned FK/ordinal uniqueness and a view revision "incremented in every transaction changing any state displayed for a case."
- [X] T022 [US1] Add `SantaClausInbox`, `SantaClausQuarantine`, `SantaClausEvaluationJobs` records/mappings in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\IntakeRecords.cs` and `Configurations\IntakeRecordsConfiguration.cs`: Inbox "`Source` (known contract source, nvarchar(200)), `EventId` GUID unique pair", quarantine "`QuarantineId` GUID PK generated once per callback/delivery" with original bytes/metadata/status/resolution history and non-unique coordinate/hash indexes, and jobs "`JobId` PK; `LetterId` FK; `InputRevision`; unique `(LetterId, InputRevision)`", "`AttemptNumber`, `NextAttemptAtUtc`, `LeaseToken`, `LeaseUntilUtc`, `LastSafeErrorCode`, `RowVersion`"; include all Owned durable-work retry fields, nullable-before-first-claim policy/timing and eligibility indexes, with no broker-coordinate/event-ID/hash uniqueness in quarantine.
- [X] T023 [US1] Implement `SantaClausHistory`, `SantaClausOutbox`, `SantaClausDeliveryAttempts` storage and atomic case-version updates in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\HistoryOutboxRecords.cs` and `Configurations\HistoryOutboxConfiguration.cs`: "Stable `EventId` PK", LetterId/optional wish/business causation/type/trace/created time/committed version and immutable body, destination "(`ServiceBus` or `UiHint`)", dispatch state "`Pending`, `Leased`, `Sent`, `NeedsAttention`", lease/due/error and "Append-only attempt ID, event ID, start/end, outcome and safe failure code"; add all Owned durable-work retry fields and per-attempt cycle/policy/failure evidence, and preserve "Marking a UI hint dispatched does **not** create another hint or increment the displayed version" for failure bookkeeping too.
- [X] T024 [P] [US1] Implement `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterV2Handler.cs` using the existing submission-store/serializer seams and `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\EventHubsCapacityProbe.cs`: enforce "Same key + same body returns the original receipt; different body is a conflict", recognize that retry before preflight, then check actual encoded SDK batch capacity for new acceptance and atomically save receipt/registration/wishes/event/outbox; return explicit 413/503 on capacity/unavailability and never send inside SQL.
- [X] T025 [US1] Map public `POST /api/children/v2/letters` in `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersV2Endpoints.cs` and wire the ported `src\Children\Pirloverflow.SaaS.Children.Web\Components\Pages\Home.razor` to that live endpoint with original text plus structured entries; retain draft/idempotency key across retryable failures, show 409/413/503 explicitly, and leave v1 contracts/history unchanged.
- [X] T026 [US1] Implement source publishing in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\ChildrenEventHubsDispatcher.cs` and source-owned replay in `Messaging\ChildrenReplayCoordinator.cs` using plan's complete U2 protocol: preserve source/id/time/body, partition by LetterId, recheck capacity outside SQL, enforce eight-claim/900-second cycles with SDK retries disabled and append lifetime evidence; persist/match the explicit request triple and frozen v2 manifest, serialize active intents, wait/reconcile leases, atomically assign one new eligible cycle per item even for Sent/exhausted facts, and atomically settle dispatch/item progress; resume persisted requests without settings, never renew on ambiguous commit/restart or terminal-ID reuse, surface conflict/remediation/failure outcomes, and never query Santa tables.
- [X] T027 [P] [US1] Implement strict receive parsing/mapping in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\ChildrenCloudEventReader.cs`: validate envelope/source/type/trace/registration/contiguous unique ordinals and canonical hashes; legacy v1, unknown identities or incompatible content go to durable quarantine, never text splitting, email identity or fabricated historical upcast.
- [X] T028 [US1] Implement transactional receipt and repository/save guards in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Intake\ReceiveLetterHandler.cs` and `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\LetterCaseStore.cs`: deduplicate `(source,id)` and LetterId/hash, atomically insert case/wishes/inbox/history/job/UI hint, increment parent case version on visible changes, and reject original/history mutation without querying Children.
- [X] T029 [US1] Implement hosted `EventProcessorClient` lifecycle in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\ChildrenLetterReceiver.cs`: Earliest without checkpoint, shared `santaclaus-intake` and selected validated dedicated container, same store for every replica and observable active-container/processor state; implement plan's U3 operator-selected fresh-store startup without automatic offset reset/container rotation or live resource provisioning; preserve sequential callbacks/contiguous watermark, one QuarantineId per poison delivery reused only for that callback's SQL retries/ambiguous commit, and immutable-evidence comparison; retry transient SQL/quarantine failure with capped backoff/jitter until commit/cancel without a durable-job budget, checkpoint after 100 handled events or 5 seconds active processing, and never pass unfinished work.
- [X] T030 [US1] Generate `ChildrenRegisteredLettersV2` under `src\Pirloverflow.SaaS.Migrations\Children` and `SantaClausIntake` under `src\Pirloverflow.SaaS.Migrations\SantaClaus`, including Children replay request/manifest ownership, active-target/unique-item constraints, retry fields and all current keys/eligibility/history/paging indexes/EF save guards; prove v1 rows remain representable without generated historical identities, and use neither `EnsureCreated`, hand-applied SQL nor module-local migration folders.
- [X] T031 [US1] Register actual submission/dispatcher/intake/SQL services in both modules' `InfrastructureHelper.cs` and WebApi `Program.cs` files, use AppHost's exact resource references from `src\Pirloverflow.SaaS.AppHost\apphost.cs`, and surface unexpected processor failures to host supervision/intake state rather than relying on SDK handler redelivery or swallowed exceptions.
- [ ] T032 [US1] Run T016/T017 and affected ported Children persistence tests against SQL Server 2025/local transports, including v1-to-v2 migration upgrade, semantic replay and blocked-callback recovery; verify automatic intake without a Santa receive endpoint and record the MVP verification outcome in `specs\001-santaclaus-infrastructure\quickstart.md`.

**Checkpoint / MVP**: Reliable source registration and durable receipt are
demonstrable. Evaluation is queued, not faked; no approval/warehouse activity
or completed monitoring experience is claimed yet.

## Phase 4: User Story 2 - Ottenere valutazioni distinguendole dalle decisioni (Priority: P1)

**Goal**: Recoverable remote inference produces traceable per-wish proposals,
not authority, with exact routing/quantity boundaries and fenced late results.

**Independent Test**: Seed received registrations through owned test fixtures,
inject controlled evaluator results, and exercise 89/90/null confidence,
omitted/1/10/11/invalid quantities, refusals/timeouts and lease expiry. No result
may approve a wish or overwrite newer human input.

### Tests for User Story 2

- [ ] T033 [P] [US2] Add exact routing/quantity and reference-validation tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.UnitTests\EvaluationRoutingTests.cs` for 89%, 90%, null/untrusted confidence, verified completeness, missing/duplicate/invented wish IDs, omitted/zero/negative/fractional/ambiguous/11 quantities and instruction-like output; expect review or explicit failure, never invented confidence or approval.
- [ ] T034 [P] [US2] Add real-SQL lease/late-output tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\EvaluationLeaseTests.cs`: competing claims, renewal, timeout, crash/retry, superseded revision and a newer review/decision; use controllable TimeProvider to prove default five-claim exhaustion, 2/4/8/16-second due times, exact 900-second deadline, longer Retry-After, immediate escalation classes and restart-preserved budgets, including crash before external call and old-cycle completion fencing; repeated inference must not yield repeated accepted effects.

### Implementation for User Story 2

- [ ] T035 [US2] Define neutral evaluator inputs/results/provenance in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Abstractions\ILetterEvaluator.cs`/`EvaluationResult.cs` and Domain interpretation values; require one proposal per registered wish, model/deployment/instruction/schema/attempt/revision identity and explicit refusal/invalid/failure, with no persistence/publish/approval tools.
- [ ] T036 [US2] Add `SantaClausEvaluations`/`SantaClausWishProposals` records/mappings in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\EvaluationRecords.cs` and `Configurations\EvaluationConfiguration.cs`: "Evaluation PK `EvaluationId`; `JobId`, attempt number, input revision, start/end time, model ID/version, deployment, instruction/schema versions", outcome "`Accepted`, `Invalid`, `Refused`, `Failed`, `Superseded`", protected original response evidence, "Proposal key `(EvaluationId, WishId)`; interpreted gift description and optional catalog reference, proposed quantity, ambiguity/completeness flags, reasons and nullable independently calibrated confidence", "Nullable `CalibrationId` identifies the calibration supporting a score", and "Confidence range is 0--100; no calibration means no authoritative score."
- [ ] T037 [P] [US2] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Evaluation\FoundryLetterEvaluator.cs` with `AzureOpenAIClient`/`GetChatClient`/`AsAIAgent` and typed `RunAsync<T>`, Azure OpenAI resource endpoint, initial `gpt-5.4-mini`/`2026-03-17` provenance and linked attempt/cycle cancellation (60-second default maximum); disable SDK/model retries and sensitive capture, classify failures by the plan without provider simulation or retrying invalid/refused output as success.
- [ ] T038 [P] [US2] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Domain\EvaluationRoutingPolicy.cs`: configurable initial 90% calibrated threshold plus completeness/identification/no flags, explicit verified rules when confidence is null, and "Quantities are positive integers when validated; omitted defaults to one"; explicit invalid/over-ten quantities require review without repair/rejection, preserving the separate review/decision axes.
- [ ] T039 [US2] Implement fenced acceptance in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Evaluation\CompleteEvaluationHandler.cs`: validate references and current lease/input revision, preserve superseded evidence without replacing newer human outcomes, and atomically save accepted proposals/history/state plus one informational `SantaLetterEvaluatedV1` outbox fact/UI hint; invalid attempts never emit success.
- [ ] T040 [US2] Implement SQL lease storage/worker in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Evaluation\EvaluationWorker.cs`: jobs have "`Status`: `Pending`, `Leased`, `RetryScheduled`, `Succeeded`, `NeedsAttention`, `Superseded`", 120-second leases renewed every 30 seconds and concurrency one; persist all retry metadata and implement the plan's five-claim/900-second default, deterministic backoff, failure classes, charged crash/lease recovery, bounded cancellation and atomic NeedsAttention with null due time; inference stays outside receive callbacks/SQL transactions, late old-cycle output is fenced and technical exhaustion never becomes rejection.
- [ ] T041 [US2] Generate `SantaClausEvaluations` and update only the Santa snapshot under `src\Pirloverflow.SaaS.Migrations\SantaClaus`; index work eligibility by "`(Status, NextAttemptAtUtc, LeaseUntilUtc)`", enforce result/proposal uniqueness, and verify append-only accepted evidence against SQL Server 2025.
- [ ] T042 [US2] Register the real adapter/worker in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\InfrastructureHelper.cs`, run T033/T034, and add opt-in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\FoundryEvaluationLiveTests.cs` for actual configured deployment/structured output/timeout/content safety; selected live tests fail clearly on missing configuration rather than returning test results.

**Checkpoint**: Accepted interpretations are traceable/recoverable, uncertain
ones are reviewable, and neither the model nor technical retries can approve.

## Phase 5: User Story 3 - Decidere sui singoli desideri (Priority: P1)

**Goal**: Authorized reviewers recommend; Santa clarifies/decides per wish
through versioned, idempotent commands with visible originals/history.

**Independent Test**: Seed a case with distinct wishes/proposals, open its
review URL, exercise all five outcomes and concurrent operators, and verify
role denial, old successful retries, cutoff/late exceptions and commitment
guards without requiring Elfi/Renne or a running inference call.

### Tests for User Story 3

- [ ] T043 [P] [US3] Add infrastructure-free rules tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.UnitTests\SantaDecisionTests.cs` for five recommendations/five decisions, alternatives, clarified input, incomplete/foreign references, quantity exceptions, UTC cutoff boundary/race and post-preparation change rejection; seed owned domain facts, never add a public event-injection endpoint.
- [ ] T044 [P] [US3] Add authenticated command/SQL tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\DecisionCommandTests.cs` for reviewer denial, forged actor fields, 409 key conflict, 412 stale new intent, 428 missing If-Match, identical committed retry returning its original result, atomic approval/outbox/history and concurrent decisions.

### Implementation for User Story 3

- [ ] T045 [US3] Define review/clarification/decision commands and initial detail DTOs in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Contracts\WishCommands.cs`/`LetterDetails.cs`, matching HTTP schemas/ETags exactly; application results remain neutral so `SantaClaus.Application` does not reference Contracts, and actor/time/authority cannot be supplied in JSON.
- [ ] T046 [US3] Add `SantaClausReviews`, `SantaClausDecisions`, `SantaClausCommandReceipts` records/mappings in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\DecisionRecords.cs` and `Configurations\DecisionConfiguration.cs`: "Reviews are append-only: review ID, wish/letter IDs, kind, actor claim reference, reason, proposed interpretation/alternative, timestamp, input revision and optional superseded review"; "Decisions are append-only: decision ID, wish/letter IDs, one of the five Santa outcomes, approved gift/quantity when applicable, actor, reason, approval time, decision revision and explicit late/quantity exception reasons"; preserve "Command receipt key `(ActorObjectId, CommandId)`; operation/target/body hash", "committed response status/body, letter/wish and timestamp", and "History records the immutable occurrence, affected wish, prior/new outcomes, authority, reason, causation/event references and committed case version."
- [ ] T047 [US3] Implement review, Santa clarification and five decision methods in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Domain\LetterCase.Decisions.cs`: preserve "`ReviewState`: `PendingEvaluation`, `NeedsReview`, `ReadyForSanta`, `ClarificationPending`" and "`DecisionState`: `Pending`, `Approved`, `ApprovedAlternative`, `Rejected`, `ClarificationRequested`, `Deferred`, `NotFulfilledCutoff`"; only Santa changes authoritative clarified input, and no new decision implicitly replaces an active approval/committed gift.
- [ ] T048 [US3] Implement the shared transactional command path in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Decisions\WishCommandHandler.cs` and its receipt store: current authority first, then matching successful idempotency before old If-Match, then optimistic version/domain guards; atomically append outcome/history/receipt/UI hint and exactly one typed authorization for a valid explicit approval, preserving originals and fencing older evaluation revisions.
- [ ] T049 [US3] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Decisions\CutoffWorker.cs` using configured season/UTC `TimeProvider`, December 20 18:00 and the same parent-case concurrency guard; pending/deferred/clarification becomes `NotFulfilledCutoff` with recorded policy authority and no authorization, while late approval needs Santa's explicit reason and new history.
- [ ] T050 [US3] Implement neutral detail reads in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Queries\GetLetterCase.cs` and `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Queries\LetterCaseQuery.cs`: "A detail/snapshot read uses one short serializable transaction; no inference, broker or human wait occurs inside it"; return original/proposals/recommendations/decisions/history and the same committed CaseVersion without reading Children.
- [ ] T051 [US3] Map authenticated GET detail and POST reviews/clarifications/decisions in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Endpoints\LetterCaseEndpoints.cs`/`WishCommandEndpoints.cs`, enforcing the exact HTTP role/scope/header/Problem contracts and neutral-result mapping; no HTTP path receives Children letters, invokes arbitrary events or accepts AI approval.
- [ ] T052 [US3] Build `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Components\Pages\LetterReview.razor` and `Clients\SantaCasesClient.cs` for original/proposal/recommendation comparison, five reviewer routes, Santa clarification/five outcomes and explicit alternative/exception reasons; use delegated tokens/antiforgery, encode untrusted text, retain intent keys, and display reload/conflict errors without implicit resubmission.
- [ ] T053 [US3] Generate `SantaClausDecisions` under `src\Pirloverflow.SaaS.Migrations\SantaClaus`, enforce append-only review/decision/history and receipt uniqueness, register command/query/cutoff services, and keep `AggregateVersion`, `CaseVersion` and SQL rowversion separate across all writers.
- [ ] T054 [US3] Add/run `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\SantaDecisionUiTests.cs` with Kestrel/test-only identities plus T043/T044: all five outcomes on distinct wishes, one approved/one deferred, reviewer denial, repeated successful command and concurrent stale action; confirm complete originals/history remain visible and no unauthorized authorization is stored.

**Checkpoint**: Santa can perform the human workflow through Web/API. Outbound
facts are durably queued in the same transactions, not assumed sent.

## Phase 6: User Story 4 - Avvisare il magazzino senza avviare lavoro indebito (Priority: P1)

**Goal**: Reliably send informational and authorized facts with different
meanings, stable identities and truthful publication state.

**Independent Test**: Use synthetic receiving fixtures, not a warehouse
implementation; suspend delivery, approve, crash around send acknowledgment,
resume and replay. Every approval remains one recognizable operational intent;
assessment-only/non-approval outcomes create zero fulfillment requests.

### Tests for User Story 4

- [ ] T055 [P] [US4] Add event-schema/authorization contract tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\WarehouseNotificationTests.cs` for evaluated versus approved shapes, actor/child/wish/decision/gift/quantity references, quantity>10 exception, causation and stable identity; invalid/refused evaluation and non-approvals must not produce fulfillment authorization.
- [ ] T056 [P] [US4] Add SQL/Service Bus crash-window tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\WarehouseOutboxTests.cs` for unavailable recipient, competing leases, send-before-mark-sent crash, lost acknowledgment, cancellation and oversized dispatch; verify default eight-claim exhaustion, 5/10/20/40/60/60/60-second backoff, deadline/restart and permanent-error escalation, stable event identity and no recursive case problem/version/hint on UiHint failure; accepted work remains recoverable without duplicate logical approval.

### Implementation for User Story 4

- [ ] T057 [US4] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\ServiceBusEventMapper.cs` over facts already created by T039/T048: structured content type, stable MessageId=event ID, CorrelationId=LetterId, Subject=type and `ce_type`/`ce_source`/stage properties; use actual encoded batch capacity and never place full letter/email in broker properties.
- [ ] T058 [US4] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\WarehouseOutboxDispatcher.cs` with short SQL claims/completions and the canonical outbox retry policy: eight default claims/900 seconds, 30-second bounded sends, 120-second leases renewed every 30 seconds, SDK retries disabled, persisted cycle/due/failure metadata, fenced completions and append-only attempts; escalate by the plan's explicit classes/budget rules, preserve the immutable event identity/body and never decide rejection/cancellation/NotFulfilled.
- [ ] T059 [US4] Implement publication-state persistence in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\OutboxDispatchStore.cs`: sent Service Bus state changes atomically advance CaseVersion and queue a UI hint, while UI-hint bookkeeping does not recurse; derive downstream acceptance only from a valid received fact, not send success.
- [ ] T060 [US4] Register sender/dispatcher in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\InfrastructureHelper.cs` and WebApi composition; verify `santa-operations`/`elves` and the existing AppHost type filters match `specs\001-santaclaus-infrastructure\contracts\messaging.md`, with distinct topic-scoped producer/consumer boundaries and no added Elfi/Renne runtime.
- [ ] T061 [US4] Implement an explicitly test-only idempotent recipient fixture in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Fixtures\SyntheticElvesRecipient.cs`, keyed by approval decision and rejecting informational notices as work; verify duplicate sends remain one intent without claiming inventory/reservation/preparation or fabricating downstream acknowledgment.
- [ ] T062 [US4] Run T055/T056 with `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Fixtures\SyntheticElvesRecipient.cs` against SQL Server 2025/Service Bus, restarting both dispatcher and recipient at the tested crash windows; verify one recognizable authorization, retained original IDs, truthful Pending/Sent/not-yet-accepted presentation and zero work for review/reject/defer/clarification-only cases.

**Checkpoint**: Reliable notification is delivered; operational fulfillment
remains an external capability, and broker acknowledgment is not its acceptance.

## Phase 7: User Story 5 - Monitorare lo stato corrente e la storia (Priority: P2)

**Goal**: Authorized current snapshots/live hints show per-wish progress and
history, including causally early facts and valid delivery confirmation.

**Independent Test**: Seed cases plus synthetic external facts in different
orders, open/reconnect the UI during committed changes, lose the last hint,
and reverse old responses. The latest committed state must recover without
false whole-letter approval/delivery or unauthorized details.

### Tests for User Story 5

- [ ] T063 [P] [US5] Add progress-chain/authority tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\OperationalProgressTests.cs` and real-SQL pending/reconciliation cases in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\OperationalFactsTests.cs`: valid nine-event chain, duplicate/early/conflicting facts, independent producer sequences, wrong child/approval/package and Delivered lacking loading/DeliveryElf/true confirmation.
- [ ] T064 [P] [US5] Add controlled Kestrel/Playwright tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\RealtimeRecoveryTests.cs` for subscribe-before-snapshot races, lost final hint, initial connection failure, reconnect/new connection ID, old HTTP responses/reversed hints, token expiry and denied subscriptions; assert current state, no regression and visible stale status.

### Implementation for User Story 5

- [ ] T065 [US5] Add `SantaClausOperationalFacts` records/configuration in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\OperationalFactRecord.cs`/`Configurations\OperationalFactConfiguration.cs`: retain "Event ID FK; wish, child, approval, package references; producer source/stream ID/sequence, predecessor event ID, stage, occurrence time, actor attestation; `Pending`, `Applied`, `Conflict`"; preserve semantic inbox source/id pairing and unique producer source/stream/sequence, without inventing parent cases for premature facts.
- [ ] T066 [US5] Implement causal phase guards in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Domain\LetterCase.Progress.cs`: nullable fulfillment phase "`ProductionPlanning`, `InProduction`, `GiftPreparation`, `PackageReady`, `Loaded`, `InDelivery`, `Delivered`, `AwaitingDeliveryConfirmation`, `NotFulfilled`", "Nullable active `PackageId`, last applied operational event and original delivery-confirmation reference", responsible source/active approval and correct recipient; GiftPreparation is commitment, Loaded is not Delivered and only explicit Delivery Elf confirmation plus loading allows Delivered.
- [ ] T067 [US5] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\OperationalProgressReceiver.cs` for both `santa-monitor` subscriptions: validate trusted topic/source/type/actor/metadata, disable auto-complete, atomically save inbox/applied or pending fact before Complete, and quarantine before deterministic dead-letter; technical `MaxDeliveryCount=10`/DLQ never becomes a business terminal outcome.
- [ ] T068 [US5] Implement pending-fact reconciliation in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Progress\ApplyOperationalFactHandler.cs` and `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\OperationalFactReconciler.cs`, triggered/polled after receipt, approval or predecessor availability; apply with parent concurrency/history/UI hints atomically, retain missing dependencies/conflicting branches visibly, and never order Elfi/Renne by a fictitious global producer sequence.
- [ ] T069 [US5] Complete list/version/detail projections in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Queries\LetterCaseQuery.cs`, Contracts DTOs and WebApi endpoints: stable `(ReceivedAtUtc, LetterId)` paging, pageSize 1--100/default 25, ETag/conditional version response, separate wish/phase/decision counts, original/provenance/recommendations/problems/history and Pending/Sent/AcceptedDownstream without a false uniform letter status.
- [ ] T070 [US5] Implement authorized `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Hubs\SantaOperationsHub.cs` at `/hubs/santa-operations` with `SubscribeOperations`, `SubscribeLetter`, `UnsubscribeLetter`, explicit safe acknowledgments/errors and server-derived groups; enforce delegated read authority/existence and close on authentication expiry, never expose mutation or caller-selected group methods.
- [ ] T071 [US5] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Realtime\UiHintDispatcher.cs` to send only `LetterChanged {letterId,caseVersion}` and `OperationsChanged {letterId}` after commit, sharing outbox fencing/attempt storage without full content or recursive bookkeeping; do not claim durable browser delivery or multi-replica push.
- [ ] T072 [US5] Implement per-circuit `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Realtime\SantaHubConnection.cs`/`OperationsLiveState.cs`: handlers before start, explicit initial retry, subscribe+ack then buffered/coalesced snapshot load, discard older responses, rejoin/reload with refreshed user token after reconnect, reconcile every 15 seconds while visible/on circuit resume and dispose with the circuit.
- [ ] T073 [US5] Build `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Components\Pages\Operations.razor`/`LetterDetails.razor`, linking the existing review page and delegated `SantaCasesClient.cs`; display original/per-wish proposals, decisions, independent phases/counts, publication/problems/history and disconnected/stale banners until authoritative recovery, encoding all original/model text.
- [ ] T074 [US5] Implement Santa-only correction in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Progress\CorrectDeliveryOutcomeHandler.cs`, WebApi `DeliveryCorrectionEndpoints.cs` and the detail form: require original confirmation reference/reason/If-Match/idempotency, append actor/old/new outcome history for Delivered/NotDelivered/NotFulfilled, preserve confirmation evidence and never schedule a replacement shipment automatically.
- [ ] T075 [US5] Generate `SantaClausOperationalFacts` under `src\Pirloverflow.SaaS.Migrations\SantaClaus`, including predecessor/approval/wish and producer-uniqueness indexes; test durable pending events arriving before their registration/predecessor without fabricated identities or loss on acknowledgment/restart.
- [ ] T076 [US5] Register both receivers/reconciler/UI dispatcher and map the authorized hub/read/correction endpoints in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Program.cs` and Infrastructure/Web DI; use one WebApi/Web replica, separate browser circuit from API-hub lifecycle, and introduce no Redis/SignalR-service/backplane resource.
- [ ] T077 [US5] Run T063/T064 plus delivery-correction/paging/concurrency probes, and add opt-in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.EndToEndTests\EntraLiveTests.cs` for real Web -> API/hub delegation, roles and expiry; demonstrate that one approved/delivered wish never marks the other wishes or entire letter approved/delivered.

**Checkpoint**: Latest committed snapshots remain the correctness source,
including after lost hints; external facts drive distinct phases, and only
valid authority confirms/corrects delivery.

## Phase 8: User Story 6 - Diagnosticare interruzioni e riprendere il lavoro (Priority: P2)

**Goal**: Safe end-to-end operational evidence, truthful health and authorized
technical recovery explain a fault without changing its business outcome.

**Independent Test**: On a synthetic journey, stop an isolated dependency,
locate the stage/cause/effects/retries via UI/dashboard, recover through support
or normal retry, and prove business state is unchanged by technical exhaustion.
No source inspection or private diagnostic content is required.

### Tests for User Story 6

- [ ] T078 [P] [US6] Add captured-log/activity/metric privacy tests in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\SafeTelemetryTests.cs` using distinctive synthetic text/email/prompt/output/secret markers; exercise receive/inference/dispatch failure paths and environment-driven capture, expecting zero leaked markers and useful safe IDs/codes/stage/attempt evidence.
- [ ] T079 [P] [US6] Add `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\ReadinessRecoveryTests.cs` for stopped/unauthorized processor, SQL/checkpoint failure beyond the job budget, inference-only outage, invalid retry options, exhausted attempts and support-role denial; assert all recovery eligibility/remediation guards, exactly one new cycle for a repeated command, preserved lifetime attempts/bodies/decisions and rejection of active/superseded/sent/invalid work or missing changed revision/preflight; no case may become rejected/cancelled/NotFulfilled solely because a dependency failed.

### Implementation for User Story 6

- [ ] T080 [US6] Add `SantaClausProblems` records/mappings in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Persistence\ProblemRecord.cs`/`Configurations\ProblemConfiguration.cs`: "ID, letter/optional wish, technical category, safe code, relevant job/event reference, stage, opened/resolved time and current recovery state"; retain append-only attempt/recovery history and increment CaseVersion/UI hint on every displayed problem change.
- [ ] T081 [US6] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Recovery\RetryTechnicalWorkHandler.cs` and WebApi `RecoveryEndpoints.cs` for `POST /api/santa/v1/problems/{problemId}/retry`, `Santa.Support`, reason, If-Match and command receipts; apply every eligibility/remediation guard in the canonical retry policy, atomically increment RetryCycle and reset only cycle count/timing/snapshot for eligible existing work, preserve lifetime attempts/event body/decisions and return 409 technical_retry_not_eligible when blocked; never edit quarantined bytes, retry UiHint bookkeeping through case problems or grant business authority.
- [ ] T082 [US6] Implement `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Health\IntakeHealthCheck.cs` and health endpoint mapping: `/health/live` means process alive, `/health/ready` requires valid settings/migrations/SQL, operational processor and checkpoint access; report inference-only outage as evaluation Degraded with durable intake still Ready, and never equate a started-but-failed processor with readiness.
- [ ] T083 [US6] Complete receive/evaluate/decide/send/progress/recovery spans, links and safe problem classification in `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Diagnostics\SantaClausDiagnostics.cs` and baseline ServiceDefaults integration; correlate durable letter/wish/event/job IDs, waits, attempts and recovery without arbitrary baggage, raw exception bodies or SDK message-content capture.
- [ ] T084 [US6] Extend `src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Components\Pages\LetterDetails.razor` and `SantaCasesClient.cs` to show safe cause/stage/effect/recovery/escalation plus support-only retry controls, using current ETags and stored command identities; keep technical states distinct from wish decisions and never expose protected evidence as a diagnostic message.
- [ ] T085 [US6] Generate `SantaClausProblems` under `src\Pirloverflow.SaaS.Migrations\SantaClaus`, register health/diagnostic/recovery services in WebApi/Infrastructure composition, and run T078/T079 plus the support UI flow; verify unassociated malformed/premature facts remain discoverable through safe operational counters/log references and are not silently hidden as success.

**Checkpoint**: A participant can explain a retained technical failure and its
recovery; diagnostics remain safe and readiness distinguishes intake/inference.

## Phase 9: Polish & Cross-Cutting Concerns

**Purpose**: Cross-story regression, real-environment acceptance and accurate
run documentation; not new scope or speculative optimization.

- [ ] T086 Extend architecture enforcement and add `.github\workflows\santaclaus-validation.yml` only if no equivalent ported .NET job exists; configure SDK/CLI/package-lock build, SQL Server 2025/isolated local transports, affected Children/Santa suites and deterministic browser tests, with live credentials/tests opt-in and no competing warehouse/AI runtime or secret-bearing output.
- [ ] T087 Add opt-in `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\EventHubsLiveRecoveryTests.cs` for supplied isolated Azure resources, covering restart/ownership transfer/multiple processors/checkpoint replay/retention recovery and declared RBAC; validate the U2 request/cycle contract and U3 receiver barrier using supplied fresh checkpoint storage/operator-recreated entities, keep old store/SQL evidence and verify consumer IDs separately from source Sent; include Service Bus redelivery without implicit provisioning, entity deletion/recreation or privilege escalation.
- [ ] T088 Execute the completed `specs\001-santaclaus-infrastructure\quickstart.md` build and combined deterministic/integration/UI acceptance commands against `Pirloverflow.SaaS.slnx`, then the required supplied-resource live tests T042/T077/T087; measure all SC-001--SC-007 case counts, verify preserved Children behavior and leave this gate blocked if live acceptance lacks prerequisites rather than claiming success from emulator/test substitutes.
- [ ] T089 Perform the synthetic letter-to-confirmed-delivery journey and one controlled fault using `specs\001-santaclaus-infrastructure\contracts\integration-events.examples.json`; follow quickstart U2/U3 before replay: stop every affected publisher/receiver, retain SQL and old high-position Azurite checkpoints, recreate only the isolated test broker, select one new empty container for all receivers, verify receiver readiness before restarting Children, then verify durable replay receipts/cycles, original-ID semantic dedup and preserved poison observations at reused lower positions; restart again to prove no store rotation/budget renewal and retain the new active container settings; stop/clean up only disposable resources/settings explicitly created for this validation, preserving retained evidence and any still-active container.
- [ ] T090 Update `specs\001-santaclaus-infrastructure\quickstart.md`, `README.md` and directly affected baseline configuration documentation with actual commands/options/migration names/certificate-role setup, synthetic-only limitations and evidence versus unverified live prerequisites; preserve "No retention duration was approved: this feature introduces no deletion job for originals, decisions, event evidence or replay history", and add no cloud deployment claim or fabricated model-quality certification.

## Dependencies & Execution Order

### Phase dependencies

```text
Setup T001--T005
  -> Foundation T006--T015
  -> US1 T016--T032 [MVP]
  -> US2 T033--T042
  -> US3 T043--T054
       -> US4 T055--T062 --+
       -> US5 T063--T077 --+-> integrated operational acceptance
                            -> US6 T078--T085
                            -> Polish T086--T090
```

US4/US5 may develop their isolated adapters/tests after US3. Serialize shared
composition and EF migrations; US5's final publication/acceptance check also
requires US4. A story's tests seed owned state/fakes for external dependencies;
they never require running an actual Elfi/Renne application.

### Explicit prerequisites inside phases

Ranges below expand to **every** task ID in that range. The phase gates and
this table are the execution graph, not an assumption that all numerically
earlier tasks must always finish. Finish the phase gate before the next phase.

| Tasks | Prerequisites |
|-------|---------------|
| T001 | None. |
| T002 | T001. |
| T003 | T002. |
| T004 | T003. |
| T005 | T004. |
| T006--T010 | T005. |
| T011 | T010. |
| T012 | T006, T011. |
| T013 | T006. |
| T014 | T007--T009, T012--T013. |
| T015 | T006--T014. |
| T016--T017 | T015. |
| T018--T019 | T016--T017 test definitions/failing-behavior probes. |
| T020 | T018. |
| T021--T023 | T019. |
| T024 | T018, T020. |
| T025--T026 | T024. |
| T027 | T019. |
| T028 | T021--T023, T027. |
| T029 | T028. |
| T030 | T020--T023. |
| T031 | T025--T026, T029--T030. |
| T032 | T016--T031. |
| T033--T034 | T032. |
| T035 | T033--T034 test definitions/failing-behavior probes. |
| T036--T038 | T035. |
| T039 | T036, T038. |
| T040 | T037, T039. |
| T041 | T036. |
| T042 | T033--T041. |
| T043--T044 | T042. |
| T045 | T043--T044 test definitions/failing-behavior probes. |
| T046--T047 | T045. |
| T048 | T046--T047. |
| T049--T050 | T048. |
| T051 | T049--T050. |
| T052 | T051. |
| T053 | T046, T049--T051. |
| T054 | T043--T053. |
| T055--T056, T063--T064 | T054. |
| T057 | T055--T056 test definitions/failing-behavior probes. |
| T058 | T057. |
| T059 | T058. |
| T060--T061 | T059. |
| T062 | T055--T061. |
| T065 | T063--T064 test definitions/failing-behavior probes. |
| T066--T067 | T065. |
| T068 | T066--T067. |
| T069--T071 | T068. |
| T072 | T070. |
| T073 | T069, T072. |
| T074 | T066, T069, T073. |
| T075 | T065, T068--T069, T074; serialize after T053. |
| T076 | T069--T075; serialize shared DI after T060. |
| T077 | T062, T063--T076. |
| T078--T079 | T077. |
| T080 | T078--T079 test definitions/failing-behavior probes. |
| T081--T083 | T080. |
| T084 | T081, T083. |
| T085 | T078--T084; serialize migration after T075. |
| T086--T087 | T085. |
| T088 | T086--T087; missing live prerequisites block this acceptance gate explicitly. |
| T089 | T088. |
| T090 | T089. |

### Persistence constraints carried into tasks

The following links locate the normative model rather than redefining it.
Task descriptions above quote constrained fields; the implementation must
also preserve their complete records and relationships.

| Model concern | Owning tasks / remaining exact constraints |
|---------------|---------------------------------------------|
| Source registration/request/outbox | T018, T020, T024, T026: "Same key + same body returns the original receipt; different body is a conflict." "Equal texts do not imply equal wishes." "Receipt, wishes, source event and pending dispatch commit atomically." |
| Letters | T019, T021, T028: "`IntakeState`: `Registered` or `RegistrationProblem`." "`EvaluationState`: `Pending`, `Running`, `RetryScheduled`, `Completed`, `NeedsAttention`." |
| Wishes | T019, T021, T047, T066: "Nullable `ActiveDecisionId`, `AcceptedEvaluationId`, interpreted gift and normalized quantity." "`WishId` PK; `LetterId` owned FK; source `Ordinal`, original text/quantity." |
| Versions | T021, T023, T048, T068: "`CaseVersion` (`bigint`): monotonic view/command revision, incremented in every transaction changing any state displayed for a case." No cross-case total order. |
| Job fields | T022, T040: "`AttemptNumber`, `NextAttemptAtUtc`, `LeaseToken`, `LeaseUntilUtc`, `LastSafeErrorCode`, `RowVersion`." Lease completion checks current token/input revision. |
| Durable retry cycles (A1) | T006, T020, T022--T023, T026, T034, T037, T040, T056, T058, T079, T081: "AttemptNumber is a lifetime monotonic counter, never reset by support"; RetryCycle/cycle counts, nullable-before-claim timing/policy, failure class/configuration revision and append-only cycle evidence follow data-model's Owned durable-work retry fields and plan's canonical policy. |
| Source replay intent (U2) | T006, T012, T017, T020, T026, T030: RequestId plus immutable body/manifest, SERIALIZABLE target-range creation backed by a filtered unique active-target index, atomic `(RequestId, EventId)`/AssignedRetryCycle admission and item completion; same intent resumes, terminal intent never rearms, target mismatch fails before dispatch, ineligible items settle safely, and new intent cannot bypass remediation or a live lease. After reset, test prior Sent/Succeeded without Santa receipt: settle the old intent, then use a new explicit at-risk-range request, never rearm old items. No extra API/host or cross-module read. |
| Checkpoint recovery (U3) | T006, T012, T017, T029, T087, T089: all-replica stop barrier, new explicit empty container for confirmed recreation/unusable checkpoint, receiver readiness before publisher resume, old SQL/Blob evidence retained and new active container reused on ordinary restart; no inferred generation or automatic destructive reset. |
| Quarantine observations (U1) | T017, T022, T029, T030, T089: "`QuarantineId` GUID PK generated once per callback/delivery"; no unique coordinates/event IDs/hashes, same-callback SQL retry retains its ID/evidence and new callbacks preserve separate observations even after reset. |
| Evaluations/proposals | T035--T039: "Evaluation PK `EvaluationId`; `JobId`, attempt number, input revision, start/end time, model ID/version, deployment, instruction/schema versions." Unknown/duplicate/missing wish references invalidate application. |
| History | T023, T046--T048, T068: "History records the immutable occurrence, affected wish, prior/new outcomes, authority, reason, causation/event references and committed case version." Corrections append, never erase. |
| Outbox attempts | T023, T058--T059: "Append-only attempt ID, event ID, start/end, outcome and safe failure code." "One authorization event identity per accepted approval decision". |
| Command responses | T046, T048: "committed response status/body, letter/wish and timestamp"; receipt and effects share a transaction. |
| Required indexes | T021--T023, T030, T041, T053, T075: unique inbox pair/letter/job revision/approval identity/producer sequence, stable list/history and pending-work/dependency indexes. |
| Migration/retention | T011, T030, T041, T053, T075, T085, T090: "Existing Children rows remain representable as legacy registration." "No retention duration was approved: this feature introduces no deletion job". |

These are constraints on the associated implementation tasks, not extra
checkboxes or permission to defer them. Never use foreign-key/schema shortcuts
to cross module ownership or event evidence as an invented event store.

### Requirement and interface traceability

| Requirement/interface | Primary tasks |
|-----------------------|---------------|
| FR-001--FR-006; SC-001 | T016--T032. |
| FR-007--FR-010, FR-012; SC-002 | T022, T033--T042. |
| FR-011, FR-013--FR-018; SC-003 | T008--T009, T043--T054, T066. |
| FR-019--FR-023; SC-004 | T039, T048, T055--T062, T068--T069. |
| FR-024--FR-028; SC-005, SC-007 | T008--T009, T050--T054, T063--T077. |
| FR-029--FR-032; SC-006, SC-007 | T006, T013, T078--T090. |
| Children v2 HTTP / submitted event | T007, T016, T018, T024--T027. |
| Detail HTTP / review / clarification / decision | T045, T050--T052, T054. |
| Evaluated / approved Service Bus events | T007, T039, T048, T055--T062. |
| Elfi/Renne progress | T007, T063, T065--T068. |
| List/version HTTP / hub / delivery correction | T064, T069--T077. |
| Technical retry / health HTTP | T079, T081--T085. |

## Parallel Execution Examples

These batches are bounded opportunities, not a worker-pool prescription.
Tasks within a listed batch have different target files and their prerequisites
must already be complete. Keep schema snapshots/composition serial.

| Phase/story | Eligible batch | Prerequisite/stop boundary |
|-------------|----------------|---------------------------|
| Foundation | T006 + T007 + T008 + T009 + T010 | T005 complete; do not edit shared Program/manifest files until T015. |
| US1 | T016 + T017 | T015 complete; stop after focused failing-behavior probes. |
| US1 | T018 + T019 | Those probes complete; source registration and Santa domain files are distinct. |
| US1 | T027 alongside source-side T024 | T019 and source prerequisites T018/T020 complete; receive parser and source submission files do not overlap. |
| US2 | T033 + T034 | T032 complete. |
| US2 | T037 + T038 | T035 complete; adapter and pure routing policy have distinct files. |
| US3 | T043 + T044 | T042 complete; pure domain and HTTP/SQL test files are distinct. |
| US4 | T055 + T056 | T054 complete; event contracts and dispatcher recovery use distinct tests. |
| US5 | T063 + T064 | T054 complete; contract/SQL and realtime-browser tests have distinct files. |
| US6 | T078 + T079 | T077 complete; privacy and readiness/recovery test files are distinct. |

Example launch descriptions, using the checklist as the execution contract:

```text
US1: T018 Children registration/value objects + T019 Santa receive aggregate
US2: T037 Foundry adapter + T038 pure evaluation routing policy
US3: T043 domain decision/cutoff tests + T044 authenticated command/SQL tests
US4: T055 warehouse schema tests + T056 outbox crash-window tests
US5: T063 operational fact tests + T064 reconnect/lost-hint browser tests
US6: T078 safe telemetry tests + T079 readiness/retry tests
```

Do not run two EF migration generations against the same Santa model snapshot,
or two composition edits, concurrently. US4/US5 parallel development still
joins at T077; it does not eliminate their integration dependency.

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete setup/foundation through T015.
2. Complete US1 through T032.
3. Demonstrate Children live v2 submission -> durable Santa receipt/job,
   semantic replay, crash recovery and visible safe failures.
4. Stop and validate: this MVP is reliable intake, **not** a finished Santa UI,
   AI evaluation or warehouse/shipping application.

### Incremental Delivery

1. Add US2: real remote evaluation, controlled deterministic boundary checks,
   recoverable failure and no AI authority.
2. Add US3: real Entra-authorized human workflow; decisions/outbound intents
   are atomic even before the sender increment.
3. Add US4: reliable external notification with separate informational and
   authorized semantics.
4. Add US5: external progress, authoritative snapshots and recovered live UI.
5. Add US6: complete operator correlation, technical recovery and truthful
   health, without deferring foundational privacy to this late increment.
6. Complete measured cross-story/live acceptance and documentation.

### Execution Notes

- Application implementation may invoke the approved scaffolding/build tools,
  but must preserve a dirty worktree and port only necessary pinned files.
- Use the smallest relevant test selectors within a story; run combined suites
  at the explicit integrated acceptance gate.
- Live integration uses supplied isolated resources/credentials. Missing
  prerequisites block that acceptance, not justify hidden fallback or automatic
  provisioning/RBAC escalation.
- Fix directly coupled regressions before completing a task. Keep unfinished
  tasks unchecked; task-generation validation does not mean they are implemented.
- Preserve synthetic data, source originals, actor authority, append-only
  history, durable retries and explicit errors at every checkpoint.
