# Tasks: Persistenza delle letterine guidata dagli eventi

**Input**: `specs\004-muflone-sql-eventstore\plan.md`, `specs\004-muflone-sql-eventstore\spec.md`, `specs\004-muflone-sql-eventstore\data-model.md`, `specs\004-muflone-sql-eventstore\research.md`, `specs\004-muflone-sql-eventstore\contracts\` and `specs\004-muflone-sql-eventstore\quickstart.md`.

**Format**: `[P]` means independently executable on different files after its stated prerequisites; `[USn]` identifies the user story. Automated tests are included because the feature specifies test scenarios and the design explicitly requires the suites.

## Phase 1: Setup

- [X] T001 Add centrally managed `Muflone.Persistence.Sql` 10.3.2 and `Newtonsoft.Json` 13.0.4 in `src\Directory.Packages.props`, reference them from `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Pirloverflow.SaaS.Children.Infrastructure.csproj`, and restore the affected `packages.lock.json` files without changing EF or AI/Azure versions.
- [X] T002 [P] Identify the existing test fixtures and safe owned SQL/CES prerequisites in `specs\004-muflone-sql-eventstore\quickstart.md` and `tests\Children\Shared\AspireFixture.cs`; document any unavailable live gates rather than treating skips as passes.

## Phase 2: Foundational prerequisites

**Goal**: Establish one Children model and the real package writer; no runtime cutover or historical-data activation occurs before US4.

- [X] T003 Add model/DI tests in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ChildrenPersistenceModelTests.cs` for a single Children context type, identical scoped base alias, factory/design-time consistency, Children tables in `dbo`, append-only enforcement, no sensitive logging and no package dispatcher.
- [X] T004 Implement the derived `EventStoreContext`, preserving all EF option extensions, base mappings and existing Children configurations, and prevent event updates/deletes and package sensitive logging in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\ChildrenDbContext.cs`; keep `src\Children\Pirloverflow.SaaS.Children.Infrastructure\ChildrenDesignTimeDbContextFactory.cs` and `src\Pirloverflow.SaaS.Migrations\DesignTime\ChildrenMigrationContextFactory.cs` consistent.
- [X] T005 Map both package entities to `dbo.ChildrenEventStore` and `dbo.ChildrenEventStorePosition` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\ChildrenEventStoreConfiguration.cs`. Apply these exact constraints from `data-model.md`: `MessageId | nvarchar(36), PK del package. Nuovi save: generato dal writer.`, `AggregateId | nvarchar(36), valore di LetterId.`, `AggregateName | nvarchar(250), letter per l'aggregato attuale.`, `AggregateType | nvarchar(250), tipo CLR dell'aggregato; allowlist.`, `EventType | nvarchar(250), nome evento privato, non contratto V2.`, `Data | varbinary(max), UTF-8 del payload; formato esplicito nei metadata.`, `Metadata | varbinary(max), UTF-8 JSON dei metadata del commit/evento.`, `Version | int positivo, versione dello stream.`, `CommitPosition | bigint identity, ordine di scansione, non prova dell'ordine di commit.`, `RegistrationRequestId | uniqueidentifier nullable, shadow computed persisted da Metadata.CommitId.`, and `DomainEventId | uniqueidentifier nullable, shadow computed persisted da Metadata.DomainEventId.`
- [X] T006 Define computed GUID columns and indexes/checks in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\ChildrenEventStoreConfiguration.cs`: `Unicita' di (AggregateName, AggregateId, Version)`, `Unicita' di RegistrationRequestId sulle righe con AggregateName = 'letter' AND Version = 1`, `Per queste righe, RequestId deve essere non nullo e non vuoto`, `DomainEventId valido e coerente con il payload per i tipi gestiti; unicita' dell'ID logico nei fatti gestiti`, and `Indice per scansione di registrazioni ordinate per CommitPosition`. Use the documented `TRY_CONVERT` expression and do not filter an index on a computed column; enforce payload consistency in the reader where SQL cannot.
- [X] T007 Generate and review an additive Children schema migration and model snapshot in `src\Pirloverflow.SaaS.Migrations\Children\`, including package tables, constraints and indexes; preserve the existing `ChildrenEfMigrationsHistory`, other tables and `SqlServer` connection, and never invoke package DDL bootstrap or `EnsureCreated`.
- [X] T008 Register `ChildrenDbContext` factory, its scoped `EventStoreContext` alias and concrete `EventStoreRepository` manually in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs`; retain one context type and omit the package global dispatcher and helper.
- [ ] T009 Run the model/DI tests in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ChildrenPersistenceModelTests.cs` and prove migration/index creation on a dedicated real SQL instance before proceeding; EF InMemory is not SQL certification.

## Phase 3: User Story 1 - Durable letter confirmation (P1, MVP)

**Goal**: Save the actual aggregate's events through Muflone and reconstruct the original letter independently of projections and AI.

**Independent test**: Submit synthetic data with analysis/projections unavailable, restart, and reconstruct identity, version, references, original content and timestamp from the authoritative history alone; failed durable writes never confirm.

- [X] T010 [P] [US1] Extend `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Domain\LetterTests.cs` and `tests\Children\Pirloverflow.SaaS.Children.UnitTests\LetterRegistrationTests.cs` to cover real uncommitted registration events, replayed IDs/version/content, no new events during replay, and existing input and payload limits.
- [ ] T011 [P] [US1] Add repository and converter tests in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Infrastructure\MufloneLetterRepositoryTests.cs` and real-SQL coverage in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\MufloneLetterRepositoryTests.cs`: both saves reach the package writer, both read overloads handle order/version/null/gaps/unknown types, and reserved headers cannot be overridden.
- [X] T012 [US1] Change `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\LetterRegistered.cs` and `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\Letter.cs` so registration raises a `DomainEvent` with stable MessageId, `AggregateId = LetterId`, correlation `RequestId`, stream/schema version 1 and original fields; replay restores both aggregate IDs without raising events or changing existing validation.
- [X] T013 [US1] Implement the local allowlisted format/type reader and typed `IDomainId` Newtonsoft converter in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Serialization\MufloneLetterEventReader.cs`; validate metadata/payload identity, ordered contiguous versions and explicit requested version, return null only for absent streams, and reject unsupported or partial histories without global JSON settings.
- [X] T014 [US1] Implement both `IRepository` save and read overloads in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\MufloneLetterRepository.cs`: delegate saves of the actual aggregate to `EventStoreRepository`, add/validate `CommitId`, `DomainEventId`, `PayloadFormat = MufloneJsonV1`, `SchemaVersion = 1` and valid optional trace metadata even without a callback, reject inconsistent reserved headers, and use T013 for reads.
- [X] T015 [US1] Introduce the authoritative request lookup contract and shared existing body-hash semantics in `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ILetterRegistrationLookup.cs` and `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\`; implement indexed event-store lookup with a fresh context in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterRegistrationLookup.cs`.
- [X] T016 [US1] Refactor `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterHandler.cs` and `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmissionResult.cs` to use Muflone `IRepository` and the authoritative lookup, save with RequestId as commit ID, preserve input/readiness and 128 KiB domain-payload checks, and confirm only after T1 without waiting for projections or AI.
- [X] T017 [US1] Wire the adapter and lookup in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs`; remove `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterEventStore.cs` and `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ILetterEventStore.cs` only after updating dependent callers and fakes, retaining legacy components still used for replay.
- [X] T018 [US1] Extend `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionPersistenceTests.cs` and `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\LettersEndpointContractTests.cs` to verify confirmation and restart/replay with projections stopped, failed insert without confirmation, unchanged public validation/statuses and no envelope-only size limit.

## Phase 4: User Story 2 - Recoverable analysis handoff (P1)

**Goal**: Reliably convert each durable registration into one atomic projection/job handoff without putting AI on the confirmation path.

**Independent test**: Interrupt an owned instance after T1 before handoff, restart or recover while running, and observe one job and the expected analysis/V2 outcome without resubmission.

- [X] T019 [P] [US2] Add listener and bus unit tests in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\LetterRegisteredHandlerTests.cs` and `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Infrastructure\ChildrenDomainEventBusTests.cs` for runtime-type dispatch, coalesced signals, no synchronous AI, duplicate facts and safe failure reporting.
- [ ] T020 [P] [US2] Add real-SQL recovery tests in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\LetterRegistrationRecoveryTests.cs` for crash before handoff, first fact failing while later succeeds, late commit with lower identity, two processors, pre-existing projections without job, terminal job preservation and retry without restart.
- [X] T021 [US2] Define `ILetterRegistrationProjection` and implement `IDomainEventHandlerAsync<LetterRegistered>` in `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ILetterRegistrationProjection.cs` and `src\Children\Pirloverflow.SaaS.Children.Application\RegisterLetter\LetterRegisteredHandler.cs`, validating stable identifiers, version, original data and optional trace before handoff.
- [X] T022 [US2] Implement `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterRegistrationProjection.cs` using a fresh context and one transaction to reconcile/create `ChildrenLetters`, `ChildrenSubmissionRequests`, `ChildrenDomainEvents` and a Pending `ChildrenLetterAnalysisJobs` receipt; preserve existing job state and the winning `PlannedIntegrationEventId`, and resolve races by re-reading and comparing all required identities/content.
- [X] T023 [US2] Implement a coalescing local `IEventBus` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\ChildrenDomainEventBus.cs`; route by concrete runtime event type, emit only a wake-up signal after commit and log failures without payload, email or credentials.
- [X] T024 [US2] Implement `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\LetterRegistrationRecoveryService.cs` with indexed DomainEventId anti-join to retained jobs, bounded high-water sweeps from zero, ordered pages, per-fact failure isolation, no persistent cursor, retry on systemic failure and cancellable wake/idle waits.
- [X] T025 [US2] Add positive validated recovery options with defaults batch 64 and idle 1 second in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configuration\ChildrenAnalysisOptions.cs`; register the bus, listener, scoped dependencies and hosted recovery in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs` and `src\Children\Pirloverflow.SaaS.Children.WebApi\Program.cs`, exposing safe degraded health in `src\Children\Pirloverflow.SaaS.Children.WebApi\Health\ChildrenDatabaseHealthCheck.cs`.
- [ ] T026 [US2] Extend `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ApplicationV2StreamingAdapterTests.cs`, `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Messaging\LetterSubmittedProbeTests.cs` and `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\AnalyzeLetterTests.cs` to verify unchanged lease/fencing, retry, discard/no-event, technical failure, stable V2 identity and CES forwarding without modifying SantaClaus.

