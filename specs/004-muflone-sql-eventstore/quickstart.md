# Quickstart Validation: Persistenza delle letterine guidata dagli eventi

Questa e' una guida per la successiva implementazione, non un report di
test gia' eseguiti. Eseguire i comandi dalla root del repository.
Contratti: [interno](contracts\persistence-and-handoff.md) e
[pubblico](contracts\public-compatibility.md).

## Prerequisites

- SDK .NET 11.0.100 e tool manifest esistenti.
- Package e lock file aggiornati dall'implementazione; nessun downgrade EF.
- SQL reale dedicato per vincoli, rollback e migrazione dello storico.
- Per il gate CES, risorse Azure dedicate e identita' distinte di
  runtime/migrations/probe secondo
  `specs\003-refactor-children-letters\quickstart.md`.
- Ownership confermata prima di fault injection, arresti o cutover:
  l'ambiente puo' essere condiviso. Mai eseguire fault su risorse condivise.
- Dati sintetici; nessuna credenziale in file versionati o output.

Non servono un secondo DbContext, database, AppHost o worker host.
L'AI reale resta opt-in; i test deterministici usano il fake esistente.

## Local checks

```powershell
dotnet build 'src\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj' --verbosity quiet
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.UnitTests\Pirloverflow.SaaS.Children.UnitTests.csproj' --verbosity quiet
```

Le suite aggiornate devono includere:

- writer reale del package dietro l'effettivo IRepository;
- alias DI identico nello scope e factory dello stesso contesto Children;
- replay con ID/versioni corretti, nessun evento non confermato residuo;
- converter locale per ID tipizzati e rifiuto di formati sconosciuti;
- handler idempotente, segnale non autorevole e scansione di recupero;
- assenza di dispatcher globale, logging sensibile e dipendenze EF nel Domain.

Questi controlli non certificano transazioni e vincoli SQL.

## SQL integration

Solo con le risorse e variabili della fixture Children configurate:

```powershell
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Pirloverflow.SaaS.Children.IntegrationTests.csproj' --filter 'FullyQualifiedName~SubmissionPersistenceTests|FullyQualifiedName~ChildrenPersistenceModelTests|FullyQualifiedName~LetterRegistrationRecoveryTests|FullyQualifiedName~MufloneLetterRepositoryTests|FullyQualifiedName~LetterEventStoreMigrationTests' --verbosity quiet
```

Le prime due classi appartengono alla suite esistente; le altre identificano
suite da aggiungere in implementazione. Verificare che siano effettivamente
scoperte, non considerare il solo exit code prova di copertura.

| Scenario | Risultato atteso |
|----------|------------------|
| Input valido, proiezioni ferme | 201 dopo il fatto; stessa letterina ricostruibile dallo store Muflone. |
| Otto POST uguali concorrenti | Una riga iniziale per RequestId, un vincitore 201 e retry 200 con receipt uguale. |
| Due body diversi stessa chiave | Una registrazione, conflitto per il body perdente, nessuna alterazione. |
| Nuova chiave e body identico | Nuovo aggregato distinto. |
| INSERT autorevole fallito | Nessuna conferma o proiezione di una letterina non registrata. |
| Crash dopo T1 e prima del segnale | Handoff e job recuperati senza nuovo POST. |
| Errore nell'aggiornamento posizione dopo T1 | Rilettura prova il fatto; nessun falso rollback o duplicato. |
| Primo fatto fallisce, successivo riesce | Entrambi vengono presi in carico dopo il ripristino, senza riavvio. |
| Identity allocata prima ma commit piu' tardo | Nessun fatto saltato dallo sweep successivo. |
| Due istanze elaborano lo stesso fatto | Un job e una PlannedIntegrationEventId vincenti. |
| Replay di fatto gia' concluso | Nessuna nuova analisi, modifica del terminale o emissione. |
| Ricostruzione delle sole viste | Stessi dati, stati dei job intatti, zero nuovi lavori o notifiche. |
| Vista ricostruita prima del primo job | Il recupero vede il job mancante e completa l'handoff senza duplicare le viste. |
| Stream assente o non supportato | Null o errore esplicito secondo contratto, mai aggregato fittizio. |

## Data migration gate

Prima applicare la conversione a una copia dedicata dei dati; non eseguire
comandi distruttivi o azzeramenti per preparare il test.

1. Preparare lettere registrate con job Pending, RetryWaiting, Blocked,
   Completed e Discarded; aggiungere snapshot legacy con campi opzionali
   assenti e lettere Unicode.
2. Arrestare solo i writer/worker della run posseduta, senza fermare servizi
   condivisi. Eseguire il preflight e attendere o risolvere i lease.
3. Applicare le migrazioni Children con il principal migrations tramite
   il percorso gia' configurato nell'AppHost, senza bootstrap del package.
4. Verificare eventi e snapshot importati secondo [data-model.md](data-model.md):
   conteggi, ID, correlazioni, hash, originali e stati identici.
5. Ripetere l'applicazione delle migration: nessun secondo INSERT storico.
6. Riavviare solo la nuova versione; ripetere richieste precedenti e
   registrare un nuovo invio. Le prime mantengono la receipt originale.
7. Confermare zero nuove analisi o invii CES per lavori gia' conclusi.
   Lavori non terminali correttamente migrati restano riprendibili.

Dati ambigui, cronologie corrotte o legacy pending non convertibile
devono bloccare il gate con un report safe. Nessuna cancellazione per
forzare il successo e nessun ritorno al vecchio writer dopo nuovi commit.

## Existing public path

Usare avvio isolato e discovery URL descritti nel quickstart della feature
003, senza nuove risorse o porte fisse. La fixture di prova non deve
avviare host SantaClaus.

```powershell
$apiUrl = '<URL children-webapi della run posseduta>'
$requestId = [guid]::NewGuid().ToString('D')
$body = @{
    childName = 'Partecipante Demo'
    childEmail = 'demo@example.invalid'
    text = 'Caro Babbo Natale, vorrei due trenini e un libro.'
} | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$apiUrl/api/letters" -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = $requestId } -Body $body
Invoke-RestMethod -Method Post -Uri "$apiUrl/api/letters" -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = $requestId } -Body $body
```

Attesi 201 e poi 200, stessi riferimenti. Il probe del destinatario deve
ricevere il V2 invariato dopo l'analisi. Ripetere con testo senza desideri:
registrazione conservata, scarto e nessun evento pubblico.

Con prerequisiti CES dedicati, eseguire le suite di integrazione del
percorso esistente e gli end-to-end Children. Assenza di credenziali o
risorse non equivale a gate superato; un container Linux non certifica CES.
La verifica AI live rimane quella opt-in della feature 003.
