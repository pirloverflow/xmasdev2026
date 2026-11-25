# Implementation Plan: Children - Invio delle letterine

**Branch**: `feature/children-infrastructure` | **Date**: 2026-11-19 | **Spec**: [spec.md](spec.md)

**Input**: `specs\002-children-letter-submission\spec.md`

**Revisione del 2026-11-25**: binding Azure SQL tramite `AddConnectionString`
in sostituzione di `AddAzureSqlServer`/`AsExisting`, secondo RD-013.

Il setup identifica la feature come `002-children-letter-submission`;
il branch Git effettivo e' `feature/children-infrastructure`. Questo comando
non crea branch.

## Summary

Realizzare l'invio pubblico di letterine sintetiche con nome, email e testo,
conferma durevole, retry idempotenti ed evento di integrazione affidabile.
Children contiene una Blazor Web App Interactive Server e una WebApi Minimal
API, collegate via HTTP; entrambe appartengono allo stesso modulo.
Il dominio usa aggregate root Muflone; EF Core conserva lo stato corrente,
la richiesta idempotente e un evento immutabile nella stessa transazione.
Il commit SQL attiva Change Event Streaming (CES), che pubblica direttamente
su Azure Event Hubs. Non introdurre event sourcing, dispatcher applicativi,
trigger SQL custom, polling o dual write SQL/broker.

Su scelta esplicita del maintainer del 2026-11-19, usare Azure SQL Database
ed Event Hubs reali, referenziati dall'AppHost file-based esistente.
CES e' in preview e non supporta SQL Server su Linux: il precedente
container `2025-latest` non puo' validare questo flusso. RD-009 documenta
l'eccezione di ambiente approvata rispetto alla baseline SQL Server 2025.
La demo richiede risorse Azure gia' predisposte; non ne esegue il deployment.

Il futuro worker che ascoltera' Event Hubs appartiene al bounded context
SantaClaus ed e' interamente fuori scope: nessun progetto, host, handler,
checkpoint o stato SantaClaus viene implementato qui. Un probe di test
indipendente verifica soltanto il confine di uscita.

## Technical Context

**Language/Version**: C# con SDK .NET 11.0.100; nuovi progetti `net11.0`;
AppHost file-based esistente con Aspire SDK 13.6.5.

**Primary Dependencies**: ASP.NET Core e Blazor dal framework condiviso;
Muflone 10.2.2; EF Core SqlServer/Design 11.0.0;
Azure.Messaging.EventHubs 5.12.2 soltanto nei test/probe;
Aspire.Hosting.EntityFrameworkCore 13.6.5-preview.1.26559.7.
Versioni ServiceDefaults e test dettagliate in [research.md](research.md).

**Storage**: Azure SQL Database reale, database logico `saas`, schema `dbo`,
`ChildrenDbContext` in Infrastructure, connessione `SqlServer`.
Migrazioni centralizzate in `Pirloverflow.SaaS.Migrations`. CES nativo
abilitato solo su `dbo.ChildrenIntegrationEvents`; Event Hubs Standard
con endpoint pubblico, Kafka/TLS porta 9093 per l'uscita da Azure SQL.
Nessun Service Bus o relativo database emulatore.

**Testing**: xUnit 2.9.3, Test SDK 18.11.1, runner Visual Studio 3.1.5;
Playwright 1.64.1. Unit test senza infrastruttura; integration test su SQL
Database reale con CES ed Event Hubs reale; controlli del grafo dei progetti.
End-to-end tramite Aspire CLI: `DistributedApplicationTestingBuilder`
non supporta questo AppHost file-based.

**Target Platform**: host .NET in sviluppo Windows, dipendenze Azure
preesistenti; browser moderno con connessione persistente all'host Blazor.
Provisioning/deployment delle risorse cloud fuori ambito.

**Project Type**: applicazione distribuita, un modulo di business, due host
web e class library di supporto.

**Performance Goals**: nessun throughput o tempo di risposta arbitrario.
I criteri vincolanti sono SC-001-SC-008: durabilita, assenza di duplicati,
recupero dopo interruzioni e diagnosi correlata.

**Constraints**: solo dati sintetici; accesso senza login; HTTP fra i due
host Children; eventi come unico confine verso SantaClaus; niente accessi
incrociati ai dati. Limite tecnico approvato: corpo JSON UTF-8 dell'evento
applicativo completo non superiore a 131072 byte, verificato prima della
registrazione. Il CloudEvent CES esterno ha dimensione e segmentazione
distinte; il limite non viene applicato erroneamente al singolo segmento.

