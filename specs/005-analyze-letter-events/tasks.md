---
description: "Task essenziali per la demo di analisi delle letterine"
---

# Tasks: analisi delle letterine e invio degli eventi

**Input**: `specs\005-analyze-letter-events\plan.md`, `spec.md`,
`data-model.md`, `research.md`, `contracts\` e `quickstart.md`.

**Ambito**: demo con dati sintetici e risorse dedicate inizialmente vuote,
senza migrazione o verifiche di transizione. Non cancellare o alterare
database e risorse esistenti. La costituzione 4.0.0, DB-003b, autorizza
questa eccezione e il best effort solo per la demo 005.

Il fatto è durevole; analisi e invio sono best effort, senza job o outbox
persistiti e senza recupero automatico garantito. I retry di registrazione
possono creare fatti distinti; SantaClaus deduplica le riconsegne.
CES è configurato manualmente prima degli INSERT: non è previsto un
bootstrapper Children per schema o CES. L'inizializzazione dello schema
tramite l'API Muflone è distinta da tale bootstrapper.

## Phase 1: Setup

- [X] T001 Configurare dipendenze e nomi senza segreti per SQL, Event Hubs, checkpoint, AI e Service Bus in `src\Directory.Packages.props` e `src\Children\Pirloverflow.SaaS.Children.WebApi\appsettings.json`; usare `Muflone.Persistence.Sql` 10.4.0 e aggiornare i lockfile se necessario.

## Phase 2: Foundational

- [ ] T002 Completare e verificare la registrazione già predisposta di `AddEventstoreSqlPersistence(builder.Configuration, ensureSchema: true)`, bus e `EventHubParameters` tramite binding della sezione `Muflone:EventHub` in `src\Children\Pirloverflow.SaaS.Children.WebApi\Program.cs` e `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs`; rimuovere soltanto il dispatcher storico, conservare listener e altri hosted service. Verificare in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ChildrenPersistenceModelTests.cs` risoluzione di `IRepository`, inizializzazione schema tramite Muflone, avvio, permessi e readiness su SQL dedicato; non confondere questa inizializzazione con il bootstrapper Children rimosso.
- [ ] T003 Completare e verificare in `src\Pirloverflow.SaaS.AppHost\apphost.cs` le connessioni e i parametri della sezione Muflone, inclusa `Muflone__SqlStore__ConnectionString`, e lo script `src\Pirloverflow.SaaS.AppHost\Set-MufloneSecrets.ps1`, senza segreti nel repository. Non creare bootstrapper, migrazioni o attese Children per CES; mantenere `SqlServerMigrations` e `WaitForCompletion` solo per SantaClaus quando incluso. Aggiornare `tests\Children\Shared\AspireCli.cs`, `tests\Children\Shared\AspireFixture.cs`, `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\AspireCliConfigurationTests.cs` e `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\StartupReadinessTests.cs`: eliminare i parametri bootstrap obsoleti, richiedere le credenziali di migrazione solo per SantaClaus e sovrascrivere esplicitamente tutte le impostazioni Muflone con valori di test isolati, senza ricorrere agli user secrets locali. Prima di ogni avvio live richiedere conferma esplicita di proprietà delle risorse dedicate e predisporre manualmente CES sulla tabella Muflone con identità e permessi appropriati, senza publisher applicativo parallelo.

**Avanzamento T002–T003**: binding DI, configurazione delle fixture e
controlli architetturali verificati localmente; restano aperte le prove su
SQL dedicato e la readiness live. Nel database configurato, un controllo
in sola lettura ha rilevato le tabelle Muflone e CES abilitato su
`dbo.EventStore`, con destinazione Event Hub coerente con la configurazione
Muflone. Un evento sintetico è stato salvato e riletto tramite `IRepository`
sullo store configurato; l'utente ne ha confermato la ricezione su Event Hubs.
Restano da verificare la readiness dell'AppHost e i casi live previsti,
inclusi permessi e inizializzazione dello schema.

## Phase 3: User Story 1 — registrare una letterina (P1, MVP)

