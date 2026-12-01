# Research: Persistenza delle letterine guidata dagli eventi

**Date**: 2026-12-01
**Scope**: fase di progettazione; nessuna modifica applicativa o a repository esterni.

## Evidence and limits

- NuGet espone `Muflone.Persistence.Sql` 10.3.2 come ultima release
  verificata, con provenienza dal commit
  `a5af536e850f7fbd6018d2ea223192f4b5a866a8`.
- Il package targetta net10.0, EF Core 10.0.14 e Muflone 10.2.2;
  il repository usa net11.0, EF11 e la stessa versione Muflone.
- API controllate con `dotnet-inspect`; sorgenti confrontati al commit
  riportato dal package. Una ricerca separata ha verificato release,
  writer, dispatcher ed extension point pubblici.
- Una prova C# isolata, fuori dal repository, ha caricato il package reale
  con EF11: modello combinato, factory, alias scoped e generazione DDL
  delle colonne calcolate sono riusciti. Non e' stata aperta una connessione SQL.
- La stessa prova ha riprodotto il fallimento della deserializzazione
  predefinita di `IDomainId` e verificato il round-trip con un converter
  Infrastructure locale, senza annotazioni nel dominio.
- Il primo avvio file-based in modalita' NativeAOT non permetteva la
  costruzione dinamica del modello EF; la prova e' poi riuscita con
  `-p:PublishAot=false`, coerentemente con gli host gestiti del repository.
- Nessun test SQL, CES o AI live e' stato eseguito. Tali verifiche sono
  gate implementativi; non si deduce compatibilita' SQL dal solo modello EF.

## RD-001 - Un solo contesto, derivato da quello del package

**Decision**: `ChildrenDbContext` estende `EventStoreContext` e aggiunge i
mapping operativi. Il tipo base e' un alias DI della stessa istanza scoped,
mai un secondo contesto registrato autonomamente.

**Rationale**: il maintainer ha contestato giustamente l'ipotesi di due
contesti. Il package espone un contesto non sealed e mapping estendibili.
La costituzione richiede un contesto Children-owned: ereditarne la base
tecnica non cambia ownership o numero di modelli migrati.

Il costruttore della libreria accetta soltanto
`DbContextOptions<EventStoreContext>`. L'adattamento delle estensioni delle
opzioni Children al costruttore pubblico delle opzioni base e' stato
verificato con la factory DI EF11. Conserva provider, history, assembly
migrazioni e interceptor anziche' duplicarne la configurazione.

**Alternatives considered**: due contesti richiederebbero complessita'
inutile e un'eccezione; usare solo il tipo base senza personalizzazione
non include mapping operativi e controlli append-only; cambiare il package
non e' autorizzato ne' necessario.

## RD-002 - Package invariato come writer effettivo

**Decision**: mantenere 10.3.2 e adattamenti locali in Infrastructure,
come selezionato dal maintainer durante la pianificazione.
Registrare concretamente `EventStoreRepository` e decorare l'effettiva
interfaccia `Muflone.Persistence.IRepository`.

**Rationale**: il writer persiste gli eventi non confermati dell'aggregato
e gestisce la propria transazione. Una volta che questa e' l'unica scrittura
autorevole, non serve coinvolgere proiezioni e job nello stesso commit.

**Alternatives considered**: riscrivere il writer in un repository
applicativo eluderebbe la richiesta; attendere una release esterna non e'
la strategia scelta; una transazione distribuita non serve.

## RD-003 - Lettura locale, ordinata e tipizzata

**Decision**: l'adapter implementa entrambi i `GetByIdAsync` con lettura
EF del modello condiviso, filtro sul tipo atteso, ordine per Version,
validazione sequenza e ricostruzione esplicita dell'aggregato.
Stream assente restituisce null; tipi e formati sconosciuti danno errore.

**Rationale**: le implementazioni esplicite dell'interfaccia nella
release lanciano `NotImplementedException`. I metodi pubblici della classe
non ordinano, non limitano correttamente la versione e costruiscono un
aggregato anche se lo stream e' assente.

La lettura usa un'allowlist chiusa di eventi e un converter di ID locale.
Non utilizza `Type.GetType` su nomi arbitrari provenienti dai metadata,
ne' modifica globalmente `JsonConvert.DefaultSettings`.
Il serializer predefinito della libreria non ricostruisce da solo
la proprieta' base `AggregateId` di tipo `IDomainId`.

