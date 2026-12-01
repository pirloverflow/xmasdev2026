# Implementation Plan: Persistenza delle letterine guidata dagli eventi

**Branch**: `feature/refactor-children-process` | **Date**: 2026-12-01 | **Spec**: [spec.md](spec.md)

**Input**: `specs\004-muflone-sql-eventstore\spec.md`

**Status**: Design complete; implementation and live persistence verification pending.

## Summary

Il caso d'uso salva l'aggregato `Letter`, con i suoi eventi non confermati,
tramite `Muflone.Persistence.IRepository`. Il writer effettivo e'
`EventStoreRepository` di `Muflone.Persistence.Sql` 10.3.2, invariato.
Non ricostruire un secondo evento indipendente nel repository applicativo.

Usare **un solo modello e un solo tipo di contesto Children**:
`ChildrenDbContext : Muflone.Persistence.Sql.EventStoreContext`. Il modello
comprende eventi Muflone, tabelle operative e proiezioni esistenti.
L'alias DI `EventStoreContext` risolve la stessa istanza scoped del contesto
Children; le factory continuano a creare istanze del medesimo tipo.
Nessun secondo database, contesto persistente, host o progetto event-store.

Il bus di dominio locale notifica la disponibilita' di fatti durevoli senza
attendere AI o proiezioni. Un elaboratore nella WebApi legge i fatti non
ancora presi in carico e invoca il listener `LetterRegistered`.
Il listener salva atomicamente proiezioni e job di analisi. Il worker
esistente prosegue senza modifiche al contratto V2, a CES, all'adapter di
trasporto o a SantaClaus.

La release richiede adattamenti locali verificabili, non una nuova release
upstream: lettura ordinata tramite l'interfaccia, deserializzazione degli
ID tipizzati, unicita' delle richieste nel vero event store, recupero
per fatto senza checkpoint globale. Decisioni e fonti in [research.md](research.md).

## Technical Context

**Language/Version**: C#, SDK .NET 11.0.100, `net11.0`; nessun cambio di baseline.

**Primary Dependencies**: Muflone 10.2.2, nuovo Muflone.Persistence.Sql 10.3.2,
EF Core SqlServer/Design 11.0.0. Gestione centrale in
`src\Directory.Packages.props` e aggiornamento dei lock file interessati.
Nessun downgrade di EF o upgrade degli adapter AI/Azure.
La lettura tipizzata usa Newtonsoft.Json 13.0.4, gia' risolto nel lock file;
renderne esplicita la dipendenza in Infrastructure e la versione centrale,
senza introdurlo in Domain.

**Storage**: baseline SQL Server 2025 + EF Core; ambiente Azure SQL reale
gia' approvato per CES. Tabelle in `dbo`, tutte Children-owned; connessione
canonica `SqlServer`. Unico `ChildrenDbContext`, history
`ChildrenEfMigrationsHistory`, migrazioni in `Pirloverflow.SaaS.Migrations`.
Nessun uso di `ensureSchema`, `EnsureCreated` o bootstrap DDL del package.

**Testing**: suite xUnit esistenti Children; SQL reale per vincoli,
concorrenza, commit e conversione dei dati. Azure SQL/CES/Event Hubs dedicati
per il percorso pubblico. Unit test senza database e senza provider AI reale.

**Target Platform**: host .NET gestiti gia' esistenti, sviluppo Windows;
NativeAOT non e' un obiettivo di questa feature.

**Project Type**: refactor interno a Children; nessun nuovo endpoint pubblico.

**Performance Goals**: nessun nuovo SLA. Conferma indipendente da AI e
proiezioni; recupero a batch, query indicizzate e pause cancellabili.
Valori operativi iniziali: batch 64 fatti e intervallo idle di 1 secondo,
configurabili e validati positivi. Nessun recupero affidato solo al riavvio.

**Constraints**: un solo writer runtime autorevole, invarianti di
idempotenza applicati nel suo schema; fatti append-only; nessuna
transazione durante AI. Preservare i limiti pubblici e la verifica esistente
del payload di dominio da 128 KiB, non imporre un nuovo limite sul solo
overhead dell'envelope privato. Verifica finale V2 invariata.

**Scale/Scope**: demo con dati sintetici. Preservazione dei dati esistenti,
handoff recuperabile e compatibilita' del percorso esistente; nessun reset,
reinvio storico automatico, modifica a SantaClaus o repository esterni.