**Obiettivo**: registrare il fatto e confermare solo il commit durevole.

**Test indipendente**: inviare dati sintetici, verificare la receipt e
ritrovare il fatto dopo riavvio; un retry può creare un altro fatto.

- [ ] T004 [P] [US1] Aggiornare `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Domain\LetterTests.cs` e `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\LettersEndpointContractTests.cs` per validazione, risposte HTTP, commit incerto, persistenza SQL dopo riavvio e otto retry concorrenti; verificare che ogni receipt corrisponda a un fatto, senza richiedere deduplicazione.
- [X] T005 [US1] Allineare `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\RegisterLetter.cs`, `RegisterLetterHandler.cs` e `LetterRegistered.cs` al fatto append-only in `specs\005-analyze-letter-events\data-model.md`, usando il repository Muflone: «Nome e testo non sono vuoti, email è valida»; preservare identità, correlazione, testo originale e data UTC.
- [ ] T006 [US1] Aggiornare `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterHandler.cs`, `SubmissionResult.cs` e `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersEndpoints.cs` secondo `specs\005-analyze-letter-events\contracts\http.md`: body massimo «128 KiB», receipt solo dopo commit noto, esito `unknown` per commit incerto e chiave di sola correlazione; verificare prima del commit in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\` che colonne serializzate e messaggio CES non superino i limiti reali, incluso 1 MB per colonna, senza troncamenti.
- [ ] T007 [US1] Aggiornare `src\Children\Pirloverflow.SaaS.Children.Web\` per presentare receipt ed esito incerto senza promettere analisi, consegna o deduplicazione dei retry.

**Avanzamento US1**: il fatto è stato verificato localmente anche tramite
serializzazione e ricostruzione Muflone. L'endpoint distingue un errore
del repository con esito incerto tramite `503`, rifiuta i body troppo
grandi anche chunked e ripristina la risposta `410` per la route dismessa.
Prima del salvataggio un controllo usa la serializzazione Muflone e limita
ciascuna colonna evento a 200 KiB; ciò non certifica il limite del messaggio
CES o la ricomposizione dei segmenti.
La UI avvisa del possibile duplicato e non garantisce analisi o consegna.
Restano aperte le prove SQL dopo riavvio e retry concorrenti, la verifica
dei limiti effettivi delle colonne e dei messaggi CES e la prova della UI.

## Phase 4: User Story 2 — analizzare e consegnare a SantaClaus (P1)

**Obiettivo**: analizzare il fatto best effort e inviare V3 a SantaClaus.

**Test indipendente**: elaborare un fatto sintetico con analyzer
deterministico e ricevere un V3 valido; verificare scarto, errore e
deduplicazione del consumer senza usare il form.

- [ ] T008 [P] [US2] Aggiornare `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\`, `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\ChildrenSubmissionContractTests.cs` e `tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\` per desideri verbatim, esito vuoto, output invalido, timeout, V3, riconsegna identica e conflitto; verificare commit prima del complete e nessun secondo effetto.
- [ ] T009 [US2] Implementare il gestore `LetterRegistered` e l'analyzer Microsoft Agent Framework in `src\Children\Pirloverflow.SaaS.Children.Application\` e `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Analysis\`, collegandoli a `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\ChildrenDomainEventBus.cs`: «Ogni desiderio e l'eventuale quantità devono essere non vuoti e verificabili verbatim nel testo originale, in ordine e senza occorrenze inventate»; distinguere scarto, errore, refusal e timeout senza job persistito o contenuti sensibili nei log.
- [ ] T010 [US2] Pubblicare `ChildrenLetterSubmittedIntegrationEvent` tramite `IEventBus` del transport Azure Muflone: `MessageId` e data dal fatto, `WishId` UUIDv5 dall'evento e ordinale; `wishes` non vuoto, ordinali contigui, limiti espliciti e diagnostica safe, senza outbox. Verificare l'invio live sull'entità dedicata.
- [ ] T011 [US2] Sostituire il consumer SantaClaus con un `IntegrationEventHandlerAsync` Muflone per l'evento condiviso; configurare entità e accessi dedicati, riusare inbox SantaClaus, verificare commit e riconsegne e valutare la sicurezza del deserializer Muflone.

**Avanzamento US2**: implementati analyzer Agent Framework, verifica verbatim,
invio V3 tramite EventBus Muflone e ricezione Service Bus precedente, con
test locali. Il consumer precedente non è compatibile col nuovo evento e
deve essere sostituito. Non è stato eseguito il percorso live; la
credenziale consumer separata e la compatibilità del listener CES restano
da verificare. Il sorgente del listener Muflone esaminato non ricompone
i segmenti e scrive i messaggi delle eccezioni su console: il rilascio è
bloccato finché questi aspetti non sono risolti o verificati in sicurezza.
I task restano aperti fino alle prove richieste.

## Phase 5: User Story 3 — osservare il percorso (P2)

**Obiettivo**: distinguere registrazione, diffusione, analisi e consegna,
senza promettere recupero automatico.

**Test indipendente**: provocare errori su risorse dedicate e verificare
fatto durevole e diagnostica sicura; CES disabilitato non ripubblica i fatti.

- [ ] T012 [P] [US3] Aggiungere prove in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\CesPipelineTests.cs` e `tests\Children\Pirloverflow.SaaS.Children.UnitTests\DiagnosticsTests.cs` per errori rilevati e log privi di testo, email e credenziali; su risorse isolate verificare con Azure SQL/CES/Event Hubs reali envelope, identità, contenuto, segmenti, limiti e interruzione CES, inclusa assenza di diffusione retroattiva. SQL Server Linux non certifica CES.
- [ ] T013 [US3] Implementare diagnostica e health check in `src\Children\Pirloverflow.SaaS.Children.WebApi\Health\` e `src\Children\Pirloverflow.SaaS.Children.Infrastructure\` per stato CES, diffusione, crescita del transaction log, analisi e invio, con correlazione e senza contenuti sensibili; verificare compatibilità e logging del listener Muflone, bloccando il rilascio se envelope o segmenti non sono supportati.

## Phase 6: Polish & cross-cutting

- [ ] T014 Eseguire i controlli architetturali in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Architecture\ProjectReferencesTests.cs` e le verifiche di `specs\005-analyze-letter-events\quickstart.md`, incluse prove SQL, CES, Service Bus e AI sintetica; segnalare separatamente i gate live non eseguiti e non dichiarare funzionante un percorso non verificato.