**Scale/Scope**: una pagina di invio con esito nello stesso percorso,
un endpoint pubblico di invio, un tipo di evento versionato, un consumer
di prova. Nessun allegato, account, AI, modifica/cancellazione,
approvazione, produzione o schermata operativa di lettura.

## Constitution Check

*GATE: valutato prima della ricerca e nuovamente dopo il design.*

Fonte primaria: `.specify\memory\constitution.md`; struttura specifica:
`.specify\memory\domain\children-domain-carrier.md`. Le vecchie memorie
`XmasDev2026` non prevalgono su naming, percorso dei moduli, schema `dbo`,
migrazioni centralizzate o integrazione esclusivamente a eventi.
La data di ratifica incompleta resta un avviso documentale preesistente.

| Gate | Prima di Phase 0 | Dopo Phase 1 |
|------|-----------------|--------------|
| Children possiede invio; SantaClaus possiede lettura operativa e produzione | PASS | PASS: nessun progetto SantaClaus aggiunto |
| Integrazione tra moduli solo tramite eventi indipendenti | PASS | PASS: contratto dedicato, nessuna chiamata a SantaClaus |
| SQL Server 2025 e solo EF Core per dati applicativi | PASS con decisione esplicita | PASS con eccezione Azure SQL Database approvata RD-009; nessun altro ORM |
| Un DbContext per modulo, Infrastructure proprietaria, schema `dbo` | PASS | PASS: tutte le tabelle `Children*` appartengono a Children |
| Migrazioni nel progetto centrale, senza riferimento inverso | PASS | PASS: tool one-shot con factory di design nel progetto migrazioni |
| Domain senza EF Core, SqlClient o Infrastructure | PASS | PASS: AggregateRoot Muflone e tipi locali |
| Eventi registrati immutabili | PASS | PASS: record append-only; avanzamento gestito dal motore CES, nessuna delivery mutabile |
| Segreti fuori dai sorgenti; connessione `SqlServer` | PASS | PASS: riferimenti Aspire solo agli host autorizzati |
| Test di persistenza con motore SQL reale | PASS con RD-009 | PASS: Azure SQL reale per CES, niente EF InMemory o container Linux come prova equivalente |

RD-009 sostituisce l'ambiente RD-002 per questa feature, come consentito
da DB-001 per una decisione architetturale esplicita e documentata.
Comprende l'uso del servizio Azure SQL nei test di integrazione invece
del container standard DB-009. EF Core, ownership, schema e migrazioni
restano invariati. Non e' un cambio globale della costituzione.
Nessun chiarimento bloccante residuo; disponibilita e permessi delle
risorse cloud sono prerequisiti espliciti da verificare in implementazione.

## Project Structure

### Documentation (this feature)

```text
specs\002-children-letter-submission\
  spec.md
  plan.md
  research.md
  data-model.md
  quickstart.md
  checklists\requirements.md
  contracts\
    http-api.openapi.yaml
    integration-event.schema.json
    integration-event.md
```

`tasks.md` conserva lo storico gia' completato e una revisione esecutiva
CES che sostituisce le precedenti attivita ancora aperte.

### Source Code (repository root)

```text
Pirloverflow.SaaS.slnx
global.json
.config\dotnet-tools.json
src\
  Directory.Build.props
  Directory.Packages.props
  Pirloverflow.SaaS.AppHost\
    apphost.cs
  Pirloverflow.SaaS.ServiceDefaults\
  Children\
    Pirloverflow.SaaS.Children.Web\
      Components\Pages\Letter.razor
      Clients\LettersClient.cs
    Pirloverflow.SaaS.Children.WebApi\
      Endpoints\LettersEndpoints.cs
    Pirloverflow.SaaS.Children.Contracts\
    Pirloverflow.SaaS.Children.Domain\
      Letters\
    Pirloverflow.SaaS.Children.Application\
      SubmitLetter\
      Abstractions\
    Pirloverflow.SaaS.Children.Infrastructure\
      ChildrenDbContext.cs
      Configurations\
      Persistence\
      InfrastructureHelper.cs
  Contracts\
    Pirloverflow.SaaS.Children.IntegrationEvents\
  Pirloverflow.SaaS.Migrations\
    Children\ChildrenDbContextFactory.cs
    Children\Migrations\
tests\
  Directory.Build.props
  Children\
    Pirloverflow.SaaS.Children.UnitTests\
    Pirloverflow.SaaS.Children.IntegrationTests\
    Pirloverflow.SaaS.Children.EndToEndTests\
```

