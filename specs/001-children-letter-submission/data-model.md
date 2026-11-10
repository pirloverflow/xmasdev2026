# Data Model: Children - Invio delle letterine

## Confini

Children possiede tutti i dati sotto descritti. Database applicativo
`saas`, SQL Server 2025 locale tramite integrazione Aspire Azure SQL,
schema `dbo`, un solo `ChildrenDbContext` in Infrastructure.
Il SQL Server 2022 privato dell'emulatore non ospita nessuna di queste
tabelle. Nessuna relazione o query verso dati SantaClaus.

Non si adotta event sourcing: lo stato corrente della letterina e'
persistito insieme alla richiesta e all'evento pubblico immutabile.

## Modello di dominio

### Letter

Aggregate root derivato da `Muflone.Core.AggregateRoot`.

| Campo | Tipo logico | Regola |
|-------|-------------|--------|
| Id | `LetterId`, derivato da `DomainId` | UUID rappresentato in formato `D`; stabile |
| ChildName | stringa Unicode | Obbligatoria, non solo whitespace; valore sintetico originale |
| ChildEmail | stringa Unicode | Obbligatoria, email sintatticamente valida; valore sintetico originale |
| OriginalText | stringa Unicode | Obbligatoria, non solo whitespace; nessun trimming/troncamento |
| SubmittedAt | istante UTC | Assegnato dal sistema una volta sola |
| Version | intero Muflone | 1 dopo l'unica transizione di invio |

`Submit` genera un evento interno `LetterSubmitted` e ne applica lo stato
tramite `Register<T>`/`RaiseEvent`. Il dominio verifica gli invarianti dei
valori ma non conosce HTTP, SQL, broker, serializzazione o DI.
L'evento interno non e' il contratto di integrazione.

La factory di reidratazione ripristina stato/versione senza `RaiseEvent`,
senza incrementare Version e senza eventi non committati. I test coprono
creazione, rifiuto valori invalidi e round-trip dello snapshot.
Muflone `IAggregate.ClearUncommittedEvents` solo dopo commit riuscito.

Non creare un'aggregate AnagraficaBambino: nome/email appartengono al
contenuto inviato, non attestano un'identita' e non richiedono un account.

## Modello relazionale Infrastructure

Usare tipi di persistenza separati dall'aggregate Muflone. Mapping tramite
`IEntityTypeConfiguration<T>`, senza attributi EF sui tipi di dominio.
Tutte le foreign key usano `DeleteBehavior.NoAction`: nessuna cancellazione
a cascata di letterine, richieste o storia e nessun percorso multiplo di
cascade delete non supportato da SQL Server.

### dbo.ChildrenLetters

| Colonna | Tipo SQL | Vincolo |
|---------|----------|---------|
| LetterId | uniqueidentifier | PK |
| ChildName | nvarchar(max) | NOT NULL |
| ChildEmail | nvarchar(max) | NOT NULL |
| OriginalText | nvarchar(max) | NOT NULL |
| SubmittedAtUtc | datetimeoffset | NOT NULL, offset UTC |
| AggregateVersion | int | NOT NULL, valore iniziale 1 |

Nessun indice unico per email, nome o contenuto. I limiti dei messaggi sono
verificati sul payload evento, non mediante lunghezze arbitrarie dei campi.
La letterina inviata e' immutabile in questa feature.

### dbo.ChildrenSubmissionRequests

| Colonna | Tipo SQL | Vincolo |
|---------|----------|---------|
| RequestId | uniqueidentifier | PK, valore di `Idempotency-Key` |
| LetterId | uniqueidentifier | UNIQUE, FK a ChildrenLetters |

Una richiesta registrata corrisponde a una letterina. Non salvare richieste
fallite o record `Pending` in transazioni separate: nessuna chiave bloccata
da un processo morto prima della registrazione.
Il risultato originale deriva da LetterId e SubmittedAtUtc della letterina,
senza memorizzare una seconda rappresentazione divergente.

Il confronto del payload usa i valori originali della letterina, con
semantica ordinale .NET; non affidarlo alla collation SQL case-insensitive.
Non introdurre scadenza o pulizia delle chiavi durante questa feature.

### dbo.ChildrenIntegrationEvents

| Colonna | Tipo SQL | Vincolo |
|---------|----------|---------|
| EventId | uniqueidentifier | PK |
| LetterId | uniqueidentifier | UNIQUE, FK a ChildrenLetters |
| RequestId | uniqueidentifier | UNIQUE, FK a ChildrenSubmissionRequests |
| EventType | nvarchar(128) | `children.letter-submitted.v1` |
| OccurredAtUtc | datetimeoffset | Stesso istante di SubmittedAtUtc |
| PayloadUtf8 | varbinary(max) | JSON completo, massimo 131072 byte |
| TraceParent | nvarchar(256), nullable | Contesto W3C validato; mai header arbitrari |
| TraceState | nvarchar(512), nullable | Contesto W3C valido, se presente |

