# Implementation Plan: Refactor dell'invio delle letterine

**Branch**: `feature/refactor-children-process` | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)

**Input**: `specs\003-refactor-children-letters\spec.md`

## Summary

Conservare il form pubblico nome/email/testo e la route `/api/letters`.
L'aggregato Muflone `Domain.Letters.Letter` registra un evento di dominio
immutabile in SQL; una transazione comprende evento, richiesta idempotente,
proiezione della letterina e lavoro di analisi. La conferma attesta solo
questa registrazione, non il completamento dell'analisi.

Un handler applicativo, eseguito da un `BackgroundService` nella WebApi,
analizza il testo attraverso un adapter Microsoft Agent Framework.
Desideri espliciti validi producono una sola riga immutabile
`ChildrenLetterSubmittedV2` in SQL; una risposta valida senza desideri
produce lo scarto, senza evento di integrazione. Errori tecnici non sono scarti.

SQL Change Event Streaming (CES) propaga esclusivamente la tabella pubblica
degli eventi al source hub reale `children-letter-submitted-v1`.
Il nuovo host `Children.StreamingAdapter`, approvato dal maintainer,
decodifica CES e inoltra il CloudEvent applicativo invariato al target hub
`children-letters`. Il consumer SantaClaus resta invariato e fuori scope.
La route HTTP con desideri strutturati viene dismessa con 410, come approvato.

## Technical Context

**Language/Version**: C#, .NET SDK 11.0.100, `net11.0`, baseline del repository.

**Primary Dependencies**: Muflone 10.2.2; EF Core SqlServer/Design 11.0.0;
Microsoft.Agents.AI.OpenAI 1.28.0; Azure.AI.OpenAI 2.1.0;
Azure.Identity 1.21.0; Azure.Messaging.EventHubs/Processor 5.12.2;
Azure.Storage.Blobs 12.30.1; Aspire AppHost SDK 13.6.5; ServiceDefaults esistenti.
Versioni centralizzate in `src\Directory.Packages.props`; nessun upgrade previsto.

**Storage**: SQL Server 2025 + EF Core come baseline costituzionale.
Per CES end-to-end, Azure SQL Database reale secondo l'eccezione di ambiente
già approvata in `specs\002-children-letter-submission\research.md`, RD-009.
Un solo `ChildrenDbContext`, schema `dbo`, migrazioni Children centralizzate
in `Pirloverflow.SaaS.Migrations`. Blob solo per ownership/checkpoint di
trasporto dell'adapter, mai come event store o archivio delle letterine.

**Testing**: xUnit 2.9.3, test SDK 18.11.1, Playwright 1.64.1;
suite Children esistenti, repository/analyzer/producer fake nei test unitari;
SQL reale per transazioni e concorrenza; Azure SQL/CES/Event Hubs reali per
propagazione; provider AI reale solo in verifiche opt-in con dati sintetici.

**Target Platform**: host .NET con dipendenze Azure esterne; sviluppo Windows.
Un container SQL Server Linux può provare EF/event store, non CES.
Modello Azure OpenAI esterno con supporto structured outputs; endpoint,
deployment e credenziali forniti dall'ambiente, non creati da questa feature.

**Project Type**: refactor di applicazione distribuita esistente;
un nuovo host tecnico di trasporto, nessun nuovo bounded context.

**Performance Goals**: nessun nuovo SLA concordato. Il POST non attende AI
o broker; analysis timeout iniziale 60 s, lease 120 s, idle delay 1 s,
retry transienti con backoff 5-60 s e jitter, massimo 8 tentativi per ciclo.
Sono impostazioni operative, non tempi promessi al partecipante.

**Constraints**: nessun accesso Children/SantaClaus reciproco; originale
immutabile; un evento logico per letterina ammessa; niente pubblicazione diretta
SQL/broker dalla WebApi; payload applicativo massimo 128 KiB UTF-8;
limiti/retention CES e modello verificati sull'ambiente reale.

**Scale/Scope**: demo sintetica; un processo di analisi seriale iniziale
con lease per sicurezza multi-istanza; adapter con ownership per partizione.
Sono esclusi modifica del consumer SantaClaus, nuovi workflow di approvazione,
email, allegati, produzione, provisioning cloud e replay storico automatico.

**Research resolution**: [research.md](research.md) risolve scelta del
repository/event store, lifetime del processo, schema AI, bridge CES,
compatibilità HTTP e cutover. Compilazione delle API con le versioni fissate
e verifiche live sono gate implementativi, non risultati già ottenuti.

## Constitution Check