**Research resolution**: nessuna scelta architetturale sospesa.
La prova isolata del modello EF11, factory, alias scoped e converter
tipizzato e' riuscita; non certifica query o transazioni SQL reali.
Le prove live restano gate implementativi, non chiarimenti di requisito.

## Constitution Check

*Gate preliminare: PASS per il disegno a contesto unico. Riesame post-design: PASS.*

| Regola | Decisione e prova richiesta |
|--------|----------------------------|
| I-III | Invio/analisi in Children; SantaClaus invariato; solo eventi pubblici tra moduli. |
| DB-001/DB-002 | Stesso motore e provider approvati. Nessun ORM aggiuntivo; SQL set-oriented solo nelle migrazioni di conversione motivate in research. |
| DB-003/DB-005 | Unico `ChildrenDbContext` in Infrastructure, derivato dal contesto della libreria; alias DI, non secondo contesto. Tabelle prefissate Children in `dbo`. |
| DB-003a | Solo migrazioni del contesto di modulo esistente nell'assembly centrale. Nessun progetto `Pirloverflow.SaaS.EventStore.SqlPersistence` e nessuna migration target `EventStoreContext`. |
| DB-004 | Domain dipende ancora solo da Muflone e BCL; converter, EF e registrazione del package restano in Infrastructure. |
| DB-006 | Migrazioni incrementali generate per il modello Children; conversione dati revisionata nella pipeline EF. Nessun bootstrap schema del package o re-baseline. |
| DB-007 | Eventi Muflone e storico esistente append-only; proiezioni non diventano una seconda autorita'. Nessuna propagazione in rilettura. |
| DB-008 | Unica connessione `SqlServer`; history e separazione credenziali runtime/migrations invariate. |
| DB-009 | Unit test infrastruttura-free; certificazione SQL su motore reale, mai EF InMemory. |
| Telemetria | Override della configurazione del package: niente sensitive-data logging, nessuna stampa di payload o eccezioni contenenti dati. |

La clausola storica DB-003a sullo store autonomo non viene utilizzata come
deroga: non viene creato quel componente e il target delle migrazioni resta
`ChildrenDbContext`. Il tipo base fornito da una dipendenza non e' un
ulteriore contesto registrato o migrato. Nessun emendamento costituzionale
e nessuna modifica alle memorie sono necessari per questo disegno.

## Project Structure

### Documentation (this feature)

```text
specs\004-muflone-sql-eventstore\
  spec.md
  plan.md
  research.md
  data-model.md
  quickstart.md
  checklists\requirements.md
  contracts\persistence-and-handoff.md
  contracts\public-compatibility.md
```

`tasks.md` appartiene alla fase successiva e non viene creato dal piano.

### Source Code (repository root)

```text
src\
  Directory.Packages.props
  Children\
    Pirloverflow.SaaS.Children.Domain\Letters\
      Letter.cs
      LetterRegistered.cs
      LetterHistoryImported.cs                 (nuovo, solo dati legacy)
    Pirloverflow.SaaS.Children.Application\
      SubmitLetter\SubmitLetterHandler.cs
      Abstractions\ILetterRegistrationLookup.cs (nuovo)
      Abstractions\ILetterRegistrationProjection.cs (nuovo)
      RegisterLetter\LetterRegisteredHandler.cs (nuovo)
    Pirloverflow.SaaS.Children.Infrastructure\
      ChildrenDbContext.cs
      ChildrenDesignTimeDbContextFactory.cs
      InfrastructureHelper.cs
      Configurations\ChildrenEventStoreConfiguration.cs (nuovo)
      Persistence\MufloneLetterRepository.cs    (nuovo, adapter IRepository)
      Persistence\EfLetterRegistrationLookup.cs (nuovo)
      Persistence\EfLetterRegistrationProjection.cs (nuovo)
      Serialization\MufloneLetterEventReader.cs (nuovo)
      Messaging\ChildrenDomainEventBus.cs       (nuovo, solo locale)
      Messaging\LetterRegistrationRecoveryService.cs (nuovo)
    Pirloverflow.SaaS.Children.WebApi\
      Program.cs
      Health\ChildrenDatabaseHealthCheck.cs
  Pirloverflow.SaaS.Migrations\
    Children\                                 (migrazioni incrementali)
    DesignTime\ChildrenMigrationContextFactory.cs
tests\Children\
  Pirloverflow.SaaS.Children.UnitTests\
  Pirloverflow.SaaS.Children.IntegrationTests\
  DatabaseProbe\
```