L'envelope contiene anche gli identificatori di correlazione e causazione;
vedere [contratto evento](contracts/integration-event.md).
La rappresentazione viene generata una volta prima del commit e riutilizzata
senza riserializzazioni fra i tentativi. I metadati generati hanno forma
e lunghezza fisse: una nuova richiesta con lo stesso testo non cambia
arbitrariamente il criterio di dimensione. Serializzare l'istante UTC
con sette cifre frazionarie e suffisso `Z`, UUID in formato `D`.

Queste righe sono append-only. Infrastructure rifiuta modifiche e
cancellazioni di record evento nei percorsi di salvataggio; i test
verificano che i retry modifichino solo lo stato di consegna.

### dbo.ChildrenOutboxDeliveries

| Colonna | Tipo SQL | Vincolo |
|---------|----------|---------|
| EventId | uniqueidentifier | PK e FK a ChildrenIntegrationEvents |
| State | nvarchar(16) | Pending, InFlight, Published oppure Blocked |
| AttemptCount | bigint | Iniziale 0 |
| NextAttemptAtUtc | datetimeoffset | Istante del prossimo tentativo |
| LeaseId | uniqueidentifier, nullable | Proprietario dell'attuale tentativo |
| LeaseUntilUtc | datetimeoffset, nullable | Scadenza rivendicazione |
| PublishedAtUtc | datetimeoffset, nullable | Solo dopo acknowledgement del broker |
| LastErrorCode | nvarchar(128), nullable | Codice safe, non messaggio eccezione/payload |
| RowVersion | rowversion | Token di concorrenza EF |

Indice su State e NextAttemptAtUtc per selezionare lavoro disponibile.
La rivendicazione verifica RowVersion; la conclusione verifica anche LeaseId.
Un lease scaduto permette il recupero dopo il crash. Un vecchio dispatcher
non puo' sovrascrivere una rivendicazione successiva.

```text
Pending -> InFlight -> Published
             |
             +-> Pending (guasto transitorio, backoff)
             +-> Blocked (guasto permanente/configurazione, visibile)
InFlight con lease scaduto -> nuovo tentativo
Blocked -> nuovo tentativo dopo correzione, senza un nuovo evento
```

Le righe Blocked sono riprovate a intervalli piu' lunghi, con logging
esplicito. Non esiste un numero di tentativi dopo cui l'evento sparisce.
Il record rimane immutato anche in caso di blocco o riavvio.

## Transazione e idempotenza

1. Validare forma della richiesta, UUID e tipi dei campi. Cercare una richiesta
   gia' registrata: stessi dati restituiscono l'esito originale, dati diversi
   danno conflitto prima di applicare nuove validazioni di contenuto/dimensione.
   Per nuove chiavi validare i valori. Anche in concorrenza la decisione
   finale e' la chiave SQL.
2. Per una nuova richiesta creare aggregate, evento e delivery Pending.
   Verificare i byte serializzati; oltre soglia nessuna riga viene salvata.
3. Un solo `SaveChangesAsync` registra le quattro righe correlate.
4. Se la chiave richiesta e' gia' stata inserita da un concorrente, annullare
   l'intera unita e rileggere il vincitore con un nuovo contesto.
5. Se l'acknowledgement del commit SQL e' perso, tentare la lettura durevole.
   Se non verificabile, ritornare esito ignoto: il client riusa la stessa
   richiesta. Non emettere un secondo evento logico.

Solo violazioni di unicita pertinenti sono trattate come gare idempotenti;
altre eccezioni vengono propagate e segnalate. Il retry transitorio EF
riutilizza gli identificatori dell'operazione ma non un ChangeTracker
potenzialmente compromesso.

## Stato UI e diagnostica

```text
Editing -> Sending -> Confirmed
              +-> Rejected (validazione/dimensione/conflitto)
              +-> Failed (rollback noto)
              +-> Unknown (timeout/esito non verificabile)
Unknown/Failed -> Sending con medesima richiesta e payload
Confirmed -> Editing solo tramite nuovo invio esplicito
```

La coppia richiesta/payload rimane in sessionStorage fino all'esito noto
o alla scelta esplicita di una nuova letterina. Con esito ignoto non si
modifica silenziosamente il payload di un retry; prima si ritenta l'originale
o si sceglie consapevolmente un nuovo invio, segnalando il rischio di due
letterine distinte. Dopo rifiuto certo senza registrazione e' possibile
correggere il form.

Diagnostica: RequestId prima della registrazione; LetterId ed EventId
quando disponibili, trace context su HTTP e tentativi di pubblicazione.
Mai nome, email, testo, payload evento o connection string in log/span.

## Migrazioni e dati di prova

Migration iniziale EF generata in
`src\Pirloverflow.SaaS.Migrations\Children\Migrations`, con snapshot del
modello e history EF dedicata `dbo.__EFMigrationsHistory_Children`.
Tale history non e' una tabella di business di un altro modulo.
Nessun `EnsureCreated`, SQL manuale o migrazione EventStoreContext.

Campioni soltanto sintetici: nome `Bambino Demo`, indirizzo
`bambino@example.invalid`, testo inventato. Il vincolo synthetic-only
e' dell'ambiente didattico: una regex non puo' certificare che un nome
sia fittizio; l'interfaccia lo segnala e la dimostrazione usa fixture
controllate senza verifica o invio di email.
