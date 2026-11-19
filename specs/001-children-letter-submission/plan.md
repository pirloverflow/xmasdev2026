# Implementation Plan: Children - Invio delle letterine

**Branch**: `main` | **Date**: 2026-11-10 | **Spec**: [spec.md](spec.md)

**Input**: `specs\001-children-letter-submission\spec.md`

Il setup identifica la feature come `001-children-letter-submission`;
il branch Git effettivo rimane `main`. Questo comando non crea branch.

## Summary

Realizzare l'invio pubblico di letterine sintetiche con nome, email e testo,
conferma durevole, retry idempotenti ed evento di integrazione affidabile.
Children contiene una Blazor Web App Interactive Server e una WebApi Minimal
API, collegate via HTTP; entrambe appartengono allo stesso modulo.
Il dominio usa aggregate root Muflone; EF Core conserva lo stato corrente
e una outbox nello stesso database. Non introdurre event sourcing.

Estendere l'AppHost file-based esistente. Su indicazione del maintainer,
usare l'integrazione Aspire Azure SQL con SQL Server 2025 in locale.
SQL Server 2022 e' autorizzato soltanto come database privato dell'emulatore
Azure Service Bus. Non implementare SantaClaus o avviare produzione.

## Technical Context

**Language/Version**: C# con SDK .NET 11.0.100; nuovi progetti `net11.0`;
AppHost file-based esistente con Aspire SDK 13.6.5.

**Primary Dependencies**: ASP.NET Core e Blazor dal framework condiviso;
Muflone 10.2.2; EF Core SqlServer/Design 11.0.0; Azure.Messaging.ServiceBus
7.21.0; Aspire.Hosting.Azure.Sql e Aspire.Hosting.Azure.ServiceBus 13.6.5;
Aspire.Hosting.EntityFrameworkCore 13.6.5-preview.1.26559.7.
Versioni ServiceDefaults e test dettagliate in [research.md](research.md).

**Storage**: integrazione Azure SQL, `RunAsContainer` con
`mcr.microsoft.com/mssql/server:2025-latest`, database `saas`, schema `dbo`,
`ChildrenDbContext` in Infrastructure, connessione `SqlServer`.
Migrazioni centralizzate in `Pirloverflow.SaaS.Migrations`.

**Testing**: xUnit 2.9.3, Test SDK 18.11.1, runner Visual Studio 3.1.5;
Playwright 1.64.1. Unit test senza infrastruttura; integration test su SQL
Server 2025 reale e Service Bus emulator; controlli del grafo dei progetti.
End-to-end tramite Aspire CLI: `DistributedApplicationTestingBuilder`
non supporta questo AppHost file-based.

**Target Platform**: sviluppo Windows con container Linux; browser moderno
con connessione persistente all'host Blazor. Deployment cloud fuori ambito.

**Project Type**: applicazione distribuita, un modulo di business, due host
web e class library di supporto.

**Performance Goals**: nessun throughput o tempo di risposta arbitrario.
I criteri vincolanti sono SC-001-SC-008: durabilita, assenza di duplicati,
recupero dopo interruzioni e diagnosi correlata.

**Constraints**: solo dati sintetici; accesso senza login; HTTP fra i due
host Children; eventi come unico confine verso SantaClaus; niente accessi
incrociati ai dati. Limite tecnico approvato: corpo JSON UTF-8 dell'evento
completo non superiore a 131072 byte, verificato prima della registrazione.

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
| SQL Server 2025 e solo EF Core per dati applicativi | PASS | PASS con eccezione approvata RD-002 per il solo emulatore |
| Un DbContext per modulo, Infrastructure proprietaria, schema `dbo` | PASS | PASS: tutte le tabelle `Children*` appartengono a Children |
| Migrazioni nel progetto centrale, senza riferimento inverso | PASS | PASS: tool one-shot con factory di design nel progetto migrazioni |
| Domain senza EF Core, SqlClient o Infrastructure | PASS | PASS: AggregateRoot Muflone e tipi locali |
| Eventi registrati immutabili | PASS | PASS: record evento append-only separato dallo stato di consegna |
| Segreti fuori dai sorgenti; connessione `SqlServer` | PASS | PASS: riferimenti Aspire solo agli host autorizzati |
| Test di persistenza con SQL Server reale | PASS | PASS: niente provider EF InMemory |

RD-002 e' la decisione architetturale approvata dal maintainer durante la
pianificazione, come ammesso da DB-001. Non autorizza SQL Server 2022 per
dati, event history o outbox dei moduli. Nessuna altra eccezione
costituzionale e nessun chiarimento bloccante residuo.

## Project Structure

### Documentation (this feature)

