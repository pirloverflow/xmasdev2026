# Research: analisi delle letterine e invio degli eventi

**Data**: 2026-12-07. Nessuna prova live SQL, CES, Service Bus o AI eseguita.

## R1 - API Muflone

**Decisione**: `Muflone.Persistence.Sql` 10.4.0, API e bootstrap diretti;
contesto del package dedicato a Children. DB-003b della costituzione 4.0.0
autorizza l'eccezione senza consentire altri database o reset.

**Motivo**: [NuGet 10.4.0](https://api.nuget.org/v3/catalog0/data/2026.12.07.09.56.14/muflone.persistence.sql.10.4.0.json)
richiede almeno .NET 10, EF Core 10.0.14 e Muflone 10.2.2.
L'[helper](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/f1a747fac649851e2d5ecac2f1a847fb46c71c0f/src/Muflone.Persistence.Sql/PersistenceSqlHelper.cs)
registra contesto, dispatcher e bootstrap, ma non registra `EventHubParameters`
per il costruttore del repository. Configurare parametri reali e verificare
DI, bootstrap e permessi; la compilazione EF11 non certifica SQL. Rimuovere
solo il dispatcher storico, non il listener, per evitare replay all'avvio.

**Alternative**: il precedente contesto proprietario non è richiesto dal
maintainer per l'event store; non introdurre un writer parallelo.

## R2 - Registrazione e best effort

**Decisione**: il maintainer ha escluso deduplicazione garantita dei retry,
job di analisi e outbox persistiti. La chiave è di correlazione; un retry
può creare un secondo fatto. Analisi e invio sono best effort e possono
andare persi; errori rilevati sono visibili e il fatto resta durevole.

**Motivo**: il commit Muflone precede la notifica; un'eccezione non prova
rollback. Con `EventHubParameters` non nulli, il writer non pubblica
localmente: il listener avvia l'handler dal flusso CES. Il
[listener](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/f1a747fac649851e2d5ecac2f1a847fb46c71c0f/src/Muflone.Persistence.Sql/Dispatcher/EventHubListener.cs)
ha limiti su errori, checkpoint e segmenti; non attribuirgli garanzie di
recupero. Validare il wire e la diagnostica senza contenuti sensibili.

**Alternative**: indici di deduplicazione, job durevoli e outbox offrono
garanzie ulteriori, ma il maintainer le ha escluse per questa demo.

## R3 - CES sul fatto

**Decisione**: CES sulla tabella effettiva del package verso Event Hubs
dedicato; nessun publisher applicativo per fatti né replay per gap CES.

**Motivo**: la [FAQ Microsoft CES](https://learn.microsoft.com/en-us/sql/relational-databases/track-changes/change-event-streaming/frequently-asked-questions-faq?view=sql-server-ver17)
prevede at-least-once finché CES è abilitato, nessun recupero delle modifiche
durante la disabilitazione e nessuno snapshot iniziale. Il maintainer accetta
tale limite. CES è in preview e tronca silenziosamente ogni colonna oltre
1 MB prima della segmentazione: controllare dimensioni serializzate,
`max text repl size`, Unicode, segmenti, permessi e crescita del log.
Il test live richiede una piattaforma CES supportata; SQL Linux non la prova.

**Alternative**: un publisher di replay coprirebbe il gap ma è escluso.

## R4 - Analisi e Service Bus

**Decisione**: adapter Agent Framework, schema strutturato ed evidenza
verbatim; successo non vuoto pubblica un evento V3 tramite EventBus Muflone
su Service Bus, successo vuoto viene scartato, errore è visibile. Nessun job
o outbox. SantaClaus usa peek-lock e commit inbox prima del complete;
`EventId` deriva dal fatto e `WishId` da evento/ordinale.

**Motivo**: il consumer SantaClaus attuale non supporta l'evento Muflone e
sarà sostituito. I dati V3 non richiedono stagione, assente nel fatto.
Una riconsegna con lo stesso ID e contenuto diverso deve essere trattata
come conflitto visibile, non come un secondo effetto.

**Alternative**: la precedente outbox darebbe recupero ma è esclusa.

## R5 - Ambiente iniziale

**Decisione**: il maintainer ha chiarito che la demo parte da zero in un
ambiente dedicato vuoto; non sono richieste migrazione o verifiche di
transizione dei dati precedenti. Nessuna autorizzazione a cancellare
database o risorse già esistenti.

**Motivo**: la migrazione storica non aggiunge valore alla demo; CES non
pubblica dati preesistenti. Se si volessero usare dati esistenti, sarebbe
necessaria una pianificazione separata conforme alla costituzione.

**Alternative**: reset di risorse condivise e migrazione di dati pregressi
non rientrano nella richiesta.