**Structure Decision**: percorsi e nomi del carrier, senza rinominare la
solution. Migrazioni nella cartella solution `/80 Infrastructure`; gli altri
progetti in cartelle solution corrispondenti. WebApi referenzia il progetto
Migrations affinche' l'assembly sia disponibile nell'output di startup usato
dal tool EF Aspire; WebApi non applica migration durante il proprio avvio e
Infrastructure non referenzia Migrations. `src\Directory.Build.props`
fissa `net11.0` e impostazioni comuni; `tests\Directory.Build.props` importa
quelle impostazioni e `src\Directory.Packages.props`.
Tutte le dipendenze dei `.csproj` hanno versioni centrali.
I `#:package` dell'AppHost file-based richiedono invece versioni esplicite
13.6.5, allineate a quelle centrali: nessun wildcard o cambio di SDK.

### Confini runtime e riferimenti

| Host | Capacita e dati posseduti | Ingresso | Uscita | Motivo della separazione |
|------|--------------------------|----------|--------|-------------------------|
| `children-web` | Esperienza pubblica; nessun dato durevole | Browser e circuito Interactive Server | HTTP verso `children-webapi` | Confine UI richiesto, errore e telemetria distinguibili |
| `children-webapi` | Invio, letterine, richieste idempotenti ed eventi immutabili | POST di invio | Commit EF su Azure SQL | Confine applicativo e proprietario unico dei dati |

Azure SQL/CES e' il publisher tecnico verso Event Hubs, non un nuovo
servizio Children. Il futuro worker SantaClaus e' soltanto un consumer
esterno previsto; non si aggiunge al grafo runtime di questa feature.

Entrambi sono Children, non due moduli che si integrano via HTTP.
Conservare la matrice di riferimenti del carrier; Web non referenzia Domain,
Application o Infrastructure. I contratti di integrazione contengono solo
DTO .NET, non eventi Muflone. AppHost registra host per percorso tramite
`AddProject(name, projectPath)`, senza convertirsi a `.csproj`, senza
`Projects.*` inventati o API Project v2 sperimentali.

### Orchestrazione e avvio

1. Referenziare Azure SQL Database gia' predisposto esclusivamente tramite
   `builder.AddConnectionString("SqlServer")` per il runtime e
   `builder.AddConnectionString("SqlServerMigrations")` per le migrazioni.
   I valori provengono dalla configurazione esterna
   `ConnectionStrings:SqlServer` e `ConnectionStrings:SqlServerMigrations`;
   entrambi puntano al database `saas`, con principal distinti.
   Passare il primo riferimento alla WebApi con
   `WithReference(runtimeSqlConnection, "SqlServer")` e il secondo soltanto
   alla risorsa migrazioni con
   `WithReference(migrationsSqlConnection, "SqlServer")`.
   Non usare `AddAzureSqlServer`, `AsExisting` o `AddDatabase` per SQL;
   rimuovere i parametri `existingSqlServerName` e
   `existingSqlServerResourceGroup` e la dipendenza hosting Azure.Sql se
   inutilizzata. Nessun `RunAsContainer` nel percorso CES, provisioning
   implicito o credenziale amministrativa negli host web. Web non riceve
   alcuna connessione SQL.
2. Prerequisito esterno: namespace Event Hubs Standard, event hub
   `children-letter-submitted-v1`, consumer group di prova `children-probe`.
   Non sono topic/subscription Service Bus. SQL usa la propria identita'
   gestita con ruolo Data Sender sul solo event hub. Il probe usa Data
   Receiver, separato; le sue credenziali non arrivano agli host web.
3. `children-migrations`: risorsa one-shot creata da
   `webApi.AddEFMigrations`, con `WithMigrationsProject` puntato al progetto
   centrale Migrations, connessione privilegiata esterna e
   `RunDatabaseUpdateOnStart`. Verificare la raggiungibilita' del database
   con timeout esplicito: una connection string esterna non e' una risorsa
   database locale su cui assumere un `WaitFor(saas)`.
   Il progetto Migrations e' referenziato da
   WebApi solo per rendere l'assembly disponibile nell'output richiesto
   dal tool EF; WebApi non applica migration nel proprio processo.