## Phase 5: User Story 3 - Idempotent concurrent submissions (P1)

**Goal**: Preserve retry/conflict semantics against the authoritative store, even with projections stopped and uncertain post-commit outcomes.

**Independent test**: Send at least eight identical concurrent requests using one key with projections delayed: one authoritative registration and the same receipt; different bodies conflict, a new key creates a new letter.

- [X] T027 [P] [US3] Extend `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\SubmitLetterTests.cs` for same/different body, a distinct request ID, post-commit notification failure, verified candidate/winner and unverifiable `Unknown`, preserving cancellation and unclassified errors.
- [X] T028 [P] [US3] Extend `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionPersistenceTests.cs` with eight concurrent identical POSTs, competing different bodies, projections stopped, injected T1 rollback and post-commit position/notification failure; assert exactly one initial authoritative row and public 201/200/409/503 outcomes.
- [X] T029 [US3] Complete race and post-commit handling in `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterHandler.cs` and `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\MufloneLetterRepository.cs`: translate expected persistence failures safely, re-read via a fresh context, distinguish candidate Registered, identical winner Replay, different winner Conflict, certain rollback and unverifiable Unknown; do not retry an already-drained aggregate.
- [X] T030 [US3] Preserve the public response mapping in `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersEndpoints.cs` and `src\Children\Pirloverflow.SaaS.Children.Contracts\SubmissionProblem.cs`: 201 new, 200 retry, 409 conflict, 400/413/415 validation, 503 notRegistered or unknown with same-key retry, and 410 for the retired route.

