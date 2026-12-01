# Internal Contract: Persistence and Domain-Event Handoff

Questo contratto descrive confini interni Children, non una nuova API
pubblica o un nuovo contratto tra bounded context.

## 1. Actual repository

L'interfaccia e' `Muflone.Persistence.IRepository`, non un'interfaccia
locale con lo stesso nome. Overload verificati in Muflone 10.2.2:

- `GetByIdAsync<TAggregate>(IDomainId, CancellationToken)`;
- `GetByIdAsync<TAggregate>(IDomainId, long version, CancellationToken)`;
- `SaveAsync(IAggregate, Guid commitId, CancellationToken)`;
- `SaveAsync(IAggregate, Guid commitId, Action<IDictionary<string, object>> updateHeaders, CancellationToken)`.

Il binding e' un adapter scoped che compone il concreto
`Muflone.Persistence.Sql.Persistence.EventStoreRepository`.
Entrambi i save arrivano a quel writer; nessun INSERT alternativo runtime.
L'adapter non invoca le letture esplicite non implementate del package.
Entrambi gli overload arricchiscono gli header con ID del fatto,
formato e schema. Una callback aggiuntiva non puo' alterare CommitId,
DomainEventId o altri metadata riservati in modo incoerente con l'aggregato;
la validazione avviene prima del writer.

### Read semantics

- Solo aggregati/eventi esplicitamente supportati; altri tipi danno errore.
- Stream assente: null, mai un aggregato vuoto.
- Filtro su identita' e tipo di aggregato; ordine esplicito per Version.
- Overload senza versione: ultima versione coerente.
- Versione finita: applicare solo eventi fino alla versione richiesta;
  versione non positiva o non disponibile produce errore esplicito.
- Duplicati, gap, tipi/formati sconosciuti o identita' incoerenti producono
  errore senza restituire un aggregato parziale.
- Reidratazione senza nuovi fatti, ID, notifiche, job o AI.

Il reader e' locale e tipizzato; valida l'allowlist prima della
deserializzazione e risolve `IDomainId` con converter Infrastructure.
Nessun converter o attributo di persistenza aggiunto al Domain.

## 2. Registration command

Il comando conserva RequestId e il body pubblico corrente.
`Letter.Register` produce l'evento reale da salvare, non soltanto un DTO
dal quale il repository ricrea un fatto indipendente.
Prima del save:

1. Cercare RequestId nello store autorevole, tra le righe iniziali
   dell'aggregato Letter, tramite RegistrationRequestId.
2. Se esiste, confrontare il body originale con la stessa semantica/hash
   corrente: stesso contenuto = Replay, contenuto diverso = Conflict.
3. Validare il nuovo input e le precondizioni esistenti.
4. Salvare l'aggregato passando RequestId come CommitId e metadata coerenti.

Una violazione di unicita' concorrente porta a nuova lettura del fatto
vincente. Il body hash non include revisione AI, metadati trace o stagione
configurata al momento del retry. Una nuova richiesta rimane distinta.

### Commit outcome

- Save riuscito: Registered, senza attendere proiezioni o analisi.
- Guasto dopo T1: una nuova lettura prova la riga e il contenuto.
  Se la riga e' del candidato, Registered; se e' un vincitore identico,
  Replay; se il body differisce, Conflict.
- Rollback certo prima della durabilita': esito non registrato.
- Impossibile provare l'esito: Unknown e richiesta di retry con la stessa
  chiave; mai successo presunto o falso rollback.

Infrastructure traduce i guasti di persistenza attesi in errori
applicativi safe; Application non dipende da SqlClient o EF.
Cancellazione e guasti non classificati non vengono assorbiti in catch
generici. Ogni recupero dopo errore usa un contesto nuovo, non il tracker
con un INSERT fallito o un aggregato gia' svuotato.

## 3. Domain notification

`ChildrenDomainEventBus : IEventBus` e' locale alla WebApi.
Il package lo invoca dopo il commit con tipo generico anche `DomainEvent`:
il routing deve riconoscere il tipo concreto runtime.

Il bus segnala disponibilita' a un processore in background e ritorna
senza attendere proiezioni o AI. Il segnale puo' essere coalesciuto:
non trasporta l'unica copia del fatto e non attesta la creazione del job.
La scansione periodica dello store e' sempre attiva.
Coalescenza e guasti sono osservabili senza payload nei log.

Non registrare `EventDispatcherHostedService` del package. Nessun
publisher Event Hubs o Service Bus viene aggiunto a questo bus interno.

## 4. LetterRegistered listener

`LetterRegisteredHandler` implementa
`IDomainEventHandlerAsync<LetterRegistered>` e delega la transazione a
`ILetterRegistrationProjection`. Il processore invoca questo stesso handler
sia dopo il segnale sia nel recupero periodico.

Input verificato: DomainEventId, LetterId, RequestId, StreamVersion,
SchemaVersion, dati originali, stagione e bambino, UTC e trace opzionale.
Metadati e payload devono concordare; fatti non supportati restano
osservabili e non sono marcati elaborati.

La transazione:

1. Se il job coerente esiste, la presa in carico e' gia' avvenuta:
   termina senza modificarlo.
2. Altrimenti verifica le eventuali proiezioni gia' ricostruite e crea
   quelle mancanti e il job Pending nella stessa transazione.
3. Crea PlannedIntegrationEventId solo nel primo handoff riuscito.
4. Su race, rilegge l'esito vincente e verifica identita'/contenuto;
   divergenze o dati parziali sono errori, non un replay riuscito.

Un job Completed, Discarded, Leased o Blocked non viene resettato dal listener.
La selezione delle registrazioni da recuperare e' definita nel
[data model](..\data-model.md), inclusi sweep e commit fuori ordine.

La ricostruzione delle sole viste non richiama questo handler di handoff:
applica la trasformazione di proiezione senza creare o riaprire job,
senza pubblicare notifiche e senza modificare gli eventi di integrazione.
Lo stato operativo gia' durevole viene preservato. Eventuali nuovi lavori
mancanti vengono recuperati solo dal percorso di handoff ordinario.
Una vista ricostruita senza job non esclude il fatto dal recupero:
la ricevuta e' sempre il job, che viene conservato anche dopo la conclusione.

## 5. History import

Il reader distingue `MufloneJsonV1`, `ChildrenLegacyRegisteredV1` e
`ChildrenLegacySnapshotV1`. Il formato non e' dedotto provando serializer
diversi dopo un errore: e' dichiarato e validato nei metadata.

Il fatto tecnico `LetterHistoryImported` ricostruisce lo stato legacy
senza avviare AI o inviare eventi. Non e' un contratto pubblico.
Il backfill opera solo nella migration dati, senza pubblicazione e con
verifica preventiva degli invarianti.