4. La pipeline migrazioni/configurazione, con identita' privilegiata distinta,
   abilita e verifica CES prima di aprire l'invio: recovery FULL, master
   key protetta, database scoped credential Managed Identity,
   `sys.sp_enable_event_stream`, `sys.sp_create_event_stream_group` e
   `sys.sp_add_object_to_event_stream_group`.
   Stream group `children-letter-submitted-v1`, destination type
   `AzureEventHubs`, destinazione `<namespace>.servicebus.windows.net:9093/children-letter-submitted-v1`,
   encoding `JSON`, max message size 256 KiB e partizionamento `Table`.
   Usare le API EF Core per il SQL di configurazione; nessuno script manuale
   fuori pipeline o segreto nei sorgenti/migration generate.
5. `children-webapi` riceve soltanto `SqlServer`, attende
   `WaitForCompletion(children-migrations)` e la verifica della configurazione
   CES. Nessun SDK producer, accesso Event Hubs o `BackgroundService` publisher.
6. `children-web` riceve soltanto il riferimento a `children-webapi`
   e ne attende la readiness. Il client usa `https+http://children-webapi`,
   risolto da ServiceDefaults, senza porte hard-coded.

Non bloccare la readiness di invio sulla disponibilita del broker:
la registrazione puo' proseguire durante un'interruzione temporanea di
Event Hubs se CES e' gia' configurato. Separare `/health` (database/schema
e configurazione CES) e `/alive` (processo) dalla condizione degradata
di consegna. CES assente/disabilitato o migration fallita impediscono invece
l'apertura dell'invio: non vengono catturati retroattivamente gli insert
precedenti all'abilitazione. Un log SQL pieno produce errore esplicito,
mai conferma inventata. Monitorare errori CES, lag e spazio del transaction log.
Lo schema runtime viene modificato solo dal processo migrazioni.

La factory di design e' nel progetto migrazioni, che referenzia Infrastructure
e abilita i runtime configuration files per il tooling `net11.0`.
Usa `SqlServer` dalla configurazione, lo stesso provider e
`MigrationsAssembly("Pirloverflow.SaaS.Migrations")` della registrazione
runtime. Infrastructure non referenzia il progetto migrazioni. WebApi ha
una project reference solo perche' `AddEFMigrations` esegue il tool EF con
WebApi come startup project e richiede l'assembly migrations nel relativo
output; WebApi non esegue `Migrate` e il suo health check verifica lo schema.

### Percorso applicativo e affidabilita

- Pagina `/letterina` in Interactive Server; `AddInteractiveServerComponents`
  e `AddInteractiveServerRenderMode`. Niente WebAssembly o Interactive Auto.
  Disabilitare prerendering solo sul form per inizializzare una sola volta
  lo stato interattivo di richiesta.
- Salvare in `sessionStorage` la richiesta pendente, compresi identificatore
  e payload sintetico, prima della chiamata HTTP. Disabilitare il doppio
  click durante l'invio. Un retry usa la stessa richiesta; un'azione esplicita
  "Nuova letterina" genera un nuovo identificatore.
- Non rigenerare la richiesta dopo timeout, disconnessione o ricaricamento
  della scheda. Se lo stato non e' disponibile, non presentare una nuova
  richiesta come retry. Non esporre in URL o diagnostica nome, email e testo.
- Minimal API delega a `SubmitLetter`; Application valida i valori,
  crea l'aggregate Muflone e il DTO evento e verifica il limite serializzato.
  Idempotenza e persistenza sono una porta applicativa implementata da
  Infrastructure, non accesso diretto al DbContext dal delegate HTTP.
  Configurare il rifiuto delle proprieta JSON sconosciute e uniformare
  anche gli errori di binding/Content-Type al contratto Problem Details.
- Un solo commit EF registra letterina, richiesta ed evento immutabile.
  Solo la tabella evento e' iscritta a CES: il suo INSERT committato
  genera il CloudEvent contenente il contratto applicativo completo.
  Non trasmettere direttamente le altre tabelle interne o aggiungere
  un trasformatore/publisher intermedio.
  La chiave unica della richiesta decide
  la gara fra richieste concorrenti. Su violazione specifica di unicita,
  rollback e lettura con contesto nuovo: stesso payload restituisce il
  risultato originale; payload diverso produce conflitto.
- Confrontare i tre valori decodificati con confronto ordinale, senza
  trimming o normalizzazioni distruttive; ordine/proprieta JSON non fanno
  parte dell'identita del payload. Nessuna deduplicazione per email o testo.
  Per una richiesta gia' registrata il confronto precede nuove validazioni
  del contenuto e del limite; il risultato originale rimane ripetibile.
