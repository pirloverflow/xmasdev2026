# Tasks: Children - Invio delle letterine

## Revisione binding SQL - 2026-11-25

Su richiesta del maintainer, RD-013 ora richiede `AddConnectionString`
invece di `AddAzureSqlServer`/`AsExisting`. T059, T064 e T066 sono riaperti
per adeguare prerequisiti, AppHost, fixture e verifiche al nuovo requisito:
il precedente completamento non certifica questo binding. L'adeguamento e'
tracciato dalle checkbox della revisione esecutiva qui sotto. Restano
invariati database Azure SQL reale, CES, alias `SqlServer`, separazione
runtime/migrations e controlli di ownership.

## Revisione esecutiva CES - 2026-11-19

**Autorita'**: il piano e le decisioni RD-009-RD-013 aggiornati prevalgono
sul precedente elenco riportato sotto come storico.
T001-T032 mantengono lo stato completato del lavoro originario, ma non
certificano il nuovo flusso. **T033-T058 sono sostituiti integralmente da
T059-T070 e non devono essere eseguiti secondo le vecchie descrizioni**,
incluse le vecchie dipendenze ed esempi paralleli. Non implementare
publisher Service Bus, dispatcher/lease outbox o worker SantaClaus.

Le seguenti sono le sole checkbox aperte esecutive della revisione.
Prima scrivere i test mirati e verificarne il fallimento significativo;
non dichiarare conclusa l'integrazione usando soltanto mock o emulatori.

- [X] T059 Verificare i prerequisiti RD-009/RD-010/RD-013 in `specs\002-children-letter-submission\quickstart.md`: Azure SQL Database ed Event Hubs Standard reali dedicati alla run e gia' predisposti, subscription/tenant attivi, database `saas`, endpoint pubblico, managed identity SQL con Data Sender e probe con Data Receiver, principal migration distinto dal runtime, connessioni esterne `SqlServer`/`SqlServerMigrations` per `AddConnectionString` e ownership risorse. Nome risorsa Azure del server e resource group non sono input del binding SQL AppHost. Fallire esplicitamente se mancanti i prerequisiti; nessun provisioning automatico o fallback locale.
- [X] T060 Aggiornare le dipendenze in `src\Directory.Packages.props` e nei `.csproj` interessati: rimuovere Azure.Messaging.ServiceBus e integrazioni hosting Azure.ServiceBus/Azure.Sql se inutilizzate; aggiungere Azure.Messaging.EventHubs 5.12.2 solo a IntegrationTests/probe. In `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Architecture\ProjectReferencesTests.cs` verificare assenza di producer/dispatcher/worker, indipendenza dei contratti e invariati confini Children/SantaClaus.
- [X] T061 Adeguare `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ISubmissionStore.cs`, `SubmitLetter\SubmitLetterHandler.cs` e `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfSubmissionStore.cs` al commit di tre righe (letterina, richiesta, evento), senza delivery Pending; conservare idempotenza, confronto ordinale, conflitto, esito ignoto e limite applicativo 131072 byte. Aggiornare i test unitari/integrativi esistenti, inclusi quelli di rollback e richieste concorrenti.
- [X] T062 Aggiornare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\IntegrationEventRecord.cs`, `Configurations\IntegrationEventConfiguration.cs` e `ChildrenDbContext.cs` per PayloadJson nvarchar(max), mai tipo SQL json; rimuovere tipi/configurazione/DbSet OutboxDelivery. Generare una nuova migration e snapshot nel progetto `src\Pirloverflow.SaaS.Migrations`, senza riscrivere la baseline: round-trip UTF-8 senza cambi di contenuto/ID e cutover bloccato in presenza di storico da trasferire, come RD-011. Non cancellare eventi o delivery pendenti per far riuscire il cutover.
- [X] T063 Configurare e verificare CES nella pipeline EF di `src\Pirloverflow.SaaS.Migrations` e nel controllo readiness `src\Children\Pirloverflow.SaaS.Children.WebApi`: recovery FULL, master key protetta, credential Managed Identity, stream group JSON con destination type AzureEventHubs, endpoint pubblico :9093, max_message_size_kb=256, partition scheme Table, sola dbo.ChildrenIntegrationEvents iscritta prima degli insert. Configurazione idempotente tramite API EF, principal privilegiato separato e nessun SQL/segreto manuale nei sorgenti. CES assente blocca l'invio; un guasto di consegna temporaneo con CES configurato non equivale a schema mancante.
- [X] T064 Aggiornare il solo binding SQL in `src\Pirloverflow.SaaS.AppHost\apphost.cs`: usare esclusivamente `AddConnectionString("SqlServer")` e `AddConnectionString("SqlServerMigrations")` verso `saas`, con `WithReference(..., "SqlServer")` rispettivamente per WebApi e risorsa migrazioni. Rimuovere `AddAzureSqlServer`, `AsExisting`, `AddDatabase` SQL, i parametri `existingSqlServerName`/`existingSqlServerResourceGroup` e la dipendenza hosting Azure.Sql se inutilizzata. In `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Architecture\ProjectReferencesTests.cs` verificare registrazione, alias, isolamento della connessione privilegiata, assenza di connessioni SQL in Web e delle vecchie registrazioni/parametri SQL. Conservare host, trasporti e service discovery degli altri flussi esistenti, readiness e attesa della pipeline migration/configurazione; non avviare o modificare risorse Azure.
- [X] T065 Completare in `tests\Children\Pirloverflow.SaaS.Children.UnitTests`, `IntegrationTests` ed `EndToEndTests` i casi US2 gia' previsti: validazione/Problem Details, 400/409/413/415/503/500, concorrenza, rollback, commit ambiguo, retry e sessionStorage dopo refresh; nuovo invio distinto. Misurare i 131072/131073 byte del solo JSON applicativo, con Unicode/escaping. Correggere solo il percorso della feature, senza aggiungere endpoint pubblici di fault injection.
- [X] T066 Adeguare `tests\Children\Shared\AspireFixture.cs` e `AspireCli.cs` al binding RD-013: mappare le connessioni runtime/migrations su `ConnectionStrings__SqlServer`/`ConnectionStrings__SqlServerMigrations`, senza richiedere o inoltrare i vecchi parametri SQL server/resource group; tenere la connessione probe nel solo processo di test. Coprire configurazione mancante con errore esplicito, avvio senza i vecchi parametri, alias `SqlServer` e separazione dei privilegi. Conservare verifiche Azure/ownership, risorse dedicate e preesistenti, snapshot senza segreti, istanza AppHost propria, timeout, readiness e cleanup dei soli elementi posseduti. Preservare `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Messaging\LetterSubmittedProbe.cs` sul consumer group children-probe: ricezione CES JSON reale, reassembly logicalid/segmentindex/finalsegment anche fuori ordine/duplicato, errore su incompleti o sorgente/operazione/schema non validi, estrazione PayloadJson e deduplica EventId test-side senza dati Children o stato SantaClaus.
- [ ] T067 Verificare US3 con `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ChangeEventStreamingTests.cs`: commit -> CES -> hub reale, nessun evento su rollback, tre righe e un evento logico per retry, contenuto originale/identificatori/correlazione invariati, payload oltre 65536 byte e al limite 128 KiB senza troncamento. Coprire segmentazione col parser di test e certificare formato wire/decodifica con almeno una cattura CES reale. Non pubblicare manualmente un JSON all'hub come sostituto del percorso SQL.
- [ ] T068 Verificare recupero CES in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\ChangeEventStreamingRecoveryTests.cs`: interrompere/ripristinare esclusivamente il grant SQL -> hub della fixture dedicata, aspettando propagazione RBAC e ripristinandolo anche su fallimento; commit durante guasto, ripresa senza nuovo POST e riavvio WebApi prima della ricezione. Monitorare spazio log e timeout senza disabilitare CES o ricreare stream. Replay dal medesimo offset prova due elaborazioni/un effetto probe; documentare retention finita, senza certificare l'idempotenza del futuro worker.
- [X] T069 Completare US4 nei file `Application\Diagnostics\SubmissionDiagnostics.cs`, `Infrastructure\Diagnostics\DeliveryDiagnostics.cs` e `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionDiagnosticsTests.cs`: distinguere ricezione HTTP, commit, diagnostica CES e ricezione probe mediante RequestId/LetterId/EventId; niente span publisher inventati, stato Published/Blocked applicativo, payload, dati utente o segreti nei log. Aggiornare la guida del presentatore in `specs\002-children-letter-submission\quickstart.md`.
- [ ] T070 Allineare `.github\workflows\children-validation.yml`, `README.md` e `specs\002-children-letter-submission\quickstart.md` ai prerequisiti Azure, senza container Linux come prova CES o credenziali nei sorgenti. Eseguire build/format e i tre progetti di test su risorse dedicate, documentare SC-001-SC-008 e gli esiti reali; infrastruttura indisponibile fallisce, non diventa skip/successo. Arrestare solo l'AppHost proprio, non eliminare risorse Azure preesistenti; segnalare che lo stop non interrompe la fatturazione.

