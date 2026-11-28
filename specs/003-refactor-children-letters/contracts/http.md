# HTTP Contract: registrazione della letterina

## Public submission

`POST /api/letters`, anonimo, `Content-Type: application/json`.
Header obbligatorio `Idempotency-Key`: UUID non vuoto.
Il form esistente e il client Web continuano a usare questa route.

```json
{
  "childName": "Bambino Demo",
  "childEmail": "demo@example.invalid",
  "text": "Caro Babbo Natale, vorrei due trenini e un libro."
}
```

Nome e testo non blank; email sintatticamente valida. Originali conservati
senza trimming. Nessun campo Wishes, stagione o identità reale del bambino.
Proprietà sconosciute rifiutate secondo la configurazione JSON esistente.

**201 Created** dopo T1 noto; **200 OK** per retry identico:

```json
{
  "requestId": "1b00c858-f81e-4e91-8ce5-48b5f37f05bd",
  "letterId": "7c6c35b2-d0db-4a70-b2c6-b6ab320bb026",
  "submittedAt": "2026-11-28T14:40:00+00:00",
  "status": "submitted"
}
```

`submitted` significa registrazione, non completamento AI, ammissione,
produzione o ricezione da SantaClaus. Il retry dopo uno scarto continua
a restituire la receipt originale, senza nuova elaborazione.
La UI deve esplicitare che il contenuto sarà elaborato successivamente.

## Errors

Riutilizzare `SubmissionProblem` e `application/problem+json`,
messaggi localizzati e safe; non esporre SQL, prompt, output o credenziali.

| Status | Code / outcome | Significato |
|--------|----------------|-------------|
| 400 | validation_failed / notRegistered | Campi, JSON o UUID non validi; errors per campo. |
| 409 | idempotency_conflict / conflict | Stessa RequestId con dati diversi. |
| 413 | submission_too_large / notRegistered | Limite di registrazione superato prima di T1. |
| 415 | unsupported_media_type / notRegistered | Body non JSON. |
| 503 | submission_unavailable / notRegistered | Rollback noto. |
| 503 | submission_outcome_unknown / unknown | Commit non verificato: ripetere la stessa chiave. |
| 500 | unexpected_error / unknown | Errore inatteso, diagnostica safe. |

I problemi successivi a T1 non trasformano la receipt in un fallimento del POST.
Nessun GET pubblico dello stato analisi o elenco di letterine introdotto.

## Retired structured submission

`POST /api/children/v2/letters` restituisce sempre **410 Gone**,
Problem Details `code=structured_submission_retired`, con riferimento
alla route `/api/letters`. Nessun salvataggio, analisi o evento.

Decisione approvata dal maintainer il 2026-11-28. È una dismissione
del contratto HTTP manuale, non del contratto di integrazione V2.
