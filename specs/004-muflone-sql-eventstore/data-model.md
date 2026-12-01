# Data Model: Persistenza delle letterine guidata dagli eventi

## Ownership and model

Unico `ChildrenDbContext`, derivato da `Muflone.Persistence.Sql.EventStoreContext`,
in Infrastructure. Migrazioni e history Children esistenti. Tutte le tabelle
in `dbo`, senza FK/query verso SantaClaus. Le proiezioni non certificano la
durabilita' di un nuovo invio: lo fa `ChildrenEventStore`.

## 1. Letter and private events

L'aggregato conserva i campi e le validazioni attuali:
LetterId, RequestId, ChildReference, SeasonYear, ChildName, ChildEmail,
OriginalText, SubmittedAtUtc e Version. La registrazione produce un
`LetterRegistered : DomainEvent`; MessageId identifica stabilmente il fatto,
AggregateId corrisponde a LetterId, correlation ID a RequestId.
La versione dell'evento iniziale e dello stream e' 1.

`Apply` ripristina esplicitamente entrambi gli ID dell'aggregato, oltre allo
stato. La rilettura non chiama `RaiseEvent`, non genera nuovi ID e lascia
vuota la collezione degli eventi non confermati. Tutti i campi autorevoli
sono contenuti nel fatto o nei suoi metadata registrati.

`LetterHistoryImported` e' un distinto fatto tecnico per gli snapshot
precedenti al salvataggio di domain event. Conserva identita', richiesta,
originali, timestamp e valori opzionali effettivamente presenti, con
provenienza `LegacySnapshot`. Una letterina importata non viene interpretata
come una nuova registrazione da analizzare. I campi mai registrati restano
esplicitamente assenti nello stato legacy; le regole del nuovo invio
continuano a richiedere i valori obbligatori.

## 2. ChildrenEventStore - authoritative

Entita' `Muflone.Persistence.Sql.Models.EventStore`, rimappata senza fork.

| Campo | Tipo e regola |
|-------|---------------|
| MessageId | nvarchar(36), PK del package. Nuovi save: generato dal writer. |
| AggregateId | nvarchar(36), valore di LetterId. |
| AggregateName | nvarchar(250), `letter` per l'aggregato attuale. |
| AggregateType | nvarchar(250), tipo CLR dell'aggregato; allowlist. |
| EventType | nvarchar(250), nome evento privato, non contratto V2. |
| Data | varbinary(max), UTF-8 del payload; formato esplicito nei metadata. |
| Metadata | varbinary(max), UTF-8 JSON dei metadata del commit/evento. |
| Version | int positivo, versione dello stream. |
| CommitPosition | bigint identity, ordine di scansione, non prova dell'ordine di commit. |
| RegistrationRequestId | uniqueidentifier nullable, shadow computed persisted da Metadata.CommitId. |
| DomainEventId | uniqueidentifier nullable, shadow computed persisted da Metadata.DomainEventId. |

MessageId della riga e MessageId del domain event **non coincidono
necessariamente**: il package genera il primo separatamente. Le correlazioni
del job usano sempre DomainEventId, non un GUID generato dal listener.

Metadata obbligatori per nuovi fatti:

- `CommitId = RequestId`, `CommitDate`, `AggregateClrTypeName`,
  `EventClrTypeName`, gia' supportati dal package;
- `DomainEventId = domainEvent.MessageId`;
- `PayloadFormat = MufloneJsonV1`, `SchemaVersion = 1`;
- `TraceParent` e `TraceState` quando presenti e validi.

Non includere contenuti o email negli header aggiuntivi.
Il reader accetta solo formati ed eventi registrati nell'allowlist.

### Constraints and indexes

- Unicita' di `(AggregateName, AggregateId, Version)`.
- Unicita' di `RegistrationRequestId` sulle righe con
  `AggregateName = 'letter' AND Version = 1`.
- Per queste righe, RequestId deve essere non nullo e non vuoto.
- DomainEventId valido e coerente con il payload per i tipi gestiti;
  unicita' dell'ID logico nei fatti gestiti.
- Indice per scansione di registrazioni ordinate per CommitPosition.
- Vincoli di lunghezza e mapping ereditati dal package.

La computed column estrae il GUID con
`TRY_CONVERT(uniqueidentifier, JSON_VALUE(CONVERT(varchar(max), [Metadata]), '$.CommitId'))`.
Metadata riservati usano chiavi e valori GUID ASCII. La DDL e' stata
generata nel probe; la creazione dell'indice e le race vanno provate su SQL.
Non mettere la computed column nel predicato del filtered index.

Proteggere la tabella da UPDATE/DELETE nel contesto e nei permessi runtime.
Il writer runtime aggiunge soltanto fatti; eventuali istruzioni di
conversione appartengono alla pipeline migration e non a un repository alternativo.
Non aggiungere FK dallo stream a proiezioni o job: T1 deve poter commettere
prima che tali righe esistano.

## 3. ChildrenEventStorePosition - compatibility only

Entita' `EventStorePosition` del package, rimappata nel medesimo modello.
Il writer puo' aggiornarla dopo la notifica; nessuna decisione applicativa
di deduplicazione, readiness dell'analisi o recupero dipende da questa tabella.
Non registrare il dispatcher globale che la usa come unico checkpoint.

## 4. Existing projections and job

Schema esistente preservato:

| Tabella | Ruolo dopo il refactor |
|---------|-----------------------|
| ChildrenLetters | Proiezione dei dati originali; non prova dell'accettazione. |
| ChildrenSubmissionRequests | Proiezione della richiesta e del body hash; non deduplicatore autorevole. |
| ChildrenDomainEvents | Proiezione compatibile del fatto, ricostruibile. |
| ChildrenLetterAnalysisJobs | Lavoro durevole e ricevuta di handoff, stesso lease e fencing. |
| ChildrenRegisteredWishes | Desideri prodotti dall'analisi esistente. |
| ChildrenIntegrationEvents | Contratto pubblico V2 immutabile; unica tabella pubblica soggetta a CES. |

Il listener produce le prime tre proiezioni e il job nella stessa
transazione. Il job, non l'esistenza di una proiezione, certifica la presa
in carico: una ricostruzione delle sole viste puo' precederlo.
Tutti i job, anche terminali, vengono conservati per deduplicare il replay.
La loro cancellazione richiederebbe prima una ricevuta durevole equivalente,
non prevista da questa feature.

`PlannedIntegrationEventId` viene generato una sola volta nel primo handoff
riuscito; un conflitto concorrente conserva il valore vincente.
Nello storico rimane quello gia' presente. Revisioni e retry non lo rigenerano.

Gli stati del job restano:

```text
Pending / RetryWaiting due -> Leased
Leased -> Completed / Discarded / RetryWaiting / Blocked
Leased expired -> Leased con nuovo token
Blocked -> Pending solo con revisione operativa nuova
```

Completed e Discarded non si riaprono per invio ripetuto, replay o cutover.
L'AI resta fuori da qualsiasi transazione.

La ricostruzione delle sole proiezioni riusa la trasformazione del fatto
ma non l'operazione che crea il job. Mantiene i record di workflow,
riconcilia le viste per identita' e non produce notifiche o nuovi eventi.
Non cancellare proiezioni referenziate da job vivi per ricostruirle;
ogni manutenzione mantiene i vincoli e le evidenze operative.

## 5. Reliable recovery without a global cursor

Il processore legge solo LetterRegistered autorevoli non ancora presenti
nella tabella dei job. L'anti-join usa il DomainEventId indicizzato,
non una deserializzazione JSON di tutte le righe per ogni verifica.

Ogni sweep:

1. Fotografa il massimo CommitPosition attualmente visibile.
2. Legge pagine ordinate fino a tale limite, iniziando da zero e saltando
   gli eventi con ricevuta di handoff gia' presente.
3. Tenta ciascun fatto tramite lo stesso listener idempotente. Il cursore
   locale avanza anche dopo un fallimento osservato, per non affamare i successivi.
4. Termina lo sweep, attende il segnale o il timeout e riparte da zero.

Il cursore locale non e' persistito e non certifica elaborazione.
Una transazione con identity bassa che commette tardi, un crash o una
notifica coalesciuta vengono recuperati allo sweep successivo.
Nessuna nuova coda infrastrutturale e nessuna tabella di checkpoint
autorevole aggiuntiva sono necessarie.

## 6. Atomic boundaries

- **T1**: il package salva i fatti non confermati. Il relativo INSERT
  comprende metadata e chiavi calcolate: deduplicazione atomica.
- **T1-post**: segnale locale e posizione del package; un loro fallimento
  non annulla T1. Rileggere la riga autorevole per risolvere l'esito.
- **T2**: listener, proiezioni e job in una transazione Children.
  Rollback lascia il fatto selezionabile dal recupero.
- **T3/T4**: claim e conclusione AI esistenti, con lease/rowversion.
  Evento V2 e completamento rimangono atomici.
- **Transport**: CES e forwarding esistenti; nessun nuovo sender nel percorso di invio.

Non condividere una transazione pendente T1 con il listener. Un solo
tipo di DbContext non significa un'unica istanza globale: il listener
usa una nuova istanza per la propria unita' di lavoro.

## 7. Historical conversion

La migration dati e' eseguita solo con vecchi writer/worker quiescenti:

1. Validare unicita', FK, formati, versioni e corrispondenza eventi/job.
2. Per ogni vecchio DomainEvents copiare payload UTF-8 e identita' nel
   nuovo store, con `PayloadFormat = ChildrenLegacyRegisteredV1`.
   Il reader riusa il serializer versionato attuale, ripristinando
   MessageId e trace dai metadata storici.
3. Per lettere senza fatto originale importare uno snapshot tecnico
   distinto, con `PayloadFormat = ChildrenLegacySnapshotV1`, senza
   colmare valori assenti o creare lavori AI.
4. Riutilizzare RequestId, LetterId, hash, correlazioni e stati presenti.
   Gli ID tecnici mai esistiti sono assegnati una sola volta al primo
   INSERT; la ripetizione riconosce le righe gia' convertite.
5. Non modificare o reinserire ChildrenIntegrationEvents, job terminali
   o prove di consegna. Nessuna chiamata al bus.
6. Verificare conteggi, unicita' e confronto semantico dei payload, incluso
   Unicode, prima di abilitare il nuovo writer.

Mantenere le tabelle vecchie; nessuna migration Down distruttiva dopo il
primo nuovo invio. Errori o lavori legacy ancora non convertibili bloccano
il cutover con report safe; non vengono ignorati o cancellati.