**Dipendenze**: T059 -> T063/T066; T060 -> T061/T066;
T061 -> T062 -> T063 -> T064; T061/T064 -> T065;
T064/T066 -> T067 -> T068; T065/T068 -> T069 -> T070.
T060 e T059 sono indipendenti. Per la revisione binding SQL, T059 precede
T064 e T066; T064/T066 precedono T067 e T070. Non rieseguire i task gia'
completati senza necessita'. Non parallelizzare modifiche agli stessi file.
Il cutover e la configurazione CES precedono sempre l'apertura degli invii.

**Tracciabilita'**: US1/FR-001-FR-004 -> T061-T064/T067;
US2/FR-005/FR-010-FR-012/FR-015 -> T065;
US3/FR-006-FR-009 -> T066-T068;
US4/FR-013-FR-014 -> T069; SC-001-SC-008 -> T070.
Nessun task crea progetti, checkpoint o handler nel bounded context SantaClaus.

**Verifica live**: al 2026-11-25 l'ambiente corrente non contiene le
connessioni/credenziali Azure richieste. Restano aperti T067, T068 e T070
finche' il percorso CES reale, l'interruzione/ripristino RBAC e la matrice
SC-001-SC-008 non sono eseguiti e registrati su risorse dedicate.

---

## Storico del piano precedente - non esecutivo