```text
specs\001-children-letter-submission\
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

`tasks.md` sara' generato da `/speckit-tasks`; non fa parte di questo comando.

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
      Messaging\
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
| `children-webapi` | Invio, letterine, richieste idempotenti, eventi e consegne | POST di invio | Evento su Service Bus | Confine applicativo e proprietario unico dei dati |

Entrambi sono Children, non due moduli che si integrano via HTTP.
Conservare la matrice di riferimenti del carrier; Web non referenzia Domain,
Application o Infrastructure. I contratti di integrazione contengono solo
DTO .NET, non eventi Muflone. AppHost registra host per percorso tramite
`AddProject(name, projectPath)`, senza convertirsi a `.csproj`, senza
`Projects.*` inventati o API Project v2 sperimentali.

### Orchestrazione e avvio

1. `sql`: `AddAzureSqlServer` e `RunAsContainer`, personalizzando il
   container SQL con `WithImageTag("2025-latest")` e volume per i dati.
   `saas` e' il database applicativo; alias di connessione `SqlServer`.
2. `servicebus`: `AddAzureServiceBus().RunAsEmulator()`, topic
   `children-letter-submitted-v1` e subscription dimostrativa `children-probe`.
   Il container SQL Server 2022 creato dall'integrazione resta privato
   dell'emulatore, senza connessioni verso i moduli.
3. `children-migrations`: risorsa one-shot creata da
   `webApi.AddEFMigrations`, con `WithMigrationsProject` puntato al progetto
   centrale Migrations, riferimento `SqlServer`, attesa di `saas` e
   `RunDatabaseUpdateOnStart`. Il progetto Migrations e' referenziato da
   WebApi solo per rendere l'assembly disponibile nell'output richiesto
   dal tool EF; WebApi non applica migration nel proprio processo.
4. `children-webapi` riceve soltanto `SqlServer` e `ServiceBus`,
   attende SQL e `WaitForCompletion(children-migrations)`.
   Il dispatcher outbox e' un `BackgroundService` interno a questo host,
   non un Worker separato.
5. `children-web` riceve soltanto il riferimento a `children-webapi`
   e ne attende la readiness. Il client usa `https+http://children-webapi`,
   risolto da ServiceDefaults, senza porte hard-coded.

Non bloccare la readiness di invio sulla disponibilita del broker:
la registrazione puo' proseguire con outbox pendente. Separare `/health`
(readiness di database/schema) e `/alive` (processo) dalla condizione
degradata di consegna, visibile nella diagnostica. Migrazioni mancanti
o fallite impediscono invece l'apertura del percorso di invio.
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
- Un solo commit EF registra letterina, richiesta, evento immutabile e
  stato di consegna iniziale. La chiave unica della richiesta decide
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
- Il dispatcher rivendica il lavoro mediante lease con confronto
  concorrente EF, pubblica con `MessageId` stabile e marca la consegna
  soltanto dopo l'acknowledgement del broker. Crash dopo l'ack e prima
  del marcatore puo' causare riconsegna: at-least-once, non exactly-once.
- Retry tecnici con backoff limitato nell'intervallo, non nel numero totale
  dei tentativi; guasti permanenti sono visibili e mantengono il record.
  Mai cancellare un evento o trasformare un guasto in un esito di business.
- Client HTTP con resilienza standard ma retry automatici disabilitati
  per metodi non sicuri; i retry espliciti del POST conservano la chiave.

Dettagli di dati, contratti ed errori sono nelle altre specifiche di Phase 1.

### Verifica e tracciabilita

| Copertura | Prova prevista |
|-----------|----------------|
| FR-001-FR-004, SC-001 | Form reale -> HTTP -> commit; riavvio e retry confermano lo stesso riferimento |
| FR-005, FR-010-FR-012, FR-015, SC-002/007/008 | Campi vuoti, email non valida, dimensione limite, timeout, concorrenza, conflitto e nuovo invio |
| FR-006-FR-008, SC-003/004 | Evento round-trip, outbox con broker interrotto, ripartenza e doppia consegna al probe |
| FR-009, SC-006 | Nessun SantaClaus necessario; controlli dei riferimenti e assenza di produzione |
| FR-013-FR-014, SC-005 | Trace e log safe di successo/fallimento, campioni sintetici e nessun payload nei log |

Test architetturali in UnitTests leggono i `.csproj` e verificano la matrice
senza caricare Infrastructure nei test del dominio. IntegrationTests copre
EF, HTTP e contratti su dipendenze vere; EndToEndTests gestisce un'istanza
Aspire isolata tramite CLI e Playwright, con timeout e cleanup dell'esatta
istanza posseduta. La fixture condivisa usa uno snapshot temporaneo buildable
dei sorgenti necessari, un percorso AppHost distinto e un volume SQL
univoco per esecuzione, senza aggiungere un secondo AppHost alla solution.
Nessun test spegne istanze di altri utenti; `--isolated` da solo non
giustifica uno stop ambiguo sul percorso usato da un'altra istanza.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|-------------------------------------|
| SQL Server 2022 come sola dipendenza interna dell'emulatore | Eccezione DB-001 approvata dal maintainer in RD-002 | Namespace cloud obbligatorio per ogni demo aggiunge credenziali e costi; usare SQL 2022 per Children resta vietato |