*Gate preliminare e riesame post-design: conforme con decisioni esplicite sotto.*

| Gate | Esito e vincolo |
|------|-----------------|
| Ownership | Children registra/analizza/invia; SantaClaus legge e produce, senza modifiche in questa feature. |
| Integrazione | Solo contratti indipendenti via eventi; l'adapter cambia l'envelope di trasporto, non il contenuto V2. |
| DB-001/DB-002 | SQL Server 2025/EF Core; eccezione Azure SQL già approvata per CES, non un altro motore introdotto. |
| DB-003/DB-003a/DB-005 | `ChildrenDbContext` e mapping in Infrastructure, `dbo`, migrazioni centralizzate; nessun nuovo `EventStoreContext` condiviso. |
| DB-004 | Domain non referenzia EF, SDK AI o broker; Application usa astrazioni. |
| DB-006 | Migrazioni EF generate e nuovi controlli CES nella pipeline, nessun `EnsureCreated` o script manuale. |
| DB-007 | Eventi dominio/integrazione append-only; stato operativo mutable separato; nessuna riscrittura degli eventi storici. |
| DB-008 | `AddConnectionString` esterne; principal migrations solo nel job migrations; segreti fuori repository. |
| DB-009 | Fake per dominio/application, SQL reale per persistenza, servizi reali per CES, non EF InMemory. |

La regola di pubblicazione riguarda letterine ammesse al percorso:
il maintainer ha esplicitamente escluso quelle senza desideri dopo l'analisi.
La conferma di registrazione non costituisce ammissione o ricezione da SantaClaus.
Lo scarto conserva la cronologia; non viene emesso un V2 vuoto per simulare
conformità. Questa specializzazione è registrata in FR-014 e nel chiarimento
del 2026-11-28, non autorizza altri filtri sui bambini o sui regali.

Gate post-design: nessuna dipendenza tra implementazioni dei due contesti,
nessun archivio AI alternativo, nessun producer applicativo parallelo a CES.
L'adapter è l'unico producer verso il target hub per i nuovi eventi CES.

## Project Structure

### Documentation (this feature)

```text
specs\003-refactor-children-letters\
  spec.md
  plan.md
  research.md
  data-model.md
  quickstart.md
  contracts\
    http.md
    analysis.md
    wish-analysis.schema.json
    integration.md
    streaming-adapter.md
  checklists\requirements.md
```

`tasks.md` viene generato solo da `/speckit-tasks`.

### Source Code (repository root)

```text
src\
  Children\
    Pirloverflow.SaaS.Children.Domain\
      Letters\Letter.cs, LetterRegistered.cs
    Pirloverflow.SaaS.Children.Application\
      Abstractions\                 # repository, analyzer, analysis work
      SubmitLetter\                 # unico caso d'uso di registrazione
      AnalyzeLetter\                # handler del fatto registrato
    Pirloverflow.SaaS.Children.Infrastructure\
      ChildrenDbContext.cs
      Configurations\               # event store e lavori di analisi
      Persistence\                  # transazioni EF e lease
      Analysis\                     # Agent Framework e hosted processor
      Messaging\Ces\                # decoder CES e forwarding adapter
      InfrastructureHelper.cs
    Pirloverflow.SaaS.Children.WebApi\
    Pirloverflow.SaaS.Children.Web\
    Pirloverflow.SaaS.Children.Contracts\
    Pirloverflow.SaaS.Children.StreamingAdapter\  # nuovo host Worker
  Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\
    ChildrenLetterSubmittedV2.cs     # invariato
  Pirloverflow.SaaS.Migrations\Children\
  Pirloverflow.SaaS.AppHost\apphost.cs
  Directory.Packages.props
tests\Children\
  Pirloverflow.SaaS.Children.UnitTests\
  Pirloverflow.SaaS.Children.IntegrationTests\
  Pirloverflow.SaaS.Children.EndToEndTests\
  Shared\
  DatabaseProbe\
```

**Structure Decision**: riusare l'aggregato Muflone in `Domain.Letters`,
non aggiungere un terzo modello Letter. Il tipo plain `Domain.Letter`
e il percorso di registrazione manuale V2 non sono più entry point attivi;
rimuovere solo il codice diventato inutilizzato dopo l'aggiornamento dei test.
Infrastructure registra separatamente persistenza/analisi WebApi e trasporto
adapter: il nuovo host non chiama la registrazione completa che avvia l'analisi.

## Design and Delivery Sequence

1. **Contratti e dominio**: preservare `/api/letters`, receipt e messaggi UI;
   rendere 410 la route manuale V2; estendere l'aggregato canonico con evento
   registrato completo, senza dipendenze infrastrutturali o desideri richiesti.
