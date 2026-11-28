---
description: "Executable tasks for the Children letter submission refactor"
---

# Tasks: Refactor dell'invio delle letterine

**Input**: `specs\003-refactor-children-letters\`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts](contracts), [quickstart.md](quickstart.md).

**Tests**: casi mirati per gli scenari di accettazione e gli Independent Test
della specifica, più i gate di persistenza/architettura richiesti dalla
costituzione. Riutilizzare le suite esistenti; non aggiungere test generici
o tooling. Non è richiesto un workflow TDD separato.

**Organization**: fasi per user story; test e implementazione di ciascuna
storia sono verificabili con fixture/fake indipendenti. Il percorso completo
richiede US1 -> US2 -> US3; non dichiarare la consegna completa al termine di US1.

## Format: `[ID] [P?] [Story] Description`

- Tutte le task iniziano con checkbox non selezionata e ID sequenziale.
- `[P]` significa file distinti e lavoro parallelizzabile **solo dopo**
  i prerequisiti indicati nella sezione Dependencies.
- `[US1]`, `[US2]`, `[US3]` sono presenti solo nelle fasi delle storie.
- Percorsi relativi alla root, separatori Windows. I file nuovi indicano
  destinazioni concrete; migrazioni e Designer sono generati dagli strumenti EF.

## Path Conventions

`src\Children\` contiene dominio, application, infrastructure, host e contratti
HTTP Children. Il contratto V2 condiviso è in `src\Contracts\`.
`src\Pirloverflow.SaaS.Migrations\Children\` ospita migrazioni e snapshot;
`tests\Children\` contiene le suite e la fixture Aspire.

Non creare un nuovo DbContext/event store condiviso o un secondo AppHost.
SQL Server 2025 + EF Core, `dbo`, con eccezione Azure SQL per CES già approvata.
Nessuna modifica ai progetti/handler/stato SantaClaus, né produzione dei regali.
Il solo binding di trasporto AppHost può allineare il receiver esistente.
Nessuna applicazione di migrazioni o fault injection su risorse condivise.

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: fissare il perimetro e i riferimenti già approvati, senza upgrade.

- [ ] T001 Verificare la baseline in `global.json` e `src\Directory.Packages.props` e aggiungere solo i PackageReference necessari in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Pirloverflow.SaaS.Children.Infrastructure.csproj`: Muflone 10.2.2, EF SqlServer/Design 11.0.0, Microsoft.Agents.AI.OpenAI 1.28.0, Azure.AI.OpenAI 2.1.0, Azure.Identity 1.21.0, EventHubs/Processor 5.12.2 e Blob 12.30.1; mantenere Design private, nessun altro ORM/store o aggiornamento della baseline.
- [ ] T002 [P] Estendere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Architecture\ProjectReferencesTests.cs` per verificare assenza di riferimenti tra implementazioni Children/SantaClaus, Domain senza EF/SQL/AI/broker, singolo ChildrenDbContext Infrastructure e migrazioni centralizzate; non importare progetti SantaClaus per la compatibilità V2.

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: astrazioni comuni, diagnostica sicura e isolamento delle prove.

**CRITICAL**: completare questa fase prima delle implementazioni delle storie.

- [ ] T003 [P] Definire `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ILetterEventStore.cs` e `LetterRegistrationCommit.cs` con lettura per RequestId/stream, commit atomico T1 e risultati distinti registered/replay/conflict/rollback/unknown; includere evento, proiezione, richiesta e job, senza esporre DbContext o creare integration events nel POST.
- [ ] T004 [P] Definire `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ILetterWishAnalyzer.cs` e `WishAnalysisResult.cs` secondo `contracts\analysis.md`: input solo testo/cancellation, Success distinto da TransientFailure/refusal/invalid output; wrapper Wishes e quantità required-but-nullable, nessun fallback a Success vuoto dopo errore.
- [ ] T005 [P] Definire `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ILetterAnalysisWorkStore.cs` e `LetterAnalysisWork.cs` per claim, fencing, conclusione T3, retry e nuova revisione; stati esatti "Pending, Leased, RetryWaiting, Blocked, Completed, Discarded.", identificatori persistiti e lease token esplicito, nessuna transazione mantenuta durante AI.
- [ ] T006 [P] Aggiungere `src\Children\Pirloverflow.SaaS.Children.Application\Diagnostics\LetterProcessDiagnostics.cs` con stage registration/analysis/integration/forwarding e soli identificatori, revision e safe error code; non inserire nome, email, testo, prompt, output o credenziali in log/span/metric labels.
- [ ] T007 [P] Adeguare `tests\Children\Shared\AspireFixture.cs` e `AspireCli.cs` per escludere gli host SantaClaus dalla snapshot di test, verificare ownership e principal SQL distinti, e arrestare solo l'AppHost posseduto; separare prove SQL da prove CES live senza presentare skip/emulatori come superamento dei gate.

**Checkpoint**: contratti interni e fixture pronti; nessuna nuova registrazione
viene ancora instradata verso AI o un producer aggiuntivo.

## Phase 3: User Story 1 - Inviare una letterina (Priority: P1) - MVP

**Goal**: confermare solo la registrazione durevole di originali, fatto di
dominio e lavoro; preservare form/receipt pubblici e idempotenza.

**Independent Test**: con repository/analyzer isolati e SQL reale,
inviare nome/email/testo, riavviare e ripetere la stessa richiesta; un solo
fatto/job, stesso riferimento. Invalidi/conflitto/rollback non danno conferma.
Non richiedere AI o un destinatario operativo.

### Tests for User Story 1

- [ ] T008 [P] [US1] Aggiornare `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Domain\LetterTests.cs` per un solo fatto di registrazione senza Wishes obbligatori, originali Unicode invariati, UUID/UTC/season validati e reidratazione da stream senza nuovi eventi, incremento artificiale o AI; versioni/tipi sconosciuti falliscono esplicitamente.
- [ ] T009 [P] [US1] Aggiornare `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\LettersEndpointContractTests.cs` per `/api/letters`, 201/200 e receipt originale, UUID non vuoto, 400/409/413/415/500/503 secondo `contracts\http.md`, e 410 senza effetti per la route strutturata V2.
- [ ] T010 [P] [US1] Estendere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionPersistenceTests.cs` con SQL reale per T1 atomica, rollback/commit incerto, retry concorrenti, stessa chiave con dati diversi, nuova chiave con stessi dati, replay e append-only; nessun evento di integrazione alla conferma e nessuna ricreazione automatica dello storico legacy.

