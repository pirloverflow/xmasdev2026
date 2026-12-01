# Public Compatibility Contract

## Scope

Nessun nuovo endpoint, campo UI o contratto cross-module.
Fonti di riferimento:

- `src\Children\Pirloverflow.SaaS.Children.WebApi\Endpoints\LettersEndpoints.cs`
- `src\Children\Pirloverflow.SaaS.Children.Contracts`
- `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV2.cs`
- `specs\003-refactor-children-letters\contracts`

## Submission

`POST /api/letters`, JSON con `childName`, `childEmail`, `text`;
header `Idempotency-Key` contenente un GUID non vuoto.
Stesse validazioni, limiti e risposta pubblica:

| Caso | Esito |
|------|-------|
| Nuova registrazione durevole | 201, requestId, letterId, submittedAt. |
| Retry identico | 200, stessi valori della receipt originaria. |
| Stessa richiesta con dati diversi | 409, nessuna modifica della registrazione. |
| Input non valido | 400, errori espliciti. |
| Contenuto troppo grande | 413, nessun troncamento. |
| Media type non supportato | 415. |
| Mancata registrazione certa | 503 con esito notRegistered. |
| Registrazione non verificabile | 503 con esito unknown e retry stessa chiave. |
| Route dismessa `/api/children/v2/letters` | 410, nessun lavoro. |

Conservare formato Problem Details, codici applicativi e assenza di
Location correnti. Un errore non classificato segue il percorso di
gestione safe esistente, non viene dichiarato un rollback certo.
Un guasto successivo al commit non annulla la registrazione: il recupero
dell'esito avviene sulla fonte autorevole, anche a proiezioni ferme.

## Integration event and transport

L'evento pubblico resta `ChildrenLetterSubmittedV2`,
tipo `children.letter-submitted.v2`, con stessi campi, significati,
identita' e correlazioni. Non aggiungere nomi CLR, ID di riga Muflone,
metadata del checkpoint o stato tecnico di handoff al contratto.

La tabella pubblica resta `ChildrenIntegrationEvents`. CES continua a
propagare solo questa tabella al source hub esistente; lo streaming
adapter inoltra il contratto applicativo al target esistente.
Le nuove tabelle private non sono sorgenti CES pubbliche.

Lo scarto senza desideri non genera un evento vuoto.
I retry mantengono lo stesso EventId; un passaggio o una ricostruzione
storica non riattivano la propagazione di eventi gia' prodotti.
SantaClaus e il suo consumer restano invariati e fuori scope.

## Demonstration data and diagnostics

Usare esclusivamente dati sintetici. RequestId, LetterId e DomainEventId
permettono di correlare i passaggi. Non mostrare testo integrale,
email, credenziali o payload AI nei log, inclusi quelli prodotti dalla
configurazione di default della dipendenza.