2. **Registrazione durevole**: aggiungere dominio-event-store e analysis jobs
   a `ChildrenDbContext`; committare evento, letterina, richiesta e job insieme.
   Nessun V1/V2 di integrazione nel POST; clear degli uncommitted events
   solo dopo commit noto. Retry recupera la receipt registrata.
3. **Handler post-commit**: leggere lavoro persistito, acquisire lease,
   caricare il fatto, invocare `ILetterWishAnalyzer`, validare l'evidenza,
   committare esito e, solo se ammessa, desideri ed evento V2.
   Il retry/replay dell'event store non deve richiamare AI durante la reidratazione.
4. **CES e adapter**: lasciare solo CES come source publisher; disattivare
   dispatcher/replay applicativi per i nuovi invii; introdurre bridge verso
   il target esistente con checkpoint sicuri e duplicate delivery riconoscibile.
5. **Migrazione/cutover**: additive EF migrations, nessuna re-baseline;
   fermare nuovi invii durante il cutover, verificare history/modello e
   assenza di pending legacy da trasferire. In presenza di storico pendente,
   bloccare il cutover: serve un backfill esplicito separato, non reinserimenti
   di eventi o cancellazione delle evidenze.
6. **Verifica**: suite mirate su registro, analisi, scarto, lease e bridge;
   test live isolati per CES, round-trip e crash publish/checkpoint.

### AppHost and configuration

Preservare AppHost file-based e risorse SantaClaus. WebApi riceve SQL runtime
e configurazione AI Children, non credenziali producer Event Hubs.
Il job migrations riceve SQL privileged con alias `SqlServer`, configura CES
prima degli INSERT. Rimuovere i binding producer/replay Children diventati
inutilizzati, non le risorse usate da SantaClaus.

`children-streaming-adapter` riceve source hub CES esterno, target
`children-letters` e checkpoint container proprio, separato da SantaClaus.
La modalità live usa destinazioni reali e non può inoltrare il CES reale
all'emulatore per errore. I binding vengono verificati insieme; nessun
fallback live/local implicito. I test fake non certificano questa topologia.
Non introdurre provisioning SQL o un altro AppHost; verificare le API Aspire
esatte prima delle modifiche in implementazione.

Il checkout forza attualmente i transport locali nell'AppHost. Il cutover
live deve allineare esplicitamente il binding del target con la configurazione
del receiver esistente, senza cambiare codice, handler o stato SantaClaus.
Non basta aggiungere un namespace mantenendo `UseLocalTransports=true`.
Se SantaClaus viene avviato in modalità live, anche le sue dipendenze già
previste devono essere configurate dall'ambiente; il loro provisioning
non rientra nella feature. I test Children usano il probe target e non
avviano quel bounded context per certificare il bridge.

### Implementation acceptance gates

- Build dei progetti interessati e test di architettura: nessun riferimento
  Children/SantaClaus reciproco, Domain senza EF/AI/broker.
- Rollback e commit incerto: nessuna receipt falsa; retry recupera originali.
- Event store ricostruisce la letterina, senza nuovo evento o analisi.
- Schema AI/refusal/timeout: nessun esito tecnico trasformato in scarto.
- Lease scaduto/worker concorrenti: una sola decisione persistita e un V2.
- V2 ricevuto dal probe compatibile col parser esistente senza importare
  progetti SantaClaus nei test Children; stessa identità e payload.
- Checkpoint adapter non oltre segmenti incompleti/non inoltrati; crash dopo
  send prima del checkpoint produce solo duplicate delivery dello stesso evento.
- Migrazioni incrementali coerenti con snapshot; CES abilitato prima dei nuovi
  INSERT e destinazione verificata; cutover storico non automatizzato.

## Complexity Tracking

| Decisione esplicita | Motivo | Alternativa più semplice esclusa |
|--------------------|--------|---------------------------------|
| Un nuovo host tecnico di adapter | Approvato: SantaClaus attuale legge V2 diretto, non CES; separa lifetime e privilegi di forwarding. | Cambiare SantaClaus è fuori scope; sostituire CES col vecchio dispatcher viola la richiesta. |
| Event store nel contesto Children | Richiesti fatto durevole, replay e analisi post-commit. | Solo snapshot + callback in memoria perde il lavoro dopo crash. |
| Azure SQL reale per CES | Eccezione di ambiente già approvata RD-009; CES non disponibile su SQL Linux. | Container/emulatore non prova il requisito. |
