# Data Model: Refactor dell'invio delle letterine

## Ownership and persistence

Tutti i dati di business appartengono a Children e passano da
`ChildrenDbContext` in Infrastructure, EF Core SqlServer, schema `dbo`.
Le migrazioni generate risiedono in `src\Pirloverflow.SaaS.Migrations\Children`.
Nessuna FK o query verso SantaClaus; nessun nuovo DbContext event-store condiviso.
L'adapter usa Blob solo per checkpoint/ownership, non conserva letterine lì.

## 1. Letter aggregate

Aggregato canonico `Pirloverflow.SaaS.Children.Domain.Letters.Letter`,
basato su Muflone. Dati registrati:

| Campo | Regola |
|-------|--------|
| LetterId | UUID stabile, rappresentato dal value object esistente. |
| RequestId | UUID non vuoto dell'operazione volontaria. |
| ChildReference | UUID sintetico generato dal sistema, non identità reale. |
| SeasonYear | Configurato dall'host, 1-9999, fissato al momento dell'invio. |
| ChildName / ChildEmail | Originali; nome non blank, email sintatticamente valida. |
| OriginalText | Testo non blank, conservato senza normalizzazione o troncamento. |
| SubmittedAtUtc | Timestamp della registrazione con offset UTC. |
| Version | Versione dello stream; 1 per la registrazione iniziale. |

L'aggregato non richiede Wishes all'invio. `LetterRegistered` contiene
RequestId, ChildReference, SeasonYear, LetterId, i tre valori originali e UTC.
Il metodo di registrazione solleva un solo fatto; nessun SDK AI/EF/broker.
La reidratazione applica eventi già registrati senza RaiseEvent, incremento
di versione artificiale, nuovo job o chiamata AI. Tipi/versioni sconosciuti
producono errore esplicito; non vengono ignorati.

Il nome del nuovo fatto evita reinterpretazioni del vecchio `LetterSubmitted`
non persistito. Lo stream è fonte autorevole della registrazione;
lo stato di analisi è distinto dallo stato della letterina originale.

## 2. ChildrenDomainEvents - nuovo event store

| Campo | Tipo / vincolo |
|-------|----------------|
| DomainEventId | uniqueidentifier, PK, non vuoto. |
| LetterId | uniqueidentifier, stream ID, FK locale a ChildrenLetters. |
| RequestId | uniqueidentifier, FK locale a ChildrenSubmissionRequests. |
| StreamVersion | int positivo; unico con LetterId. |
| EventType | nvarchar(128), `children.letter-registered.v1`. |
| SchemaVersion | int, 1, allowlist esplicita di serializer. |
| OccurredAtUtc | datetimeoffset UTC. |
| PayloadJson | nvarchar(max), payload registrato completo. |
| TraceParent / TraceState | Metadati W3C validati, opzionali. |

Append-only: nessun UPDATE/DELETE attraverso EF; permessi runtime coerenti
con INSERT/SELECT. Unicità RequestId per il fatto iniziale registrato.
Replay legge stream ordinato per StreamVersion; controlla sequenza,
tipo/versione e coerenza identificatori.

Il mapping non serializza i tipi CLR arbitrariamente: contratto interno
versionato, allowlist e dati primitivi, senza assembly-qualified type names.

## 3. ChildrenLetters / ChildrenSubmissionRequests - proiezione e idempotenza

Riusare le tabelle esistenti senza cambiare i record già pubblicati.
Nuovi invii valorizzano ChildReference e SeasonYear. Il codice/versione
di registrazione distingue i record nuovi dai legacy, senza convertirli
silenziosamente in eventi storici.

`ChildrenSubmissionRequests`: RequestId PK, LetterId, RequestBodyHash,
ContractVersion. L'hash è deterministico sul body pubblico originale:
childName, childEmail, text; non include revisione del modello o Wishes.
Una stessa RequestId con stessi dati recupera la receipt originale; dati
diversi danno conflitto. Un nuovo RequestId crea una nuova letterina.

La receipt non viene ricostruita dai desideri analizzati. Cambi di stagione
o modello non cambiano la receipt di un retry già registrato.

## 4. ChildrenLetterAnalysisJobs - lavoro recuperabile

| Campo | Tipo / vincolo |
|-------|----------------|
| DomainEventId | PK e FK al fatto iniziale. |
| LetterId | uniqueidentifier, unico, FK locale. |
| PlannedIntegrationEventId | uniqueidentifier non vuoto e unico, generato nel primo commit. |
| State | Pending, Leased, RetryWaiting, Blocked, Completed, Discarded. |
| AnalysisRevision | nvarchar(128), revisione operativa applicata al ciclo. |
| AttemptCount | int, tentativi del ciclo corrente. |
| NextAttemptAtUtc | datetimeoffset nullable. |
| LeaseId / LeaseUntilUtc | token non riutilizzato e scadenza UTC nullable. |
| RowVersion | SQL rowversion per optimistic concurrency/fencing. |
| LastErrorCode | codice safe nullable, mai prompt/output/eccezione completa. |
| CompletedAtUtc | conclusione valida o scarto; nullable fino all'esito. |
| DiscardReason | `no_explicit_wishes` solo dopo analisi valida vuota. |