**Input**: `specs\002-children-letter-submission\` - spec.md, plan.md, research.md, data-model.md, contracts e quickstart.md.
**Prerequisiti**: `.specify\memory\constitution.md` e `.specify\memory\domain\children-domain-carrier.md`; decisioni RD-001-RD-008 del piano.
**Tests**: Inclusi per le verifiche esplicitamente richieste dal carrier richiamato nella spec e dettagliate nel piano. Scrivere i test di ciascuna storia prima della relativa implementazione e verificarne il fallimento significativo, non soltanto un errore di compilazione.
**Organizzazione**: Setup e fondazioni condivise, poi US1/US2 P1 e US3/US4 P2. Le storie successive estendono lo stesso percorso, senza duplicare la registrazione.

## Formato e percorsi

- Ogni attivita usa `- [ ] Tnnn [P?] [USn?] Descrizione con percorso`.
- `[P]` identifica lavoro su file distinti eseguibile dopo i prerequisiti espliciti; non autorizza a ignorare dipendenze o checkpoint.
- I percorsi sono relativi alla root e usano separatori Windows. I nomi completi dei progetti sono intenzionali.
- Nessun task implementa SantaClaus, lettura operativa, approvazione, produzione, account, AI o deployment cloud.

## Vincoli di esecuzione

La constitution prevale sulle memorie precedenti: SQL Server 2025, solo EF Core, schema condiviso `dbo`, un `ChildrenDbContext` proprietario in Infrastructure e migrazioni centralizzate. HTTP e' consentito fra Web e WebApi dello stesso modulo; l'integrazione con SantaClaus e' esclusivamente a eventi indipendenti.

Conservare l'AppHost file-based e SDK Aspire 13.6.5. RD-002 autorizza SQL Server 2022 soltanto come dipendenza privata dell'emulatore Service Bus. Non introdurre event sourcing, altri store, un Worker o un altro AppHost nella solution. Non modificare la constitution o completarne la data di ratifica.

Usare esclusivamente fixture sintetiche, senza credenziali nei sorgenti. Non imporre lunghezze arbitrarie ai campi, policy sui desideri o una regex che pretenda di certificare un nome fittizio. Il limite approvato riguarda il JSON UTF-8 dell'intero evento: 131072 byte.

## Phase 1: Setup (Shared Infrastructure)

**Scopo**: Rendere buildable la struttura approvata, senza aggiungere logica applicativa.

- [X] T001 Fissare SDK .NET 11.0.100 in `global.json`, `net11.0`, nullable e implicit usings in `src\Directory.Build.props`; creare `tests\Directory.Build.props` importando le proprieta comuni e la gestione pacchetti di `src\Directory.Packages.props`.
- [X] T002 Configurare Central Package Management in `src\Directory.Packages.props` con le sole dipendenze necessarie e le versioni esatte di research.md: Muflone 10.2.2, EF Core SqlServer/Design 11.0.0, Azure.Messaging.ServiceBus 7.21.0, integrazioni Aspire Azure.Sql/Azure.ServiceBus 13.6.5 e EntityFrameworkCore 13.6.5-preview.1.26559.7 (solo AppHost), ServiceDiscovery/Http.Resilience 10.11.0, OpenTelemetry Hosting/Exporter/Runtime 1.20.1 e AspNetCore/Http 1.20.2, xunit 2.9.3, runner 3.1.5, Test SDK 18.11.1 e Playwright 1.64.1; Design e runner privati di sviluppo.
- [X] T003 Generare i progetti Web Interactive Server, WebApi Minimal API, Contracts, Domain, Application e Infrastructure sotto `src\Children\Pirloverflow.SaaS.Children.*`, il progetto `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\Pirloverflow.SaaS.Children.IntegrationEvents.csproj`, `src\Pirloverflow.SaaS.ServiceDefaults\Pirloverflow.SaaS.ServiceDefaults.csproj` e `src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj`; registrarli in `Pirloverflow.SaaS.slnx` rispettando la matrice del carrier, con migrazioni nella cartella solution `/80 Infrastructure`, senza versioni locali nei PackageReference.
- [X] T004 [P] Creare il manifest `.config\dotnet-tools.json` con `dotnet-ef` 11.0.0 e aggiornare `.gitignore` per escludere output, risultati Playwright, snapshot temporanei di test, segreti e stato runtime, senza ignorare migrazioni o contratti.
- [X] T005 Creare e registrare in `Pirloverflow.SaaS.slnx` i progetti `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Pirloverflow.SaaS.Children.UnitTests.csproj`, `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Pirloverflow.SaaS.Children.IntegrationTests.csproj` e `tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\Pirloverflow.SaaS.Children.EndToEndTests.csproj`; UnitTests non referenzia Infrastructure, IntegrationTests usa infrastruttura reale ed EndToEndTests usa Microsoft.Playwright senza DistributedApplicationTestingBuilder.

**Checkpoint**: Solution e tool locale ripristinabili; nessun host aggiuntivo oltre a Web e WebApi.

## Phase 2: Foundational (Blocking Prerequisites)

**Scopo**: Contratti, persistenza e supporto di test condivisi. Completare questa fase prima delle storie.

- [X] T006 [P] Scrivere i controlli in `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Architecture\ProjectReferencesTests.cs` leggendo `.csproj`, props e AppHost senza caricare Infrastructure: verificare la matrice del carrier, Web limitato a Contracts/ServiceDefaults, Domain limitato a Muflone/base .NET senza EF/SqlClient, contratti indipendenti, nessun riferimento SantaClaus, nessun altro ORM/provider applicativo, nessun ciclo Infrastructure-Migrations e nessuna migrazione EventStoreContext.
- [X] T007 [P] Implementare registrazione comune in `src\Pirloverflow.SaaS.ServiceDefaults\Extensions.cs` con service discovery, HttpClient resiliente, health endpoint `/health` e `/alive`, OpenTelemetry HTTP/ASP.NET Core/runtime e OTLP; disabilitare retry automatici dei metodi HTTP non sicuri e non abilitare logging di body o header riservati.
- [X] T008 [P] Definire `src\Children\Pirloverflow.SaaS.Children.Contracts\SubmitLetterRequest.cs`, `SubmissionReceipt.cs` e `SubmissionProblem.cs` secondo `specs\002-children-letter-submission\contracts\http-api.openapi.yaml`: richiesta con soli childName/childEmail/text obbligatori, receipt requestId/letterId/submittedAt/status=`submitted`, Problem Details con type/title/status/code/traceId/outcome ed errors/requestId opzionali; nessun tipo di dominio.
- [X] T009 [P] Definire il solo DTO indipendente `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV1.cs` secondo `specs\002-children-letter-submission\contracts\integration-event.schema.json`, con envelope completo, data originale, type=`children.letter-submitted.v1`, schemaVersion=1, correlationId=letterId e causationId=requestId, senza dipendenze Muflone/EF/trasporto.
- [X] T010 Definire le porte e gli esiti in `src\Children\Pirloverflow.SaaS.Children.Application\Abstractions\ISubmissionStore.cs`, `IIntegrationEventSerializer.cs` e `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmissionResult.cs`: ricerca per richiesta, commit atomico delle quattro righe, distinzione nuova registrazione/replay/conflitto/rollback certo/esito ignoto e identificatori stabili dell'operazione; clock iniettabile tramite TimeProvider e nessun DbContext nei contratti.
- [X] T011 Definire i tipi di persistenza separati dal dominio in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\LetterRecord.cs`, `SubmissionRequestRecord.cs`, `IntegrationEventRecord.cs` e `OutboxDeliveryRecord.cs`, mantenendo evento append-only e delivery mutabile separati; non persistere richieste fallite o Pending in transazioni autonome.
- [X] T012 [P] Mappare `dbo.ChildrenLetters` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\LetterConfiguration.cs`: LetterId uniqueidentifier "PK"; ChildName, ChildEmail e OriginalText nvarchar(max) "NOT NULL"; SubmittedAtUtc datetimeoffset "NOT NULL, offset UTC"; AggregateVersion int "NOT NULL, valore iniziale 1"; nessun indice unico per nome/email/testo e nessun limite arbitrario di lunghezza.
- [X] T013 [P] Mappare `dbo.ChildrenSubmissionRequests` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\SubmissionRequestConfiguration.cs`: RequestId uniqueidentifier "PK, valore di `Idempotency-Key`" e LetterId uniqueidentifier "UNIQUE, FK a ChildrenLetters"; usare `DeleteBehavior.NoAction`, nessuna scadenza/pulizia delle chiavi e ricavare receipt dalla letterina senza duplicarne lo stato.
- [X] T014 [P] Mappare `dbo.ChildrenIntegrationEvents` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\IntegrationEventConfiguration.cs`: EventId uniqueidentifier "PK"; LetterId "UNIQUE, FK a ChildrenLetters"; RequestId "UNIQUE, FK a ChildrenSubmissionRequests"; EventType nvarchar(128) "`children.letter-submitted.v1`"; OccurredAtUtc datetimeoffset "Stesso istante di SubmittedAtUtc"; PayloadUtf8 varbinary(max) "JSON completo, massimo 131072 byte"; TraceParent nvarchar(256), nullable "Contesto W3C validato; mai header arbitrari"; TraceState nvarchar(512), nullable "Contesto W3C valido, se presente"; tutte le FK con `DeleteBehavior.NoAction`.
- [X] T015 [P] Mappare `dbo.ChildrenOutboxDeliveries` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Configurations\OutboxDeliveryConfiguration.cs`: EventId uniqueidentifier "PK e FK a ChildrenIntegrationEvents"; State nvarchar(16) "Pending, InFlight, Published oppure Blocked"; AttemptCount bigint "Iniziale 0"; NextAttemptAtUtc datetimeoffset "Istante del prossimo tentativo"; LeaseId uniqueidentifier, nullable "Proprietario dell'attuale tentativo"; LeaseUntilUtc datetimeoffset, nullable "Scadenza rivendicazione"; PublishedAtUtc datetimeoffset, nullable "Solo dopo acknowledgement del broker"; LastErrorCode nvarchar(128), nullable "Codice safe, non messaggio eccezione/payload"; RowVersion rowversion "Token di concorrenza EF"; indice State/NextAttemptAtUtc e FK `DeleteBehavior.NoAction`.
- [X] T016 Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\ChildrenDbContext.cs` applicando le configurazioni, schema predefinito `dbo` e rifiuto esplicito di UPDATE/DELETE degli eventi nei percorsi SaveChanges sincroni/asincroni; registrare factory EF, provider SQL Server, history `dbo.__EFMigrationsHistory_Children` e `MigrationsAssembly("Pirloverflow.SaaS.Migrations")` in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs`, leggendo solo la connessione `SqlServer` dalla configurazione.
- [X] T017 Implementare il supporto condiviso in `tests\Children\Shared\AspireFixture.cs` e `AspireCli.cs`, collegandolo nei due `.csproj` IntegrationTests/EndToEndTests: snapshot temporaneo buildable dei soli sorgenti/configurazioni necessari senza segreti o runtime state, percorso AppHost distinto, volume SQL univoco, porte dinamiche, CLI `--isolated`, URL da `aspire describe`, readiness/timeout e cleanup solo di istanza e risorse possedute; dipendenze indisponibili devono fallire, non saltare il test. La fixture diventa eseguibile dopo T032.

