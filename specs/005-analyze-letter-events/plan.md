# Implementation Plan: analisi delle letterine e invio degli eventi

**Branch**: `feature/refactor-children-process` | **Date**: 2026-12-07 |
**Spec**: [spec.md](spec.md)

## Summary

`RegisterLetter` salva `LetterRegistered` tramite le API di
`Muflone.Persistence.Sql` 10.4.0; CES propaga il fatto su Event Hubs.
L'handler analizza il testo con Agent Framework e invia direttamente un
evento V3 su Service Bus a SantaClaus. La letterina non ha copia autonoma.

Per la demo non si persistono job o outbox e non si garantiscono né la
deduplicazione dei retry di registrazione né il recupero automatico di
analisi e invio. La conferma attesta solo il fatto SQL. Il consumer
SantaClaus deduplica i messaggi con la stessa identità.

## Technical Context

**Language/Version**: C#, SDK .NET 11.0.100, `net11.0`.

**Primary Dependencies**: Muflone 10.2.2, Muflone.Persistence.Sql 10.4.0,
EF Core SQL Server 11.0.0, Microsoft.Agents.AI.OpenAI 1.28.0,
Azure.Messaging.ServiceBus 7.21.0 e Event Hubs 5.12.2, centralizzati.

**Storage**: SQL Server 2025 ed EF Core; Azure SQL Database reale per CES
secondo l'eccezione di ambiente esistente. `dbo.EventStore` e
`dbo.EventStorePosition` sono gestiti dal bootstrap Muflone autorizzato
da DB-003b. `SantaClausDbContext` mantiene la propria inbox. Nessuna tabella
nuova per job, outbox o copia della letterina.

**Testing**: unit e contract test; SQL reale per il salvataggio;
Azure SQL/CES/Event Hubs e Service Bus reali per il percorso live, su risorse
isolate. AI reale solo opt-in con dati sintetici. EF InMemory non prova SQL.

**Target Platform**: host .NET e risorse Azure dedicate; sviluppo Windows.
SQL Server Linux non certifica CES.

**Project Type**: applicazione a due bounded context con contratti indipendenti.

**Performance Goals**: nessun SLA nuovo; il POST non attende AI o Service Bus.

**Constraints**: niente accessi reciproci ai database; log senza contenuti
sensibili; fatti append-only; ambiente demo dedicato e inizialmente vuoto,
nessuna cancellazione di database o risorse esistenti.
CES tronca colonne oltre 1 MB: controllare i dati serializzati prima del
commit e verificare la configurazione reale.

**Scale/Scope**: demo con dati sintetici, elaborazione best effort e nessun
job/outbox persistito; conversione e ripresa dei dati precedenti fuori ambito.

## Constitution Check

| Gate | Decisione |
|------|-----------|
| Ownership e confini | Children pubblica un contratto indipendente; SantaClaus consuma e deduplica senza accessi diretti. |
| DB-001/002/004 | SQL Server, EF Core; Domain senza dipendenze di persistenza. |
| DB-003b | Contesto e bootstrap Muflone, best effort e demo su ambiente vuoto senza transizione consentiti dalla costituzione 4.0.0; DI, permessi, readiness e schema vanno verificati. |
| DB-006 | Solo il bootstrap Muflone gode della deroga; altre modifiche allo schema richiedono migrazioni centralizzate. |
| DB-007/009 | Eventi append-only e prove SQL reali; ambiente vuoto dedicato senza reset di risorse esistenti. |

Riesame post-design: la deroga DB-003b risolve il precedente blocco
costituzionale. La compilazione non dimostra DI, CES, Service Bus o AI:
sono gate di verifica in implementazione, non funzionalità già accertate.

## Project Structure

### Documentation

```text
specs\005-analyze-letter-events\
  spec.md
  plan.md
  research.md
  data-model.md
  quickstart.md
  contracts\http.md
  contracts\analysis.md
  contracts\messaging.md
  tasks.md
```

### Source Code

```text
src\Children\Pirloverflow.SaaS.Children.Domain\Letters\
src\Children\Pirloverflow.SaaS.Children.Application\
src\Children\Pirloverflow.SaaS.Children.Infrastructure\
src\Children\Pirloverflow.SaaS.Children.WebApi\
src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\
src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Intake\
src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Messaging\
src\Pirloverflow.SaaS.AppHost\apphost.cs
tests\Children\
tests\SantaClaus\
```

**Structure Decision**: riutilizzare i moduli esistenti senza riferimenti
reciproci e il contratto V3 indipendente. Il receiver Event Hubs attuale
di SantaClaus non è un receiver Service Bus.

## Design and Delivery Sequence

1. Usare `AddEventstoreSqlPersistence(builder.Configuration, ensureSchema: true)`
   con configurazione reale di SQL, Event Hubs e checkpoint. Registrare
   `EventHubParameters` reali nella DI: l'helper 10.4.0 da solo non li
   registra per il costruttore del repository. Non inserire valori fittizi.
   Disabilitare **solo** il dispatcher storico all'avvio registrato
   dall'helper, evitando un percorso concorrente di elaborazione; conservare
   il listener Event Hubs. Verificare che DI e hosted service si avviino.
2. Registrare i fatti tramite repository Muflone. La chiave HTTP correla
   ma non garantisce idempotenza; nessun indice o registro per deduplica.
   Validare dimensioni CES prima del salvataggio. Distinguere commit certo,
   errore noto ed esito incerto senza fingere una conferma.
3. Configurare CES prima dei nuovi INSERT su un Event Hub dedicato alla demo.
   L'evento ricevuto avvia il gestore; non aggiungere publisher applicativi
   o replay SQL. Analisi, validazione e invio Service Bus sono best effort,
   senza job, outbox o polling persistiti. Un errore rilevato viene loggato
   in modo sicuro; crash, checkpoint o guasti possono perdere il lavoro.
4. Usare `MessageId` stabile dal fatto e `WishId` deterministici per ordinale;
   pubblicare l'evento V3 con l'EventBus Muflone. Il futuro handler SantaClaus
   deve conservare transazione inbox e complete dopo commit. Riconsegna
   identica non duplica la letterina; payload diverso con stessa identità
   è conflitto visibile.
5. Eseguire la demo in un ambiente dedicato vuoto. Non sono previsti
   conversione o controlli di transizione dei dati precedenti; non
   cancellare né alterare database o risorse esistenti.
6. Eseguire i gate in [quickstart.md](quickstart.md), inclusi bootstrap,
   DI, SQL, CES, Service Bus, limiti payload e campione AI sintetico.

## Complexity Tracking

| Eccezione | Motivo | Limite |
|-----------|--------|--------|
| Bootstrap schema Muflone a runtime | Uso diretto delle API richiesto dal maintainer. | Solo event store Children; DB-003b e permessi appropriati. |