Index operativo su State/NextAttemptAtUtc/LeaseUntilUtc.
Il job non è streammato da CES. Completed/Discarded sono terminali:
non riaprire su replay, restart, retry POST o cambio revisione.
La PlannedIntegrationEventId resta inutilizzata per uno scarto.

### Transitions

```text
Pending / RetryWaiting due -> Leased
Leased -> Completed       (output valido non vuoto + evento SQL)
Leased -> Discarded       (output valido vuoto, nessun evento)
Leased -> RetryWaiting    (errore transiente, budget disponibile)
Leased -> Blocked         (output invalido/errore permanente/budget esaurito)
Leased expired -> Leased  (nuovo LeaseId, ripresa)
Blocked -> Pending       (revisione operativa nuova e diversa)
```

Claim e conclusione usano rowversion e LeaseId. Il commit conclusivo deve
possedere ancora un lease valido; un risultato tardivo di un worker scaduto
non aggiorna job, desideri o evento. Non tenere una transazione durante AI.
Shutdown/cancellation lascia il lavoro riprendibile, non marca Discarded.
Cambio revisione opera solo sui Blocked con revisione diversa e registra
il nuovo ciclo; non resetta lavori attivi o già conclusi.

## 5. ChildrenRegisteredWishes - risultato ammesso

Riusare la tabella esistente. WishId UUID generato dall'applicazione,
LetterId FK locale, Ordinal da 1 a N, OriginalText verbatim,
OriginalQuantityText nullable verbatim. Unicità LetterId/Ordinal.

I desideri sono ricavati da occorrenze del testo, in ordine di apparizione.
L'agente non fornisce ID o ordinali e non può approvare il regalo.
In caso di più occorrenze identiche, associare occorrenze distinte ordinate;
non deduplicare solo per testo. Quantità assente rimane null, mai un valore
numerico o default inventato.

## 6. ChildrenIntegrationEvents - contratto pubblico immutabile

Mantenere schema corrente: EventId PK, LetterId e RequestId unici,
EventType, OccurredAtUtc, PayloadJson `nvarchar(max)`, trace opzionale.
EventId coincide con PlannedIntegrationEventId.
EventType è `children.letter-submitted.v2`.
OccurredAtUtc è l'istante UTC in cui viene registrato il fatto pubblico,
distinto dalla registrazione iniziale; resta fisso dopo il commit.

PayloadJson è il CloudEvent prodotto dal serializer V2 esistente.
Non aggiungere colonne o metadata di analisi al contratto pubblico.
CES streamma solo INSERT di questa tabella, con tutti i dati necessari al bridge.
Record append-only; nessuna modifica per indicare delivery o retry.

## Atomic boundaries

**T1 - registrazione**: richiesta + proiezione + evento dominio + job.
Commit noto -> receipt; rollback -> nessuna receipt; esito incerto -> retry
della stessa RequestId. Constraint e transazione preservano l'unicità concorrente.

**T2 - claim**: aggiornamento condizionale del job e nuovo LeaseId.
AI fuori transazione. Nessun output del modello diventa persistito fino a validazione.

**T3 - conclusione**: controllo lease/fencing; se ammessa, desideri +
integration event + Completed insieme. Se vuota valida, solo Discarded e motivo.
Se il commit è incerto, rileggere per DomainEventId/PlannedIntegrationEventId
prima di qualsiasi nuovo tentativo; mai nuovi ID per aggirare un conflitto.

**T4 - forwarding**: send al target e poi checkpoint sicuro; non esiste
una transazione distribuita send/checkpoint. Duplicate delivery possibile
e riconoscibile da EventId. Nessun nuovo evento business nel bridge.

## Size and migration rules

- Limite tecnico 128 KiB UTF-8: verificare body/envelope di registrazione
  prima della conferma e CloudEvent finale prima di T3; non promettere
  che il primo controllo garantisca la dimensione dell'output AI.
- Output finale troppo grande -> Blocked/`integration_payload_too_large`,
  non Discarded e non troncato; originale già confermato preservato.
- Verificare colonne CES sotto 1 MiB, round-trip Unicode/UTF-8 e max LOB
  della piattaforma prima della pubblicazione.
- Migrazioni additive, senza riscrittura di integration events o replay
  automatico dei record legacy. Pending legacy bloccano il cutover finché
  non esiste un piano approvato di trasferimento.