**Checkpoint**: Contratti e ownership definiti; mapping completo e supporto test pronto. Nessuna migration in Infrastructure e nessun provider EF InMemory.

## Phase 3: User Story 1 - Compilare e inviare una letterina (Priority: P1) - MVP

**Goal**: Accesso pubblico `/letterina`, invio HTTP, registrazione atomica e conferma durevole con riferimento stabile, senza promesse su approvazione o produzione.

**Independent Test**: Da browser senza login inviare nome/email/testo sintetici; verificare receipt e quattro righe correlate su SQL Server 2025. Riavviare l'host e ripetere la richiesta conservata: riferimento, istante e contenuto rimangono invariati. Il broker puo' essere indisponibile senza impedire la registrazione.

### Tests for User Story 1

- [X] T018 [P] [US1] Scrivere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Domain\LetterTests.cs` per Submit Muflone, preservazione Unicode/spazi, rifiuto invarianti invalidi, Version=1 e reidratazione snapshot senza eventi pendenti o incremento versione; verificare che la pulizia eventi avvenga soltanto dopo commit riuscito.
- [X] T019 [P] [US1] Scrivere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\SubmitLetterTests.cs` con store fake, TimeProvider e identificatori controllati: receipt solo dopo commit, una sola operazione atomica con evento e Pending, contenuto originale ed evento pubblico distinto da quello interno.
- [X] T020 [P] [US1] Scrivere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionPersistenceTests.cs` con SQL 2025 reale e HTTP: 201 iniziale, 200 replay con body identico e senza Location, quattro righe correlate, contenuto/istante conservati dopo riavvio, schema `dbo`, migration history dedicata e nessun evento pubblicabile dopo rollback.
- [X] T021 [P] [US1] Scrivere `tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\LetterSubmissionTests.cs` con Playwright e fixture: form Interactive Server pubblico, avviso dati sintetici, POST effettivo Web-WebApi, invio disabilitato durante Sending, conferma con riferimento senza approvazione/produzione, nessuna dipendenza SantaClaus.

### Implementation for User Story 1

- [X] T022 [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Domain\Letters\LetterId.cs`, `Letter.cs` e `LetterSubmitted.cs` con `Muflone.Core.AggregateRoot`, DomainId, `Register<T>`/`RaiseEvent` e factory snapshot senza eventi: Id "UUID rappresentato in formato `D`; stabile"; ChildName "Obbligatoria, non solo whitespace; valore sintetico originale"; ChildEmail "Obbligatoria, email sintatticamente valida; valore sintetico originale"; OriginalText "Obbligatoria, non solo whitespace; nessun trimming/troncamento"; SubmittedAt "Assegnato dal sistema una volta sola"; Version "1 dopo l'unica transizione di invio"; nessuna anagrafica bambino.
- [X] T023 [P] [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\IntegrationEventSerializer.cs` per envelope camelCase chiuso, UUID formato D, UTC con sette cifre frazionarie e Z, metadati a lunghezza fissa e conteggio dei byte UTF-8 dell'intero JSON; restituire gli stessi byte da persistere/pubblicare e rifiutare oltre 131072 prima del commit, senza troncamento.
- [X] T024 [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterHandler.cs`: cercare la richiesta esistente e confrontare ordinalmente i tre valori decodificati prima di nuove validazioni; restituire replay originale o conflitto; per nuova richiesta validare, creare aggregate/evento/delivery e invocare lo store atomico; `IAggregate.ClearUncommittedEvents` solo dopo commit riuscito.
- [X] T025 [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfSubmissionStore.cs` con un solo SaveChangesAsync per letterina/richiesta/evento/delivery, lettura originale senza tracking e confronto ordinale .NET; su violazione pertinente dell'unicita RequestId annullare l'unita e rileggere il vincitore con contesto nuovo, distinguendo replay e conflitto senza trattare altre eccezioni SQL come duplicati.
- [X] T026 [US1] Creare `src\Pirloverflow.SaaS.Migrations\Children\ChildrenDbContextFactory.cs` con stesso provider/configurazione/history runtime e abilitare GenerateRuntimeConfigurationFiles nel `.csproj`; generare tramite dotnet-ef e versionare migration iniziale e snapshot in `src\Pirloverflow.SaaS.Migrations\Children\Migrations\`, usando progetto e startup project Migrations e contesto ChildrenDbContext, senza EnsureCreated o SQL manuale.
- [X] T027 [US1] Implementare POST `/api/letters` in `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersEndpoints.cs` e composizione in `src\Children\Pirloverflow.SaaS.Children.WebApi\Program.cs`: endpoint pubblico, Idempotency-Key UUID obbligatoria, delega ad Application, 201 nuovo/200 replay senza Location; registrare ServiceDefaults e readiness SQL/schema senza applicare migration dall'host o richiedere broker pronto.
- [X] T028 [P] [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Web\Clients\LettersClient.cs` e registrazione in `src\Children\Pirloverflow.SaaS.Children.Web\Program.cs` con ServiceDefaults e base address `https+http://children-webapi`, DTO HTTP e Idempotency-Key; nessuna chiamata diretta ai casi d'uso e nessun retry automatico del POST.
- [X] T029 [P] [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Web\Services\PendingSubmissionStore.cs` e `src\Children\Pirloverflow.SaaS.Children.Web\wwwroot\js\pendingSubmission.js` per conservare in sessionStorage richiesta e payload sintetico prima dell'HTTP e recuperarli nella stessa scheda, senza URL/log; un errore di storage deve essere esplicito e non deve avviare un invio senza stato recuperabile.
- [X] T030 [US1] Implementare `src\Children\Pirloverflow.SaaS.Children.Web\Components\Pages\Letter.razor`, routing e render mode nei file `Components\Routes.razor` e `Program.cs`: `/letterina` Interactive Server, prerender disabilitato soltanto sul form, campi nome/email/testo, avviso synthetic-only, stati Editing/Sending/Confirmed, blocco doppio click e azione esplicita "Nuova letterina" con nuova chiave, senza login.
- [X] T031 [US1] Implementare controllo schema e test di avvio in `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\StartupReadinessTests.cs`: migrazione riuscita abilita l'invio, migrazione fallita/mancante impedisce readiness e conferme, broker indisponibile non blocca un commit outbox, Web non riceve SqlServer/ServiceBus e solo l'emulatore usa SQL 2022.
- [X] T032 [US1] Estendere `src\Pirloverflow.SaaS.AppHost\apphost.cs` con `#:package` Azure.Sql/Azure.ServiceBus 13.6.5 e `Aspire.Hosting.EntityFrameworkCore` 13.6.5-preview.1.26559.7; Azure SQL RunAsContainer tag `2025-latest`, volume dati e database `saas`; Service Bus emulator con topic `children-letter-submitted-v1` e subscription `children-probe`; registrare `children-webapi` con AddProject per percorso, riferimento SqlServer/ServiceBus e readiness SQL; creare `children-migrations` tramite `webApi.AddEFMigrations`, `WithMigrationsProject` puntato al progetto centrale Migrations, riferimento SqlServer, readiness database e `RunDatabaseUpdateOnStart`, poi `WaitForCompletion` prima di avviare WebApi; registrare `children-web` con solo riferimento/readiness WebApi, senza attendere il broker per accettare invii e senza convertire l'AppHost.

**Checkpoint**: US1 dimostrabile end-to-end con evento durevole Pending. La consegna al broker e' l'incremento US3; i casi di guasto/retry approfonditi sono US2.

## Phase 4: User Story 2 - Comprendere un invio non riuscito (Priority: P1)

**Goal**: Distinguere rifiuto, rollback certo, conflitto ed esito ignoto, mantenendo identita e payload dei retry anche dopo riconnessione/ricaricamento.

**Independent Test**: Separatamente provocare dati invalidi, errore prima del commit e risposta persa dopo commit; nessuna falsa conferma. Retry anche concorrenti restituiscono lo stesso riferimento con un solo evento; stessa chiave/dati diversi produce 409, una nuova chiave produce una nuova letterina. 131072 byte evento sono accettati, 131073 rifiutati.

### Tests for User Story 2

- [ ] T033 [P] [US2] Scrivere `tests\Children\Pirloverflow.SaaS.Children.UnitTests\Application\SubmissionValidationTests.cs` per nome/testo mancanti o whitespace, email assente/non valida, preservazione ordinale, limite envelope 131072/131073 con Unicode/escaping e retry gia' registrato risolto prima di nuove validazioni/dimensione, senza limiti arbitrari di caratteri.
- [ ] T034 [P] [US2] Scrivere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionHttpContractTests.cs` per chiave assente/non UUID, JSON malformato/tipi errati/campi null o mancanti/proprieta sconosciute, 400/409/413/415/503/500 e Problem Details completo, nessuna fuga di payload/SQL/segreti; ordine delle proprieta JSON diverso deve restare un replay.
- [ ] T035 [P] [US2] Scrivere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionIdempotencyTests.cs` e supporto `tests\Children\Shared\SubmissionFaults.cs` per retry concorrenti stesso/diverso payload, differenze di maiuscole/spazi, nuova chiave con dati identici, rollback certo, ack SQL perso con verifica riuscita/impossibile e retry transitorio con nuovo contesto; controllare una sola letterina/evento e assenza di chiavi Pending orfane. Usare fault injection solo test-side, mai endpoint pubblici.
- [ ] T036 [P] [US2] Scrivere `tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\SubmissionRecoveryTests.cs` per validazione campi, errore noto, risposta persa dopo commit, refresh della stessa scheda e retry originale, conflitto, storage non disponibile e "Nuova letterina"; dati e chiave non cambiano silenziosamente in Unknown e l'utente e' avvisato del rischio scegliendo un nuovo invio.

### Implementation for User Story 2

- [ ] T037 [US2] Completare recupero degli esiti e retry EF in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfSubmissionStore.cs`: rieseguire l'intera unita con nuovo contesto e identificatori preservati, tentare lettura durevole dopo commit ambiguo, classificare notRegistered solo con rollback certo e unknown se non verificabile; cancellazioni, guasti e vincoli non pertinenti non diventano successo o replay inventato.
- [ ] T038 [US2] Completare gli esiti applicativi in `src\Children\Pirloverflow.SaaS.Children.Application\SubmitLetter\SubmitLetterHandler.cs` e `SubmissionResult.cs`: errori per campo senza valori originali, dimensione e conflitto espliciti, nessuna scrittura su rifiuto, replay originale prima di applicare nuove regole di contenuto/dimensione e nessuna deduplicazione per email o testo.
- [ ] T039 [US2] Implementare `src\Children\Pirloverflow.SaaS.Children.WebApi\Errors\SubmissionProblemHandler.cs` e aggiornare `Endpoints\LettersEndpoints.cs` e `Program.cs` per rifiutare proprieta JSON sconosciute e uniformare anche binding/Content-Type a RFC 9457: 400 validation_failed/notRegistered, 409 idempotency_conflict/conflict, 413 submission_too_large/notRegistered, 415 unsupported_media_type/notRegistered, 503 submission_unavailable/notRegistered solo rollback certo o submission_outcome_unknown/unknown, 500 unexpected_error/unknown salvo rollback verificato; includere traceId e registrare errori senza dettagli riservati.
- [ ] T040 [US2] Completare `src\Children\Pirloverflow.SaaS.Children.Web\Clients\LettersClient.cs` distinguendo receipt, Problem Details, timeout, disconnessione e risposta illeggibile; questi ultimi sono Unknown, mai Failed certo o successo, e i retry espliciti mantengono chiave/payload.
- [ ] T041 [US2] Completare `src\Children\Pirloverflow.SaaS.Children.Web\Services\PendingSubmissionStore.cs` e `Components\Pages\Letter.razor` con Rejected/Failed/Unknown, messaggi comprensibili, correzione dopo rifiuto certo senza registrazione e retry Failed/Unknown della richiesta originale; conservarla fino a esito noto o nuova letterina esplicita, senza generare una nuova chiave spacciata per retry quando manca lo stato.

**Checkpoint**: US1 e US2 funzionano senza dispatcher; failure e incertezza non compromettono la registrazione durevole o l'identita dell'evento.

## Phase 5: User Story 3 - Rendere disponibile la letterina inviata (Priority: P2)

**Goal**: Consegnare l'evento originale tramite outbox at-least-once e verificarlo con probe indipendente, senza implementare SantaClaus.

**Independent Test**: Registrare con connettivita broker interrotta prima dell'ack, ripristinarla e ricevere l'evento senza nuovo invio. Provocare crash dopo ack/prima di Published: due consegne riconoscibili, un solo effetto probe, stessi byte e EventId.

### Tests for User Story 3

- [ ] T042 [P] [US3] Scrivere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\IntegrationEventContractTests.cs` verificando tutti i vincoli di `specs\002-children-letter-submission\contracts\integration-event.schema.json` e `integration-event.md`: envelope chiuso, contenuto originale, UUID/UTC, correlazione/causazione, Subject/ContentType/MessageId/CorrelationId, limite byte e round-trip senza conoscere Domain/Application/Infrastructure.
- [ ] T043 [P] [US3] Scrivere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\OutboxRecoveryTests.cs` e supporto test-side `MessagingFaults.cs` per indisponibilita prima ack, crash dopo ack/prima marcatore, dispatcher concorrenti, lease scaduto, completamento con vecchio LeaseId, guasto permanente e successivo recupero; verificare evento immutato, nessun Published prima ack e nessuna perdita al riavvio.
- [ ] T044 [P] [US3] Implementare `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Messaging\LetterSubmittedProbe.cs` come consumer di prova della subscription `children-probe`, dipendente solo da contratto pubblico e SDK broker: validazione completa dello schema senza nuovi pacchetti non approvati, errori tecnici espliciti, conteggio consegne distinto dagli effetti e deduplicazione atomica per EventId in memoria del probe per la durata del test; nessuna persistenza applicativa, lettura Children o log del body.

### Implementation for User Story 3

- [ ] T045 [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\EfOutboxStore.cs` con query EF su Pending/Blocked dovuti e InFlight scaduti, claim concorrente RowVersion, lease a scadenza e completamento condizionato anche al LeaseId; un dispatcher obsoleto non puo' sovrascrivere quello nuovo e Published rimane terminale.
- [ ] T046 [P] [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\ServiceBusEventPublisher.cs` con Azure.Messaging.ServiceBus e connessione ServiceBus da configurazione: pubblicare esattamente PayloadUtf8 persistito su `children-letter-submitted-v1`, MessageId=EventId, CorrelationId=LetterId, Subject=`children.letter-submitted.v1`, ContentType=`application/json` e sole application properties traceparent/tracestate W3C validate, senza header arbitrari.
- [ ] T047 [US3] Implementare `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Messaging\OutboxDispatcher.cs` come BackgroundService interno a WebApi: claim, publish e solo dopo ack Published; Pending con backoff a intervallo limitato sui transitori, Blocked visibile e retry piu' lento sui permanenti/configurazione, nessun limite totale di tentativi o cancellazione eventi; rispettare shutdown/cancellazione e conservare dati per recupero lease.
- [ ] T048 [US3] Registrare store, client e dispatcher in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\InfrastructureHelper.cs` e composizione WebApi in `src\Children\Pirloverflow.SaaS.Children.WebApi\Program.cs`; broker degradato non impedisce commit/readiness SQL, gli errori di pubblicazione restano tecnici, senza nuovi Worker o accessi SantaClaus.
- [ ] T049 [US3] Completare `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\OutboxRecoveryTests.cs` collegando fixture, fault injection e probe reale: aspettare subscription pronta prima dell'invio, confrontare originale/persistito/ricevuto al 100%, provare due consegne e un solo effetto; interrompere connettivita conservando stato broker, senza reset emulator/volumi presentati come prova di durabilita.

**Checkpoint**: Ogni conferma ha un evento recuperabile; la consegna duplicata conserva identita e contenuto e non richiede un nuovo invio del partecipante.

## Phase 6: User Story 4 - Seguire l'invio durante la dimostrazione (Priority: P2)

**Goal**: Ricostruire ricezione, commit, consegna e guasti dalla diagnostica correlata, senza leggere codice o contenuto.

**Independent Test**: Con riferimento e telemetria di un successo e di guasti controllati individuare il passaggio interrotto. Cercare i marker sintetici di nome/email/testo negli output diagnostici: devono essere assenti; nessuna metrica usa identificatori come label.

### Tests for User Story 4

- [ ] T050 [P] [US4] Scrivere `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\SubmissionDiagnosticsTests.cs` con cattura test-side di log e Activity: correlare ricezione/commit/publish tramite RequestId, LetterId, EventId e trace HTTP, coprire rifiuto/rollback/unknown/broker Blocked, verificare assenza di marker nome/email/testo, payload e connection string anche nei messaggi di errore, senza label metriche ad alta cardinalita.

### Implementation for User Story 4

- [ ] T051 [P] [US4] Aggiungere ActivitySource e logging strutturato del caso d'uso in `src\Children\Pirloverflow.SaaS.Children.Application\Diagnostics\SubmissionDiagnostics.cs` e `SubmitLetter\SubmitLetterHandler.cs`: RequestId prima del commit, LetterId/EventId quando disponibili, fasi/esiti/codici safe; nessun dato letterina o eccezione con payload nei messaggi.
- [ ] T052 [P] [US4] Strumentare commit, claim e tentativi broker in `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Diagnostics\DeliveryDiagnostics.cs`, `Persistence\EfSubmissionStore.cs` e `Messaging\OutboxDispatcher.cs`, validando/persistendo trace context limitato e collegando ogni tentativo al contesto originale; esporre stato degradato, backlog e Blocked senza rendere falso il successo durevole o compromettere readiness per il solo broker.
- [ ] T053 [P] [US4] Completare propagazione HTTP e diagnostica sicura in `src\Children\Pirloverflow.SaaS.Children.Web\Clients\LettersClient.cs`, `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersEndpoints.cs` e `Errors\SubmissionProblemHandler.cs`: correlare chiamata server-side e ricezione, mostrare riferimenti/traceId utili negli errori, escludere nome/email/testo dagli URL e da ogni log/span, senza logging indiscriminato degli header.
- [ ] T054 [US4] Documentare in `specs\002-children-letter-submission\quickstart.md` il percorso del presentatore con Aspire logs/otel, i riferimenti da seguire e gli esiti attesi per commit riuscito, errore noto, esito ignoto e consegna degradata; includere uso del probe e distinzione errore tecnico/decisione di business, senza schermata operativa di lettura.

**Checkpoint**: Presentatore in grado di ricostruire successo e interruzione usando sola diagnostica safe.

## Phase 7: Polish & Cross-Cutting Concerns

**Scopo**: Rendere ripetibile la dimostrazione e chiudere SC-001-SC-008 senza estendere lo scope.

- [ ] T055 [P] Aggiungere `.github\workflows\children-validation.yml` per restore/build/format, UnitTests, IntegrationTests ed EndToEndTests con SDK/tool fissati, Chromium e runtime container Linux; provisionare SQL Server 2025 tramite la fixture Aspire come service container dei test di persistenza e il SQL 2022 solo per l'emulatore, accettazione licenze esplicita, readiness/timeout e cleanup delle sole risorse della run, senza skip su infrastruttura indisponibile o credenziali nei sorgenti.
- [ ] T056 Aggiornare `README.md` e `specs\002-children-letter-submission\quickstart.md` con comandi effettivamente funzionanti, restore tool/build prima della risorsa migrazioni, prerequisiti/licenze, URL da discovery, uso esclusivo di dati sintetici e procedura riproducibile per eseguire il probe nei test; eliminare avvisi "progetti non ancora generati" solo dopo implementazione.
- [ ] T057 Eseguire i comandi di restore/build e `dotnet format --verify-no-changes --no-restore` su `Pirloverflow.SaaS.slnx`, quindi i tre progetti in `tests\Children\` secondo `specs\002-children-letter-submission\quickstart.md`; correggere solo problemi della feature, senza modificare versioni approvate o sostituire dipendenze vere con fake per far passare l'integrazione.
- [ ] T058 Eseguire e registrare in `specs\002-children-letter-submission\quickstart.md` l'esito della matrice SC-001-SC-008 su istanza dedicata: conferma dopo riavvio, rollback senza evento, timeout/replay/concorrenza/conflitto/nuovo invio, limite byte, outbox recuperata, doppia consegna idempotente, diagnostica safe e assenza SantaClaus; arrestare solo l'AppHost posseduto, senza --all/--force o cancellazione dei volumi della demo.

**Checkpoint finale**: Tutte le storie verificate; nessuna conferma simulata, nessuna produzione o lettura operativa aggiunta.

## Dependencies & Execution Order

### Dipendenze fra fasi e storie

```text
Phase 1 Setup -> Phase 2 Foundational -> US1 (P1, MVP)
                                         |
                                         +-> US2 (P1)
                                         |
                                         +-> US3 (P2)
                                                |
                         US1 + US2 + US3 --------+-> US4 (P2)
                                                     |
                     Tutte le storie ----------------+-> Polish
```

US2 e US3 sono verificabili separatamente sopra US1: US2 non richiede pubblicazione, US3 puo' usare il solo happy path HTTP. Non sono indipendenti dalla fondazione di registrazione US1; US4 richiede le fasi che osserva. Con un solo esecutore mantenere US1 -> US2 -> US3 -> US4. MVP funzionale minimo: Phase 1 + Phase 2 + US1; per una demo completa del percorso errori, includere anche US2 prima di presentare affidabilita sotto guasto.

### Prerequisiti puntuali

- T001 -> T002 -> T003; T004 puo' affiancare T003 dopo T002; T005 richiede T003.
- T006-T009 possono procedere in parallelo dopo Setup. T010 richiede T008-T009. T011 segue T010; T012-T015 possono procedere insieme dopo T011; T016 richiede T012-T015. T017 richiede T005 e la struttura T003, ma si esegue realmente dopo T032.
- Dopo Foundational scrivere T018-T021 prima dell'implementazione. T022 e T023 sono indipendenti; T024 richiede entrambi, T025 richiede T024 e T016. T026 richiede T016; T027 richiede T024-T026 e T007. T028 e T029 possono procedere insieme dopo i test; T030 richiede entrambi. T031 precede il wiring T032; T032 richiede T004, T026-T030 e la solution compilata prima dell'avvio della risorsa migrazioni. Eseguire T020-T021/T031 dopo T032.
- T033-T036 precedono T037-T041. T037 e T038 richiedono T025/T024; T039 dipende dai loro esiti. T040 richiede T039; T041 richiede T040 e T029-T030.
- T042-T044 precedono T045-T049. T045 e T046 sono indipendenti sopra US1; T047 li combina. T048 richiede T047; T049 richiede T042-T044 e T048.
- T050 precede T051-T053. T051-T053 lavorano su file distinti e possono procedere insieme dopo US1/US2/US3 completi; T054 richiede diagnostica verificata.
- T055 puo' procedere in parallelo a T056 dopo tutte le storie, ma usa le fixture complete. T057 richiede T055-T056; T058 richiede T057.

### Conflitti da serializzare

Non eseguire contemporaneamente modifiche US2 e US3 a InfrastructureHelper, WebApi Program o allo store condiviso; T048 e T052 devono partire dopo T037/T039. Eventuali sviluppatori paralleli concordano gli esiti pubblici prima di lavorare. T054, T056 e T058 modificano la stessa quickstart e restano sequenziali. `[P]` non significa che storie con gli stessi file possano essere integrate senza coordinamento.

## Parallel Examples per User Story

### US1

```text
Dopo Foundational: T018 dominio || T019 application || T020 persistenza || T021 browser
Dopo i test:       T022 aggregate || T023 serializer
Prima della UI:    T028 client HTTP || T029 sessionStorage
```

### US2

```text
Dopo US1: T033 validazione || T034 contratto HTTP || T035 idempotenza/fault || T036 browser
Poi implementare T037-T041 secondo le dipendenze; i file del percorso invio sono condivisi.
```

### US3

```text
Dopo US1:      T042 contratto evento || T043 recupero outbox || T044 probe
Dopo i test:   T045 lease EF || T046 publisher Service Bus
Poi T047 -> T048 -> T049.
```

### US4

```text
Dopo T050 e storie precedenti:
T051 diagnostica application || T052 diagnostica infrastructure || T053 diagnostica HTTP
Poi T054 guida presentatore.
```

## Implementation Strategy

### MVP First

1. Completare Setup e Foundational senza introdurre servizi o policy aggiuntivi.
2. Scrivere i test US1, implementarli e verificare il percorso browser -> HTTP -> commit reale.
3. Dimostrare receipt durevole e outbox Pending anche senza broker, senza presentare la consegna come gia' implementata.
4. Aggiungere US2 prima di dichiarare completa la gestione di errori e retry sotto guasto.

### Incremental Delivery

1. US1: invio pubblico con registrazione e replay base.
2. US2: rifiuti, concorrenza, commit ambiguo e recupero dopo refresh.
3. US3: pubblicazione recuperabile e consumer di prova idempotente.
4. US4: percorso osservabile senza payload.
5. Polish: pipeline, guida eseguibile e matrice finale su infrastruttura reale.

## Traceability & Completeness

| Storia / ambito | Requisiti | Attivita | Criterio indipendente |
|----------------|-----------|----------|-----------------------|
| US1 | FR-001-FR-004, FR-009, FR-012, FR-014; SC-001/006/008 | T018-T032 | Form pubblico, commit atomico, receipt e contenuto durevoli dopo riavvio, nessun SantaClaus |
| US2 | FR-005, FR-010-FR-012, FR-015; SC-002/007/008 | T033-T041 | Rifiuto/rollback/unknown distinti; una registrazione per retry, conflitto esplicito, nuovo invio distinto, limite esatto |
| US3 | FR-006-FR-009; SC-003/004/006 | T042-T049 | Recupero outbox e stesso contenuto; due consegne, un solo effetto probe |
| US4 | FR-013-FR-014; SC-005 | T050-T054 | Successo e guasto ricostruibili da riferimenti e diagnostica senza contenuto |
| Condiviso | Constitution DB-001-DB-009 e carrier | T001-T017, T055-T058 | Grafo lecito, SQL 2025/EF/dbo, migrazioni centrali, CI e verifica completa |

**Conteggi**: 58 task totali; Setup 5, Foundational 12, US1 15, US2 9, US3 8, US4 5, Polish 4. Opportunita `[P]`: 29, subordinate ai prerequisiti sopra indicati.