**Structure Decision**: riuso dei progetti e del worker esistenti.
Rimuovere il writer `EfLetterEventStore` e la sua astrazione dopo il cutover,
aggiornando finti e call site direttamente dipendenti. Non rimuovere i
componenti legacy usati da replay o altri percorsi senza averne verificato
i riferimenti. Nessun accesso alle tabelle SantaClaus.

## Phase 0 - Research decisions

1. Estendere il contesto Muflone una sola volta nel contesto Children.
2. Registrare manualmente writer, alias e adapter, senza l'helper che avvia
   il dispatcher globale del package.
3. Delegare ogni nuovo salvataggio aggregato al writer del package;
   implementare localmente soltanto lettura e traduzione degli errori.
4. Applicare l'unicita' della richiesta alla riga autorevole usando metadata
   persistiti nello stesso INSERT, non una proiezione asincrona.
5. Rendere il job e le proiezioni una presa in carico atomica successiva;
   usare l'evidenza durevole di questa presa in carico per il recupero.
6. Convertire lo storico senza notifiche al bus o nuovi eventi pubblici;
   distinguere copie di fatti esistenti da snapshot legacy importati.

## Phase 1 - Design and implementation sequence

### A. Unico contesto e writer

Mantenere `AddDbContextFactory<ChildrenDbContext>`. Il costruttore adatta
le opzioni tipizzate Children al parametro chiuso
`DbContextOptions<EventStoreContext>` richiesto dalla libreria,
preservando le estensioni EF tramite il costruttore pubblico delle opzioni.
Non ricostruire da zero provider, interceptor o history.
Applicare prima i mapping base e poi configurazioni Children.

Rimappare le entita' del package a `ChildrenEventStore` e
`ChildrenEventStorePosition`. Registrare `EventStoreContext` come alias
scoped a `ChildrenDbContext`; nessuna seconda chiamata `AddDbContext` per
il tipo base. Configurare il logging dall'host: non richiamare
`OnConfiguring` base, che nella release controllata aggiunge logging
console e sensitive-data logging in DEBUG.

### B. Registrazione e lettura autorevole

`LetterRegistered` diventa una classe derivata da `DomainEvent`, con
costruttore pubblico tipizzato, identita' stabile del fatto e versione 1.
`Apply` ripristina sia `LetterId` sia `AggregateRoot.Id`.
Il salvataggio usa il vero aggregato e `commitId = RequestId`.
Gli header aggiunti contengono `DomainEventId`, formato/schema e trace,
non testo o email.

`SubmitLetterHandler` dipende dall'effettivo `IRepository` e da
`ILetterRegistrationLookup`. Il lookup legge gli eventi autorevoli tramite
la chiave indicizzata di richiesta; non usa le proiezioni per deduplicare.
Conservare il calcolo esistente dell'hash del body, estraendolo in un helper
condiviso applicativo, e i controlli di input, dimensione e readiness gia'
previsti. Lettura, save e risoluzione di concorrenza sono descritti nel contratto.

L'adapter `IRepository` inoltra i due overload `SaveAsync` al writer reale
e implementa lettura ordinata/type-scoped con allowlist e converter locali.
Non chiama i metodi di lettura difettosi della release e non aggiunge una
seconda implementazione del salvataggio SQL. Entrambi gli overload
aggiungono e validano i metadata riservati, anche senza callback del chiamante.

### C. Listener e recupero

`ChildrenDomainEventBus` fornisce un segnale coalescibile di disponibilita',
non una coda autorevole in memoria. Non attende il listener o l'AI.
Il servizio di recupero parte nella WebApi e periodicamente seleziona
registrazioni prive del job identificato da DomainEventId.
Il job, non una vista ricostruibile, e' la ricevuta durevole di handoff.
Invoca sempre il medesimo `LetterRegisteredHandler` anche sul percorso live.