### Implementation for User Story 1

- [ ] T011 [P] [US1] Estendere l'aggregato canonico in `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\Letter.cs` e aggiungere `LetterRegistered.cs` con i vincoli "UUID stabile, rappresentato dal value object esistente.", "UUID non vuoto dell'operazione volontaria.", "UUID sintetico generato dal sistema, non identità reale.", "Configurato dall'host, 1-9999, fissato al momento dell'invio.", "Originali; nome non blank, email sintatticamente valida.", "Testo non blank, conservato senza normalizzazione o troncamento.", "Timestamp della registrazione con offset UTC." e "Versione dello stream; 1 per la registrazione iniziale."; registrare un fatto completo, senza Wishes richiesti né dipendenze EF/AI/broker, e reidratare senza sollevare eventi.
- [ ] T012 [P] [US1] Creare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\LetterDomainEventRecord.cs` e `Configurations\LetterDomainEventConfiguration.cs` per `ChildrenDomainEvents`: DomainEventId "uniqueidentifier, PK, non vuoto.", LetterId "uniqueidentifier, stream ID, FK locale a ChildrenLetters.", RequestId "uniqueidentifier, FK locale a ChildrenSubmissionRequests.", StreamVersion "int positivo; unico con LetterId.", EventType "nvarchar(128), `children.letter-registered.v1`.", SchemaVersion "int, 1, allowlist esplicita di serializer.", OccurredAtUtc "datetimeoffset UTC.", PayloadJson "nvarchar(max), payload registrato completo.", trace "Metadati W3C validati, opzionali."; aggiungere unicità RequestId del fatto iniziale e mapping in dbo.
- [ ] T013 [P] [US1] Creare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\LetterAnalysisJobRecord.cs` e `Configurations\LetterAnalysisJobConfiguration.cs` per `ChildrenLetterAnalysisJobs`: DomainEventId "PK e FK al fatto iniziale.", LetterId "uniqueidentifier, unico, FK locale.", PlannedIntegrationEventId "uniqueidentifier non vuoto e unico, generato nel primo commit.", State "Pending, Leased, RetryWaiting, Blocked, Completed, Discarded.", AnalysisRevision "nvarchar(128), revisione operativa applicata al ciclo.", AttemptCount "int, tentativi del ciclo corrente.", NextAttemptAtUtc "datetimeoffset nullable.", LeaseId/LeaseUntilUtc "token non riutilizzato e scadenza UTC nullable.", RowVersion "SQL rowversion per optimistic concurrency/fencing.", LastErrorCode "codice safe nullable, mai prompt/output/eccezione completa.", CompletedAtUtc "conclusione valida o scarto; nullable fino all'esito.", DiscardReason "`no_explicit_wishes` solo dopo analisi valida vuota."; index operativo State/NextAttemptAtUtc/LeaseUntilUtc, nessuno streaming CES del job.
- [ ] T014 [US1] Aggiornare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\ChildrenDbContext.cs` con i due DbSet nuovi, mapping Infrastructure in dbo e guard append-only anche per domain events in tutti gli overload SaveChanges; preservare guard/evidenze e mapping legacy, senza altri contesti o query SantaClaus.
- [ ] T015 [US1] Creare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Serialization\LetterDomainEventSerializer.cs` con allowlist `children.letter-registered.v1`/SchemaVersion 1, payload primitivi completo e controlli ID/UTC/stream sequence; rifiutare tipi/versioni sconosciuti senza nomi CLR/assembly nel formato persistito.
- [ ] T016 [US1] Implementare T1 e lettura/replay in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterEventStore.cs`, riusando `LetterRecord.cs` e `SubmissionRequestRecord.cs`: richiesta/proiezione/fatto/job nella stessa transazione, hash su childName/childEmail/text originali, PlannedIntegrationEventId persistito una volta, receipt non derivata dai Wishes e recovery per RequestId dopo commit incerto; controllare limite "128 KiB UTF-8" di body/envelope prima della conferma, senza troncamento o dual write.
- [ ] T017 [US1] Rifattorizzare `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterHandler.cs` per il repository T1 e l'aggregato canonico: non costruire V1/V2 pubblico, confermare solo commit noto, clear degli uncommitted events solo dopo commit, recuperare receipt/hash originali nei retry e preservare esiti unknown/rollback/conflict e diagnostica sicura.
- [ ] T018 [US1] Generare tramite `dotnet ef migrations add ChildrenLetterEventStoreAndAnalysisJobs` la migrazione incrementale in `src\Pirloverflow.SaaS.Migrations\Children` e aggiornare `src\Pirloverflow.SaaS.Migrations\Children\ChildrenDbContextModelSnapshot.cs`, usando `src\Pirloverflow.SaaS.Migrations\DesignTime\ChildrenMigrationContextFactory.cs`, MigrationsAssembly centrale e history Children; verificare schema/unicità/FK locali senza hand-written baseline, riscrittura degli eventi, reinserimento o backfill legacy automatico.
- [ ] T019 [US1] Aggiornare `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersEndpoints.cs` per il nuovo handler preservando body/receipt/Problem Details e UUID non vuoto; rendere `Endpoints\LettersV2Endpoints.cs` sempre 410 `structured_submission_retired` con riferimento alla route pubblica e nessun salvataggio/job/evento.
- [ ] T020 [P] [US1] Aggiornare soltanto il messaggio di conferma in `src\Children\Pirloverflow.SaaS.Children.Web\Components\Pages\Letter.razor` per esplicitare l'analisi successiva senza promettere ammissione/consegna; preservare InteractiveServer, form libero, client HTTP e gestione della richiesta pendente.
- [ ] T021 [US1] Separare registrazione persistence/analysis e transport in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs` e aggiornare `src\Children\Pirloverflow.SaaS.Children.WebApi\Program.cs` al repository T1; togliere i dispatcher/replay dal nuovo percorso senza attivare un producer sostitutivo, conservando alias SqlServer e migration history; non effettuare rollout sullo storico finché il gate di cutover T054 non passa.
- [ ] T022 [US1] Eseguire build WebApi/Web e i casi US1 in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Domain\LetterTests.cs`, `IntegrationTests\LettersEndpointContractTests.cs` e `SubmissionPersistenceTests.cs`; verificare riavvio/retry/rollback su fixture posseduta, nessuna dipendenza da AI/broker e conformità SC-001/SC-002/SC-006.

**Checkpoint**: MVP di registrazione verificato. Le letterine restano in Pending;
questo incremento è una demo isolata del salvataggio, non il rilascio del
percorso completo o una promessa di consegna.

## Phase 4: User Story 2 - Interpretare la letterina e predisporre l'evento (Priority: P1)

**Goal**: elaborare il fatto registrato con Microsoft Agent Framework,
registrare un solo V2 quando l'analisi valida identifica desideri, scartare
le letterine senza desideri espliciti e recuperare i guasti tecnici.

**Independent Test**: seminare una registrazione T1 nella fixture e usare
analyzer fake per positivo/vuoto/refusal/errore; controllare esito T3,
immutabilità originali e unico EventId senza avviare SantaClaus o il bridge.

### Tests for User Story 2

- [ ] T023 [P] [US2] Aggiungere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\AnalyzeLetterTests.cs` per desideri espliciti multipli, quantità null/verbatim, occorrenze ripetute, testo inventato/prompt injection, risposta valida vuota, refusal/truncation/cancellation e oversize finale; fake analyzer, nessun Success vuoto dopo errore e nessun evento per Discarded.
- [ ] T024 [P] [US2] Aggiungere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\LetterAnalysisPersistenceTests.cs` con SQL reale per claim concorrenti, lease scaduto/fencing, T3 atomica, commit incerto, stessi ID nei retry, budget/revisione nuova e terminalità Completed/Discarded; nessuna transazione aperta durante la chiamata AI.
- [ ] T025 [P] [US2] Estendere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\IntegrationEventSerializerTests.cs` con fixture CloudEvent V2, dati originali, Wishes non vuoti/ordinali 1..N e trace W3C; verificare CorrelationId=LetterId, CausationId=RequestId e assenza di nuove proprietà wire schemaVersion/metadata AI, senza usare il parser di implementazione SantaClaus.