- Distinguere rollback certo da commit con esito ignoto: se la verifica
  durevole non e' possibile, risposta esplicita di esito incerto e retry
  con la stessa chiave, mai conferma inventata. I retry EF rieseguono
  l'unita completa con nuovo contesto, preservando la richiesta.
- CES legge il transaction log e gestisce pubblicazione e avanzamento
  at-least-once. Nessun `ChildrenOutboxDeliveries`, lease, marcatore Published
  o retry loop applicativo. L'EventId nel payload rimane l'identita'
  applicativa per la deduplicazione, non l'id dell'envelope CES o l'offset.
- Durante un guasto CES puo' impedire la troncatura del log: monitorare
  capacita e recupero; non disabilitare CES o scartare log/eventi per
  sbloccare la demo. Il successo HTTP certifica il commit, non la lettura
  su Event Hubs o l'elaborazione SantaClaus.
- Event Hubs ha retention finita. Il recupero automatico copre
  interruzioni entro la retention configurata; backfill/replay oltre
  retention richiede una procedura esplicita, non viene promesso da CES.
- Il probe decodifica l'envelope nativo, ricompone eventuali segmenti
  tramite logicalid/segmentindex/finalsegment, valida l'INSERT e lo schema
  della riga pubblica ed estrae PayloadJson. E' supporto di test, non il
  worker SantaClaus. Correlazione tramite identificatori e trace context
  persistiti; non si presume uno span applicativo nel motore gestito.
- Client HTTP con resilienza standard ma retry automatici disabilitati
  per metodi non sicuri; i retry espliciti del POST conservano la chiave.

Dettagli di dati, contratti ed errori sono nelle altre specifiche di Phase 1.

### Verifica e tracciabilita

| Copertura | Prova prevista |
|-----------|----------------|
| FR-001-FR-004, SC-001 | Form reale -> HTTP -> commit; riavvio e retry confermano lo stesso riferimento |
| FR-005, FR-010-FR-012, FR-015, SC-002/007/008 | Campi vuoti, email non valida, dimensione limite, timeout, concorrenza, conflitto e nuovo invio |
| FR-006-FR-008, SC-003/004 | Commit -> CES -> Event Hubs reale, stop/ripristino della sola autorizzazione di test, ripresa e replay idempotente nel probe |
| FR-009, SC-006 | Nessun SantaClaus necessario; controlli dei riferimenti e assenza di produzione |
| FR-013-FR-014, SC-005 | Trace e log safe di successo/fallimento, campioni sintetici e nessun payload nei log |

Test architetturali in UnitTests leggono i `.csproj` e verificano la matrice
senza caricare Infrastructure nei test del dominio. IntegrationTests copre
EF, HTTP e contratti su Azure SQL/CES ed Event Hubs reali; EndToEndTests gestisce un'istanza
Aspire isolata tramite CLI e Playwright, con timeout e cleanup dell'esatta
istanza posseduta. La fixture condivisa usa uno snapshot temporaneo buildable
dei sorgenti necessari, un percorso AppHost distinto, database ed event hub
dedicati alla run e consumer group probe, senza aggiungere un secondo
AppHost alla solution. Gli ambienti sono predisposti fuori dal test runner;
la fixture verifica ownership e rifiuta risorse condivise prima di fault
injection o cleanup. Nessuna credenziale nello snapshot.
Nessun test spegne istanze di altri utenti; `--isolated` da solo non
giustifica uno stop ambiguo sul percorso usato da un'altra istanza.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| Azure SQL Database reale anziche' SQL Server 2025 locale | Scelta esplicita del maintainer, RD-009; CES non supportato su Linux | SQL Server Windows richiede altro ambiente; emulatori e dispatcher non verificano il requisito CES |

## Revisione dell'implementazione esistente

Questa e' una revisione documentale, non una dichiarazione che il runtime
sia gia' migrato. T001-T032 risultano completati rispetto al vecchio piano.
AppHost e mapping esistenti contengono ancora Service Bus, container SQL
e delivery outbox. Le attivita CES in `tasks.md` li sostituiscono prima di
eseguire le storie successive: nuova migration centrale senza riscrivere
migration gia' applicate, preservazione di identificatori e payload
storici, rimozione della delivery e delle dipendenze Service Bus, adattamento
delle fixture e nuova verifica end-to-end.