**Alternatives considered**: usare direttamente il metodo concreto non
risolve ordinamento o formato; converter nel Domain aggiungerebbe una
dipendenza di serializzazione; configurazione JSON globale avrebbe effetti
trasversali non necessari.

## RD-004 - Idempotenza nel vero event store

**Decision**: passare RequestId come CommitId nel save e aggiungere al
modello una colonna shadow calcolata persistita `RegistrationRequestId`
estratta da `Metadata.CommitId`. Un indice univoco filtrato sulle righe
iniziali dell'aggregato Letter impedisce due accettazioni della stessa
richiesta. Un secondo indice protegge aggregato/versione.

**Rationale**: CommitId da solo e' un header, non un vincolo del package.
La riga aggiunta dal package contiene gia' i metadata nel medesimo INSERT:
la colonna calcolata evita un secondo writer o una proiezione sincrona
solo per garantire la deduplicazione.

Il filtro dell'indice usa colonne normali (`AggregateName`, `Version`),
non la colonna calcolata; il vincolo di validita' rende non nullo il
RequestId iniziale. Conteggio, filtro, determinismo della computed column
e concorrenza devono essere provati su SQL reale.

**Alternatives considered**: proiezione asincrona come deduplicatore ha
una race; ID aggregato derivato dalla richiesta complicherebbe la
preservazione degli ID legacy senza risolvere il confronto del body;
lock in memoria non protegge istanze multiple.

## RD-005 - Bus locale rapido e handoff durevole recuperabile

**Decision**: bus locale come segnale coalescibile, listener eseguito dal
processore di registrazione e proiezioni/job salvati in un'unica transazione.
Il fatto nel vero event store resta l'unica coda autorevole prima dell'handoff.
Il job identificato dal DomainEventId e' anche ricevuta durevole della
presa in carico. Le proiezioni ricostruibili non sostituiscono tale ricevuta.

**Rationale**: il package pubblica dopo commit e avanza una posizione
globale; il dispatcher di startup non e' un recupero continuo e puo'
saltare fallimenti precedenti. Il suo reader ha inoltre il problema degli ID.
Non registrare quel dispatcher e non usare la sua posizione per decisioni
di affidabilita'. Conservare la tabella companion per le scritture del package.

Scansioni ripetute con anti-join sulle ricevute, ordinate e limitate per
sweep, recuperano anche notifiche perse, commit fuori ordine e guasti
seguiti da altri eventi riusciti. Un segnale perso/coalesciuto non perde
un fatto; la scansione periodica ne garantisce la riscoperta.
I job terminali vengono conservati: una loro eventuale futura retention
richiederebbe prima una ricevuta equivalente, fuori scope di questa feature.

**Alternatives considered**: AI nel listener sincrono allungherebbe il
POST; job sincrono al bus legherebbe la conferma alle proiezioni;
checkpoint identity permanente e dispatcher solo all'avvio non bastano.

## RD-006 - Distinguere commit del fatto da notifica e checkpoint

**Decision**: risolvere concorrenza e guasti post-commit rileggendo la riga
autorevole con una nuova istanza del contesto. Confermare solo quando
identita' e contenuto sono provati; se non verificabili, esito unknown.

**Rationale**: `SaveAsync` puo' fallire durante pubblicazione o aggiornamento
posizione dopo avere gia' svuotato gli eventi non confermati. L'eccezione
non e' prova di rollback. Non ripetere ciecamente il save dell'istanza
gia' modificata e non attribuire il risultato a una vista eventualmente stale.

**Alternatives considered**: ogni eccezione come rollback produce false
informazioni; ignorare tutte le eccezioni produce falsi successi.
Traduzione dei guasti attesi, log safe e verifica del fatto sono obbligatori.

## RD-007 - Preservare il worker mantenendo proiezioni compatibili

**Decision**: il listener proietta il medesimo evento in Letters,
SubmissionRequests e DomainEvents e crea il job insieme. Il worker
esistente conserva join, lease, retry, fencing ed eventi V2.

**Rationale**: `ChildrenDomainEvents` diventa una rappresentazione derivata,
non un secondo event store. E' prodotta dal fatto originale con gli stessi
ID e mantiene compatibili job e diagnostica senza accessi cross-module.
Il formato pubblico non coincide con il formato privato Muflone.

**Alternatives considered**: riscrivere il worker per leggerne direttamente
il formato privato espanderebbe il refactor; due writer autorevoli
continuerebbero il problema precedente.

## RD-008 - Conversione senza reset o rielaborazione storica