### Implementation for User Story 2

- [ ] T026 [P] [US2] Creare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configuration\ChildrenAnalysisOptions.cs` e relativo validator: endpoint/deployment/revision non blank, timeout 60 s, lease 120 s con timeout < lease, budget 8 tentativi/ciclo, backoff 5-60 s e idle 1 s; errori espliciti su configurazione/credenziali mancanti, nessun fallback di modello o parser.
- [ ] T027 [US2] Implementare e compilare il percorso typed structured output nelle API effettive della baseline fissata in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Analysis\AgentFrameworkLetterWishAnalyzer.cs`, con Azure OpenAI e schema `specs\003-refactor-children-letters\contracts\wish-analysis.schema.json`; testo sintetico soltanto, no tools/memoria/browsing, cancellation/refusal/truncation espliciti, retry SDK coordinato col scheduler e nessun file spike lasciato nel repository.
- [ ] T028 [P] [US2] Implementare `src\Children\Pirloverflow.SaaS.Children.Application\AnalyzeLetter\WishEvidenceValidator.cs` con "OriginalText verbatim", "OriginalQuantityText nullable verbatim.", "Ordinal da 1 a N" e "Unicità LetterId/Ordinal.": associare occorrenze distinte nell'originale in ordine, non deduplicare solo per testo, richiedere quantità nella stessa evidenza e generare WishId/ordinali nell'applicazione, non nel modello.
- [ ] T029 [US2] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterAnalysisWorkStore.cs`: claim con RowVersion/LeaseId e scadenza, reclaim con token nuovo, T3 condizionale su lease ancora valido e unicità; committare Wishes/V2/Completed insieme o solo Discarded con motivo, mantenendo "EventId PK, LetterId e RequestId unici", "PayloadJson `nvarchar(max)`" e UTC della registrazione pubblica fisso; su esito incerto rileggere DomainEventId/PlannedIntegrationEventId, mai creare nuovi ID.
- [ ] T030 [US2] Implementare `src\Children\Pirloverflow.SaaS.Children.Application\AnalyzeLetter\AnalyzeLetterHandler.cs` per evento registrato -> analyzer -> validazione -> T3, riusando `ChildrenLetterSubmittedV2.cs` e `Serialization\ChildrenIntegrationEventSerializer.cs`; array valido vuoto -> Discarded/no_explicit_wishes senza cancellare cronologia, errori -> retry/Blocked e mai scarto; limite finale "128 KiB UTF-8" -> Blocked/integration_payload_too_large senza troncamento.
- [ ] T031 [US2] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Analysis\LetterAnalysisProcessor.cs` come BackgroundService WebApi, un lavoro alla volta, lease/fencing, timeout/cancellation, retry-after/backoff con jitter nel budget e safe diagnostics; nuova Children:Analysis:Revision riapre solo Blocked con revisione diversa, mai Completed/Discarded, senza nuovi POST o endpoint pubblici di gestione.
- [ ] T032 [US2] Collegare analyzer/handler/processor e opzioni in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs` e `src\Children\Pirloverflow.SaaS.Children.WebApi\Program.cs`; mantenere il POST indipendente dal modello/broker, disabilitare `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT`, logging di input/output e qualunque producer Event Hubs nella WebApi.
- [ ] T033 [US2] Aggiungere una prova provider reale opt-in in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\AgentFrameworkAnalysisTests.cs` con campione sintetico positivo/vuoto e desideri attesi, schema/modello configurati e nessun segreto/prompt in output; distinguere il prerequisito mancante da un gate superato e non rendere i test fake dipendenti dal servizio.
- [ ] T034 [US2] Eseguire build e le prove US2 in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\AnalyzeLetterTests.cs`, `IntegrationTests\LetterAnalysisPersistenceTests.cs` e `AgentFrameworkAnalysisTests.cs` quando opt-in autorizzato; dimostrare esiti terminali, recovery dopo restart/revisione, un solo V2 e SC-003/SC-004/SC-007 senza bridge o SantaClaus.

**Checkpoint**: positivo -> singolo evento SQL V2; vuoto valido -> scarto
tracciato senza evento; errore tecnico -> ripresa senza nuovo invio.

## Phase 5: User Story 3 - Rendere disponibile l'evento e seguire il percorso (Priority: P2)

**Goal**: conservare CES come unico publisher SQL e inoltrare il suo payload
applicativo invariato tramite un adapter di trasporto separato.

**Independent Test**: usare eventi SQL/V2 già registrati o fixture wire,
source CES e target probe dedicati; verificare messaggio invariato,
interruzione/ripresa e checkpoint sicuro senza avviare SantaClaus.

### Tests for User Story 3

- [ ] T035 [P] [US3] Aggiungere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\CesReassemblerTests.cs` per segmenti V2 interlacciati/fuori ordine/duplicati, finalsegment, identità conflittuali, source/table inattesi, schema/eventtype legacy e gruppi incompleti oltre i limiti; nessuna traduzione V1->V2 o dropping silenzioso.
- [ ] T036 [P] [US3] Aggiungere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\StreamingAdapterTests.cs` con fake producer/checkpoint per payload UTF-8 invariato, send fallito, gap contiguo, perdita ownership e crash dopo send prima del checkpoint; riconsegna stesso EventId, mai checkpoint oltre segmenti incompleti o non inoltrati.

### Implementation for User Story 3

- [ ] T037 [US3] Creare con tooling .NET il Worker `src\Children\Pirloverflow.SaaS.Children.StreamingAdapter\Pirloverflow.SaaS.Children.StreamingAdapter.csproj` net11.0 e registrarlo in `Pirloverflow.SaaS.slnx`; riferimenti solo a Children.Infrastructure e ServiceDefaults, nessuna implementazione SantaClaus, nuovo DbContext o secondo AppHost.
- [ ] T038 [P] [US3] Creare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configuration\ChildrenStreamingAdapterOptions.cs` con source/target namespace+hub diversi, consumer group `children-streaming-adapter`, container `children-streaming-adapter-checkpoints`, URI/checkpoint e retry validati; limiti esatti "128 gruppi incompleti per ownership", "16 MiB di dati ricostruiti totali", "timeout reassembly 120 s", nessun fallback live/local e niente credenziali SQL/AI nell'adapter.
- [ ] T039 [US3] Estrarre il reassembler da `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Messaging\LetterSubmittedProbe.cs` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\Ces\CesChangeEventReassembler.cs`, adattandolo a V2 e al database configurato; source/logicalid, segmentindex/finalsegment, duplicati identici/conflittuali, bounded buffer e JSON/CES invalidi espliciti, non riusare la vecchia validazione V1.
- [ ] T040 [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\Ces\CesApplicationEventReader.cs` e riusare/adeguare `Messaging\ChildrenEventPayloadValidator.cs` per INS `com.microsoft.SQL.CES.DML.V1`, `dbo.ChildrenIntegrationEvents`, eventrow.current/PayloadJson e coerenza riga/V2 di ID, UTC e trace; rifiutare proprietà/contratti incompatibili e conservare i byte del payload, senza nuova logica di business.
- [ ] T041 [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\Ces\PartitionForwardingProgress.cs` con prefisso contiguo per partizione, segmenti/gruppi risolti solo dopo send confermato, checkpoint non oltre gap e rilascio buffer dopo checkpoint sicuro; perdita ownership riparte dal checkpoint, nessun payload business persistito in Blob.
- [ ] T042 [P] [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\Ces\EventHubsApplicationEventForwarder.cs` con SDK producer solo nell'adapter, batch capacity e partition key LetterId; inviare UTF-8 originale senza envelope/ID/timestamp nuovi, retry bounded e oversize/fallimenti espliciti, non assumere exactly-once.
- [ ] T043 [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\Ces\ChildrenStreamingAdapterService.cs` con EventProcessorClient, ownership/checkpoint Blob dedicati, reassembly/validator/forwarder/progress e safe diagnostics; poison/gruppi incompleti o conflittuali fermano il percorso senza checkpoint oltre il blocco, shutdown non perde l'ultimo prefisso recuperabile.
- [ ] T044 [US3] Completare `src\Children\Pirloverflow.SaaS.Children.StreamingAdapter\Program.cs` e la registrazione transport separata in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs` con ServiceDefaults/readiness, source Receiver/target Sender/Blob container dedicato; non invocare la registrazione persistence+analysis della WebApi né ricevere SqlServer.
- [ ] T045 [US3] Adeguare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\ChildrenCesReadiness.cs` e `src\Children\Pirloverflow.SaaS.Children.WebApi\Health\ChildrenDatabaseHealthCheck.cs` con risultato tipizzato tramite facility EF della procedura esistente, senza raw ADO.NET; verificare history/CES/destinazione prima dei nuovi INSERT senza bloccare la conferma su disponibilità immediata AI o target, preservando permessi/procedura e log growth observability.
- [ ] T046 [US3] Verificare le API Aspire della baseline e aggiornare `src\Pirloverflow.SaaS.AppHost\apphost.cs` con risorsa `children-streaming-adapter`, source reale `children-letter-submitted-v1`, target `children-letters` e checkpoint dedicato; conservare AddConnectionString SqlServer/SqlServerMigrations con alias SqlServer e privilegi migrations solo nel job, togliere producer/replay binding dalla WebApi, allineare esplicitamente il receiver live esistente senza modificare SantaClaus e senza forzare UseLocalTransports=true o provisioning SQL.
- [ ] T047 [US3] Estendere `tests\Children\Shared\AspireFixture.cs` e `AspireCli.cs` per source/target/Blob reali posseduti, adapter readiness e AI fake/live; aggiornare `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Messaging\LetterSubmittedProbe.cs` a riusare il decoder CES di produzione e aggiungere `ApplicationV2Probe.cs` indipendente per il target, senza checkpoint condivisi con SantaClaus.
- [ ] T048 [P] [US3] Adeguare `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ChangeEventStreamingTests.cs` e `ChangeEventStreamingRecoveryTests.cs` per EF->CES->adapter->target, round-trip Unicode/UTF-8, colonne sotto 1 MiB e max LOB, distribuzione reale dei segmenti, interruzione su sola fixture e replay stesso EventId; gate fallito se reassembly/ownership non recupera il wire reale, mai sostituzione con emulatore.
- [ ] T049 [P] [US3] Aggiornare `tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\LetterSubmissionTests.cs` per invio browser InteractiveServer su `/api/letters`, analisi fake deterministica positiva/vuota, receipt/idempotenza e target V2/scarto; seguire stage/errori correlati senza nome/email/testo completi nella diagnostica.
- [ ] T050 [US3] Eseguire le prove adapter unit/live e browser in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\StreamingAdapterTests.cs`, `IntegrationTests\ChangeEventStreamingRecoveryTests.cs` e `EndToEndTests\LetterSubmissionTests.cs`; dimostrare source/target distinti, send-before-checkpoint, duplicate delivery riconoscibile, recovery entro retention e SC-003/SC-004/SC-005, fermando soltanto i processi/risorse di test posseduti.

**Checkpoint**: percorso completo dimostrabile tramite source e target probe;
consumer SantaClaus invariato e nessun producer concorrente nella WebApi.

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: chiudere soltanto cleanup dipendente, integrazione CI e gate di rilascio.

- [ ] T051 Rimuovere solo codice e riferimenti resi inutilizzati dal nuovo percorso in `src\Children\Pirloverflow.SaaS.Children.Domain\Letter.cs`, `Application\SubmitLetter\SubmitLetterV2Handler.cs`, `Infrastructure\Persistence\ChildrenSubmissionV2Store.cs` e `Infrastructure\Messaging\ChildrenEventHubsDispatcher.cs`/`ChildrenReplayCoordinator.cs`, aggiornando test direttamente dipendenti; preservare tombstone 410, mapping/migrazioni/evidenze legacy e non eliminare tabelle/storico o dipendenze usate altrove.
- [ ] T052 [P] Aggiornare `.github\workflows\children-validation.yml` per build nuovo adapter, test unit/SQL/CES/browser selezionati, formattatori esistenti e secret references di source/target/checkpoint; provider reale opt-in separato, ownership obbligatoria, nessun segreto letterale, upgrade o successo sostitutivo tramite mock per gate live.
- [ ] T053 [P] Aggiornare `specs\003-refactor-children-letters\quickstart.md` con comandi e nomi configurazione effettivamente implementati, prerequisite endpoint/deployment/revision e identità, source/target/container, selettori test e aspettative per tutti gli scenari; documentare che i guasti tecnici non sono scarti e che la demo US1 da sola non prova la consegna.
- [ ] T054 Validare il cutover incrementale in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\StartupReadinessTests.cs` e `ChildrenCesReadinessTests.cs`, con migrazioni centrali in `src\Pirloverflow.SaaS.Migrations\Children` e procedura operativa in `specs\003-refactor-children-letters\quickstart.md`: pending legacy bloccano il rollout, CES configurato prima degli INSERT nuovi, niente reset/recreazione dello stream, UPDATE/DELETE/reinserimento di eventi o backfill non approvato; verificare autorizzazioni e retention solo su risorse della run.
- [ ] T055 Eseguire build dei progetti interessati in `Pirloverflow.SaaS.slnx`, formatter whitespace/style esistenti e suite mirate `tests\Children\Pirloverflow.SaaS.Children.UnitTests`, `Pirloverflow.SaaS.Children.IntegrationTests` e `Pirloverflow.SaaS.Children.EndToEndTests`; verificare copertura FR-001..FR-014/SC-001..SC-007, confini, append-only e assenza di dual publisher; prerequisiti live mancanti restano gate non superati, senza ripetere test già passati salvo modifiche/failure.

## Dependencies & Execution Order

### Phase Dependencies

```text
Phase 1 (T001-T002)
  -> Phase 2 (T003-T007)
  -> US1 (T008-T022)
  -> US2 (T023-T034)
  -> US3 (T035-T050)
  -> Phase 6 (T051-T055)
```

L'ordine rappresenta integrazione e completamento, non un obbligo di
scrivere in sequenza tutti i file. I test/analyzer/bridge possono partire
da contratti e fixture una volta pronti i loro prerequisiti.

### User Story Dependencies

| Storia | Prerequisito di completamento | Verifica indipendente |
|--------|------------------------------|-----------------------|
| US1 P1 | Foundation | POST + SQL/replay, nessun modello/consumer. |
| US2 P1 | Registrazione T1, modello job e serializer privato US1 | Seed T1 + analyzer fake, esiti T3 senza bridge. |
| US3 P2 | Evento pubblico valido US2 per end-to-end | Fixture V2/CES + producer/checkpoint fake; live con source/target probe. |

US2 non cambia la receipt US1; US3 non richiama AI o modifica il contratto.
Non avviare nuove registrazioni in produzione a metà cutover.

### Task Prerequisites and Shared Files

Le righe raggruppano task con prerequisiti comuni; non sono altre checkbox.
Tutti i task di fase 2 dipendono da fase 1; i task iniziali delle storie
dipendono dalla foundation e dalle condizioni riportate qui.

| Task | Prerequisiti diretti / barriera |
|------|-------------------------------|
| T001, T002 | Nessuno; file distinti. |
| T003-T007 | T001 e T002; file distinti tra loro. |
| T008-T010 | T003-T007; scrittura dei casi indipendente per file. |
| T011 | T008; foundation. |
| T012, T013 | T010; foundation; record/mapping distinti tra loro e da T011. |
| T014 | T012, T013. |
| T015 | T011, T012. |
| T016 | T003, T014, T015. |
| T017 | T016. |
| T018 | T014; serializzare generazione EF e qualsiasi successivo cambio di modello. |
| T019 | T009, T017. |
| T020 | T019; file Web distinto dagli interventi DI/migrazione. |
| T021 | T017, T018, T019; nessun altro editor di InfrastructureHelper/Program in parallelo. |
| T022 | T008-T021. |
| T023-T025 | Foundation e contratti stabili US1; possono essere scritti mentre termina US1, senza modificarne i file. |
| T026 | T004, T023-T025; foundation. |
| T027 | T001, T004, T026. |
| T028 | T004, T023; indipendente da provider/EF. |
| T029 | T005, T014, T018, T024, T025. |
| T030 | T027, T028, T029. |
| T031 | T026, T029, T030. |
| T032 | T021, T031; aggiornare DI solo dopo il branch di registrazione US1. |
| T033 | T027, T032; provider live soltanto opt-in. |
| T034 | T022, T023-T033. |
| T035, T036 | Foundation e contratti CES/V2; file distinti, non richiedono provider live. |
| T037 | T001 e foundation; progetto isolato, prima di wiring host. |
| T038 | T035, T036; foundation. |
| T039 | T035; nessun editor concorrente di LetterSubmittedProbe. |
| T040 | T025, T039. |
| T041 | T036, T039. |
| T042 | T036, T038, T040; file distinto da ledger T041. |
| T043 | T038-T042. |
| T044 | T032, T037, T043; stesso InfrastructureHelper, non parallelizzare con T032. |
| T045 | T018, T021; file distinti dal bridge, preservare schema storico. |
| T046 | T032, T044, T045; unico editor AppHost. |
| T047 | T007, T039, T046; unico editor fixture/probe. |
| T048, T049 | T034, T047; suite/file distinti, run live serializzate per fixture ownership. |
| T050 | T034-T049. |
| T051 | T022, T034, T050. |
| T052, T053 | T050 e T051; CI e guida in file distinti. |
| T054 | T018, T045, T050, T053; non modificare quickstart in parallelo con T053. |
| T055 | T051-T054. |

### Parallel Opportunities

- Setup: T001/T002, poi T003-T007 su file indipendenti.
- US1: T008-T010; dopo i rispettivi test, T011/T012/T013;
  dopo T019, T020 può procedere mentre si chiude DI T021.
- US2: T023-T025; T028 è indipendente dal provider T027 e dalla
  persistenza T029 una volta soddisfatti i prerequisiti.
- US3: T035/T036; T041 e T042 dopo T040; T048/T049 possono essere
  scritti in parallelo, ma non usare due run live sullo stesso hub/database.
- Polish: T052/T053 dopo cleanup; T054 attende la guida.

Migrazioni/snapshot, `InfrastructureHelper.cs`, `Program.cs`, AppHost e
fixture condivise hanno un solo editor alla volta. Non usare `[P]` come
autorizzazione a saltare prerequisiti o duplicare risorse condivise.

## Parallel Example: User Story 1

```text
Dopo foundation:
  T008 -> Domain\LetterTests.cs
  T009 -> LettersEndpointContractTests.cs
  T010 -> SubmissionPersistenceTests.cs
Dopo i rispettivi casi:
  T011 -> Domain\Letters\Letter.cs + LetterRegistered.cs
  T012 -> LetterDomainEventRecord.cs + relativa configuration
  T013 -> LetterAnalysisJobRecord.cs + relativa configuration
```

## Parallel Example: User Story 2

```text
Dopo foundation/contratti US1:
  T023 -> Application\AnalyzeLetterTests.cs
  T024 -> LetterAnalysisPersistenceTests.cs
  T025 -> Application\IntegrationEventSerializerTests.cs
Dopo i prerequisiti di ciascun ramo:
  T027 -> AgentFrameworkLetterWishAnalyzer.cs
  T028 -> WishEvidenceValidator.cs
  T029 -> EfLetterAnalysisWorkStore.cs
Join: T030 -> T031 -> T032.
```

## Parallel Example: User Story 3

```text
Dopo foundation/contratti:
  T035 -> CesReassemblerTests.cs
  T036 -> StreamingAdapterTests.cs
Dopo T039/T040 e prerequisiti di forwarding:
  T041 -> PartitionForwardingProgress.cs
  T042 -> EventHubsApplicationEventForwarder.cs
Join: T043 -> T044 -> T046 -> T047.
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Completare setup/foundation e T008-T022.
2. Dimostrare registrazione, riavvio/retry e errori senza dipendere dal modello.
3. Non dichiarare l'analisi o la consegna completa: il job resta Pending.
4. Non fare rollout a produzione finché cutover e storie successive non passano.

### Incremental Delivery

1. US1 rende durevoli originali e lavoro.
2. US2 produce un V2 valido o scarto dopo AI, senza cambiare conferma/originali.
3. US3 rende disponibile il V2 originale su target Event Hubs via CES/adapter.
4. Cleanup/CI/quickstart e gate finale chiudono il refactor senza nuovi
   moduli, consumer SantaClaus o backfill automatici.

### Traceability

| Requisiti / risultati | Task di implementazione e verifica |
|-----------------------|------------------------------------|
| FR-001, FR-002, FR-004; SC-006 | T009, T011, T017, T019, T020, T022, T049 |
| FR-003, FR-005; SC-001, SC-002 | T008, T010-T018, T022 |
| FR-006, FR-007; SC-003 | T023, T025-T030, T033, T034, T040, T048 |
| FR-008, FR-009; SC-004 | T024, T029-T034, T036, T041-T043, T048, T050 |
| FR-010; SC-003, SC-004 | T035-T050, T054 |
| FR-011 | T002, T037, T044, T046, T047, T051, T055 |
| FR-012; SC-005 | T006, T017, T031, T032, T043, T045, T049, T050 |
| FR-013 | T009, T016, T023, T030, T042, T048 |
| FR-014; SC-007 | T023, T024, T029, T030, T034, T049 |

## Notes

Nessuna task equivale a implementazione già completata. Mantenerle non
selezionate fino a risultati verificati e persistenti. I prerequisite
live mancanti sono blocchi da riportare, non prove passate con fallback.
Non alterare dati/storico o processi che non appartengono alla run.