Il listener crea, in una sola transazione, `ChildrenLetters`,
`ChildrenSubmissionRequests`, la proiezione compatibile `ChildrenDomainEvents`
e `ChildrenLetterAnalysisJobs`. Un vincolo duplicato viene risolto rileggendo
e confrontando l'esito vincente; mai resettare un job esistente.
Se una ricostruzione ha gia' riprodotto alcune viste, verificarle e
aggiungere solo quanto manca: l'esistenza della vista non sostituisce il job.
Il job mantiene la sua identita' pianificata per tutti i tentativi.
Il worker e le sue transazioni di analisi restano quelli esistenti.

La ricostruzione delle sole viste e' un percorso distinto dal recupero
dell'handoff: rilegge i fatti senza creare job, azzerare stati o notificare
il bus. Conserva le evidenze operative e gli ID gia' esistenti; non esegue
truncate o drop delle tabelle vive per simulare una ricostruzione.

La scansione usa sweep limitati, anti-join e paginazione descritti in
[data-model.md](data-model.md), non il checkpoint del package.
Errori di un fatto non bloccano quelli successivi; errori sistemici
producono log safe, stato degradato e retry con attesa.

### D. Migrazione e attivazione

Generare una migration additiva per schema e vincoli del modello unico.
Una migration dati separata, revisionata e ripetibile, copia le cronologie
esistenti e importa separatamente gli snapshot senza fatto originale.
Non usare `SaveAsync` per il backfill: pubblicherebbe notifiche storiche.
Conservare tutte le tabelle e gli ID precedenti.

Il cutover richiede una finestra di manutenzione: fermare i writer e i
worker della sola istanza posseduta, risolvere o attendere la scadenza dei
lease, applicare le migrazioni, verificare conteggi/contenuti e avviare solo
il nuovo percorso. Nessun periodo di dual write tra versioni applicative.
Un backfill non verificabile blocca la readiness; nessun reset implicito.

### E. Validation gates

- Modellazione e DI: un solo tipo di contesto, alias identico nello scope,
  factory/design-time coerenti, nessun servizio dispatcher globale registrato.
- Repository: eventi non confermati effettivi al writer; replay ordinato
  e senza nuovi fatti; null su assenza; errori su formati/versioni non supportati.
- SQL: otto retry concorrenti e body concorrenti diversi; una sola riga
  autorevole per richiesta, anche con proiezioni ferme.
- Errori dopo commit: ricezione della conferma originaria su retry;
  nessun falso rollback quando e' verificata la riga durevole.
- Recupero: crash prima dell'handoff, primo fatto fallito e successivo
  riuscito, commit fuori ordine rispetto all'identity, multi-istanza.
- Analisi/integration: job unico, fencing e scarto invariati; V2 e CES
  verso il probe esistente senza avviare o modificare SantaClaus.
- Storico: conversione verificata, Unicode intatto, stessi ID e stati;
  nessuna nuova analisi o emissione per lavori conclusi.

I criteri esatti e i comandi sono in [quickstart.md](quickstart.md).

### Requirement traceability

| Requisiti | Disegno e verifica |
|-----------|--------------------|
| FR-001/FR-002/FR-007 | Writer Muflone, formato esplicito, reader ordinato; SC-001 e SC-007. |
| FR-003/FR-004 | Conferma dopo T1, bus rapido, contratto HTTP invariato; US1 e SC-001. |
| FR-005/FR-006 | Indice autorevole su RequestId e confronto originali; US3 e SC-002. |
| FR-008/FR-009 | Listener idempotente, ricevuta atomica e sweep senza cursor persistente; SC-003. |
| FR-010 | Rilettura dopo guasti del save; US3.4 e SC-003. |
| FR-011/FR-012/FR-013/FR-014 | Job, worker, V2 e CES conservati; US2 e SC-004. |
| FR-015/FR-016 | Backfill verificato e ricostruzione solo viste; US4, SC-005 e SC-007. |
| FR-017/FR-018 | Telemetria safe e confini Children invariati; US4.4 e SC-006. |

## Post-design Constitution Check

PASS: il disegno finale conserva un contesto per modulo e le migrazioni
centrali. L'alias della classe base non rappresenta una seconda ownership.
Il polling aggiunto e' esclusivamente il recupero di fatti interni Children,
non sostituisce CES ne' pubblica direttamente eventi cross-module.
Le transazioni di handoff e di analisi usano lo stesso modello Children,
con istanze indipendenti quando serve separare le unita' di lavoro.

Non rimangono violazioni da giustificare in Complexity Tracking.