## Phase 6: User Story 4 - Safe transition and preservation (P2)

**Goal**: Convert existing history without reset or historical dispatch, preserve operational outcomes, and support projection-only rebuilding.

**Independent test**: Convert a dedicated copy containing pending, completed, discarded and legacy Unicode records; verify IDs/content/correlations and old retry receipts, resume only eligible work, and observe no historical reanalysis or emission.

- [ ] T031 [P] [US4] Add migration/rebuild tests in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\LetterEventStoreMigrationTests.cs` covering all existing job states, Unicode, missing optional legacy values, idempotent rerun, ambiguous/corrupt histories and legacy pending records that must block activation.
- [X] T032 [P] [US4] Add safe-diagnostics tests in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionDiagnosticsTests.cs` and `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Infrastructure\LetterDomainEventSerializerTests.cs` for correlation across stages without full text, email, credentials or sensitive package logging.
- [ ] T033 [US4] Add the separate technical `LetterHistoryImported` event in `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\LetterHistoryImported.cs` and extend `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\Letter.cs` to restore `LegacySnapshot` identity, request, originals, timestamp and actually present optional values without inventing fields or scheduling analysis.
- [ ] T034 [US4] Extend `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Serialization\MufloneLetterEventReader.cs` to select explicitly among `MufloneJsonV1`, `ChildrenLegacyRegisteredV1` and `ChildrenLegacySnapshotV1`, reusing `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Serialization\LetterDomainEventSerializer.cs` for legacy facts and preserving historical IDs/trace without fallback guessing.
- [ ] T035 [US4] Create a separate reviewed set-oriented EF data migration in `src\Pirloverflow.SaaS.Migrations\Children\` that preflights uniqueness, references, versions and job correspondence; copies existing facts with legacy metadata and imports only missing snapshots with stable one-time technical IDs, preserves original Unicode/IDs/hash/states, never dispatches, never changes integration events or terminal jobs, and fails safely on unconvertible data.
- [ ] T036 [US4] Implement projection-only reconstruction in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterRegistrationProjection.cs`: reuse transformation without calling the handoff handler, creating jobs, notifying the bus, truncating live tables, resetting job state or emitting integration events; reconcile existing views by identity.
- [ ] T037 [US4] Update `src\Children\Pirloverflow.SaaS.Children.WebApi\Health\ChildrenDatabaseHealthCheck.cs` and `src\Children\Pirloverflow.SaaS.Children.Application\Diagnostics\LetterProcessDiagnostics.cs` to block readiness for unverifiable conversion and distinguish registration, handoff, analysis and propagation using safe stable IDs.
- [ ] T038 [US4] Execute the maintenance-window gate in `specs\004-muflone-sql-eventstore\quickstart.md` against a dedicated data copy: stop only owned writers/workers, resolve or await leases, migrate and compare semantic contents/counts, repeat migration, verify old receipts and new submissions, and prohibit dual write or destructive rollback after new commits.