## Dependencies & Execution Order

1. T001 precede T002; T003 segue T002. La configurazione manuale di CES
   precede i nuovi INSERT delle prove live; la fixture deve isolare tutte le
   impostazioni Muflone prima di qualsiasi avvio su Azure.
2. US1: T004 definisce le prove; T005 precede T006, poi T007. MVP dopo
   il superamento delle prove US1, indipendentemente da AI e SantaClaus.
3. US2: T008 definisce le prove; T009 dipende dal contratto del fatto T005,
   T010 segue T009, T011 segue T010 e integra il trasporto.
4. US3: T012 definisce le prove; T013 segue T003 e gli handler US2.
   La verifica live dipende dalle risorse reali e dalle fasi interessate.
5. T014 segue le storie e riporta gli eventuali gate bloccati.

## Parallel Examples

- **US1**: T004 può essere preparato in parallelo alle prove T008 e T012,
  che usano file distinti, dopo la foundation.
- **US2**: T008 può essere preparato in parallelo a T004 e T012.
- **US3**: T012 può essere preparato in parallelo a T004 e T008; T013
  attende l'integrazione degli handler per evitare modifiche concorrenti.

## Implementation Strategy

1. **MVP**: setup, foundation e US1; dimostrare la sola registrazione durevole.
2. **Incremento**: US2 completa il percorso fino a SantaClaus.
3. **Completamento**: US3 e gate cross-cutting; i servizi live non disponibili
   restano esplicitamente non verificati.