**Decision**: migrazione schema additiva e conversione dati separata
tramite SQL set-oriented revisionato nella pipeline EF. Nessun SaveAsync
o dispatch durante la conversione.

Fatti gia' esistenti: conservarne ID, versione e payload, con metadata
di formato legacy espliciti che il reader locale sa interpretare.
Lettere piu' vecchie senza fatto originale: registrare un distinto
`LetterHistoryImported` tecnico, marcato snapshot legacy, non fingere
che un `LetterRegistered` sia esistito. Preservare null e stato originari,
senza inventare bambino, stagione o desideri. Questo fatto non alimenta AI.

Il cambio richiede quiescenza dei writer e verifica preliminare delle
relazioni. Snapshot legacy ancora in attesa di percorsi non migrabili
bloccano l'attivazione, senza cancellazioni o assunzioni sugli esiti.
Le cronologie gia' strutturate e i job non terminali restano recuperabili.

**Rationale**: costruttori protetti/internal del modello non richiedono
reflection o un writer runtime alternativo per il backfill. SQL in una
migration dati e' giustificato dalla conversione insiemistica tra formati
gia' persistiti, consentita da DB-002 e DB-006.

**Alternatives considered**: reset non autorizzato; replay con SaveAsync
avrebbe effetti collaterali; derivare fatti di business mai registrati
inventerebbe una storia; rollback distruttivo dopo nuovi invii perderebbe dati.

## RD-009 - Configurazione e confini

**Decision**: migrazioni Children centralizzate e connessione canonica
invariate; nessuna nuova risorsa Aspire. Override del logging del contesto
del package, host responsabile dei logger.

**Rationale**: il metodo helper del package usa una propria chiave di
configurazione e registra il dispatcher non scelto. La registrazione
manuale usa extension point pubblici senza dipendere da dettagli privati.
Il recupero interno non sostituisce la propagazione CES esterna.

**Alternatives considered**: helper predefinito, schema bootstrap e nuovo
host aumenterebbero superficie e violerebbero i vincoli gia' approvati.

## Sources

- [NuGet versions](https://api.nuget.org/v3-flatcontainer/muflone.persistence.sql/index.json)
- [Release provenance](https://api.nuget.org/v3/registration5-semver1/muflone.persistence.sql/10.3.2.json)
- [Package writer and reader](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/a5af536e850f7fbd6018d2ea223192f4b5a866a8/src/Muflone.Persistence.Sql/Persistence/EventStoreRepository.cs)
- [Package context](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/a5af536e850f7fbd6018d2ea223192f4b5a866a8/src/Muflone.Persistence.Sql/EventStoreContext.cs)
- [Mapping](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/a5af536e850f7fbd6018d2ea223192f4b5a866a8/src/Muflone.Persistence.Sql/Mappings/EventStoreMapping.cs)
- [Dispatcher](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/a5af536e850f7fbd6018d2ea223192f4b5a866a8/src/Muflone.Persistence.Sql/Dispatcher/EventDispatcher.cs)
- [Dispatcher hosted service](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/a5af536e850f7fbd6018d2ea223192f4b5a866a8/src/Muflone.Persistence.Sql/Dispatcher/EventDispatcherHostedService.cs)
- [Serialization helper](https://github.com/CQRS-Muflone/Muflone.Persistence.SQL/blob/a5af536e850f7fbd6018d2ea223192f4b5a866a8/src/Muflone.Persistence.Sql/Helpers/RepositoryHelper.cs)
- [Actual IRepository](https://github.com/CQRS-Muflone/Muflone/blob/af6b5acd9a8b2c5981bac125f0be9f344272d061/src/Muflone/Persistence/IRepository.cs)
- [Aggregate replay](https://github.com/CQRS-Muflone/Muflone/blob/af6b5acd9a8b2c5981bac125f0be9f344272d061/src/Muflone/Core/AggregateRoot.cs)
- `.specify\memory\constitution.md`, DB-001 through DB-009.
- `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterEventStore.cs`
- `src\Children\Pirloverflow.SaaS.Children.Infrastructure\Persistence\EfLetterAnalysisWorkStore.cs`
- `src\Children\Pirloverflow.SaaS.Children.Infrastructure\ChildrenDbContext.cs`
- `src\Pirloverflow.SaaS.Migrations\DesignTime\ChildrenMigrationContextFactory.cs`
- `specs\003-refactor-children-letters\plan.md` and `data-model.md`.