## Phase 7: Polish and cross-cutting validation

- [X] T039 Update `specs\004-muflone-sql-eventstore\quickstart.md` with the actual migration/recovery commands, owned-resource prerequisites, diagnostics and non-destructive rollback limitations discovered during implementation.
- [X] T040 Run the build, unit tests and targeted SQL suites specified in `specs\004-muflone-sql-eventstore\quickstart.md`; verify the intended test classes are discovered, and record any unavailable real-SQL gate as blocked.
- [ ] T041 Run the existing public-path and CES/Event Hubs V2 checks in `specs\004-muflone-sql-eventstore\quickstart.md` and `tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\LetterSubmissionTests.cs` only with dedicated owned resources; record missing prerequisites as a release blocker, not a pass.

## Execution status

The unchecked items are not complete. T009, T041 and the SQL/CES portions of
T038 are blocked because the dedicated runtime, migrations, probe, CES and
Event Hubs resources and ownership confirmations are not configured in this
workspace. T011, T020, T026, T031, T033-T037 still require
implementation or additional coverage; in particular, T035's legacy
conversion is absent, so the new schema migration is not safe to apply to a
database containing existing letter registrations. T036 also depends on the
unimplemented legacy reader formats in T034.

## Dependencies and execution order

- Setup T001 precedes T003-T009; T002 can run alongside T001. Foundation proceeds T003 → T004 → T005 → T006 → T007; T008 requires T004 and T001; T009 requires T007 and T008.
- US1 follows foundation: T010/T011 can start together; T012 → T013 → T014; T015 follows T013; T016 requires T012, T014 and T015; T017 requires T016; T018 verifies the assembled path.
- US2 follows the US1 event/reader and foundation: T019/T020 may be prepared together; T021 → T022; T023 is independent of T022; T024 requires T013, T021 and T022; T025 requires T023/T024; T026 verifies the integrated path.
- US3 builds on US1's lookup, writer and handler: T027/T028 can be prepared together; T029 requires T014-T016 and the foundational SQL constraints; T030 follows T029. US2 and US3 may progress concurrently only on their separate files; coordinate shared handler/DI changes.
- US4 requires the US1 reader/schema and the US2 job semantics; T031/T032 can be prepared together; T033 → T034 → T035; T036 requires T022 and T034; T037 requires T035; T038 requires T035-T037 and the US3 retry behavior.
- T039-T041 follow the applicable completed stories. Release/cutover requires **all four stories**, the migration gate and live SQL/CES gates; US1 alone is an isolated MVP demonstration, not authorization to activate on existing data.

## Parallel examples

- **US1**: T010 and T011 develop independent domain and repository test files; T012 and T011 can proceed concurrently after foundation.
- **US2**: T019 and T020 prepare separate unit and SQL suites; T023 can be implemented alongside T021/T022.
- **US3**: T027 and T028 prepare separate unit and integration test files before T029.
- **US4**: T031 and T032 prepare separate migration and diagnostics test files; T033 can proceed independently of T032.

## Implementation strategy

1. Complete setup and foundation, then US1 and its independent durable replay check as the MVP.
2. Deliver US2 recovery and US3 concurrency safeguards, validating each independently against owned SQL resources.
3. Complete US4 conversion and projection rebuild, prove preservation on a dedicated copy, then perform the owned maintenance-window cutover.
4. Run cross-cutting checks and the unchanged V2/CES public-path gate; keep unavailable external-resource gates explicitly blocked.
