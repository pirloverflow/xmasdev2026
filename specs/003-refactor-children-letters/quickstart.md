# Quickstart Validation: Refactor dell'invio delle letterine

Questa guida distingue i controlli locali dai gate che richiedono risorse
Azure dedicate. Eseguire da `C:\dev\talks\xmasdev2026`.

## Prerequisites

- SDK .NET 11.0.100, tool manifest esistente, Aspire CLI 13.6.5.
- Azure SQL Database, source e target Event Hubs dedicati alla run; CES
  configurabile, identità SQL Sender sul source, adapter Receiver/Sender
  e checkpoint Blob.
- SQL runtime, migrations e probe con principal distinti; nessun segreto
  in file versionati o output della shell.
- Endpoint/deployment Azure OpenAI con structured outputs e permessi
  d'inferenza. Dati esclusivamente sintetici.
- Source/target distinti; consumer group/container dedicati al bridge;
  retention sufficiente. Non usare fault injection su risorse condivise.

Riutilizzare le variabili della fixture in
`tests\Children\Shared\AspireCli.cs`, incluse
`CHILDREN_TEST_SQL_RUNTIME_CONNECTION`, `CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION`,
`CHILDREN_TEST_SQL_PROBE_CONNECTION`, `CHILDREN_TEST_EVENT_HUB_NAMESPACE`,
`CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING`, tenant/subscription,
master key e conferma di ownership. Per il gate bridge impostare inoltre
`CHILDREN_TEST_STREAMING_ADAPTER_ENABLED=true`,
`CHILDREN_TEST_STREAMING_OWNERSHIP_CONFIRMATION`,
`CHILDREN_TEST_CES_SOURCE_NAMESPACE`, `CHILDREN_TEST_TARGET_EVENTHUB_NAMESPACE`,
`CHILDREN_TEST_CES_SOURCE_DATABASE`,
`CHILDREN_TEST_STREAMING_CHECKPOINT_CONTAINER_URI` e
`CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING`. Usare la conferma esatta
richiesta da `AspireCli`; il target probe richiede il consumer group dedicato
`children-streaming-target-probe`. Non stampare valori segreti.

Configurare gli alias SQL esterni dell'AppHost e
`CHILDREN_AI_ENDPOINT`, `CHILDREN_AI_DEPLOYMENT` e
`CHILDREN_ANALYSIS_REVISION` per il provider reale opt-in; in esecuzione
normale la fixture seleziona l'analyzer sintetico e non chiama Azure OpenAI.
L'AppHost abilita l'adapter solo con
`CHILDREN_STREAMING_ADAPTER_ENABLED=true`; il run bridge richiede anche
`SANTA_USE_LOCAL_TRANSPORTS=false`. Il worker usa `DefaultAzureCredential`,
senza ricevere connessioni SQL o AI. Le opzioni `Children:StreamingAdapter`
sono fissate e validate dal codice, secondo
[contracts](contracts\streaming-adapter.md).
Il source CES storico usa `children-letter-submitted-v1`; il target del
consumer usa `children-letters`. Non confonderli con la versione del payload V2.

La fixture Children deve escludere risorse host SantaClaus dalla run di prova,
non limitarsi a non aspettarne la readiness. Per una demo manuale completa,
il receiver già implementato deve essere configurato sullo stesso target
live dell'adapter; il default locale del checkout non certifica quel percorso.

## Build and targeted tests

```powershell
dotnet build 'src\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj' --verbosity quiet
dotnet build 'src\Children\Pirloverflow.SaaS.Children.StreamingAdapter\Pirloverflow.SaaS.Children.StreamingAdapter.csproj' --verbosity quiet
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.UnitTests\Pirloverflow.SaaS.Children.UnitTests.csproj' --verbosity quiet
```

Non fare upgrade di pacchetti per aggirare API non verificate: compilare
il percorso Agent Framework tipizzato contro le versioni centralizzate.

Gli unit test devono coprire registrazione, replay senza nuovi eventi,
idempotenza, output AI valido/vuoto/invalido/refusal/cancellation,
fencing, reassembly CES interlacciato e checkpoint dopo send.

Per schema/transazioni/lease usare SQL reale; non EF InMemory.
La suite live usa fixture isolata e deve essere selezionabile senza avviare
o importare il bounded context SantaClaus.

```powershell
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Pirloverflow.SaaS.Children.IntegrationTests.csproj' --verbosity quiet
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\Pirloverflow.SaaS.Children.EndToEndTests.csproj' --verbosity quiet
```

Con le sole risorse SQL/CES configurate, eseguire le prove di persistenza e
wire CES; il gate adapter richiede anche l'opt-in e le risorse target/checkpoint.
Il modello reale è una prova opt-in distinta dai test deterministici fake:

```powershell
$env:CHILDREN_RUN_LIVE_AI_ANALYSIS = 'true'
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Pirloverflow.SaaS.Children.IntegrationTests.csproj' --filter FullyQualifiedName~AgentFrameworkAnalysisTests --verbosity quiet
```

Se le credenziali o le risorse dedicate mancano, la verifica corrispondente
non è superata: riportare il prerequisito mancante, non usare l'emulatore
come prova sostitutiva.

## Interactive isolated run

Solo dopo aver verificato che configurazione/risorse appartengano alla demo:

```powershell
aspire start --apphost 'C:\dev\talks\xmasdev2026\src\Pirloverflow.SaaS.AppHost\apphost.cs' --isolated --non-interactive
aspire wait children-webapi --apphost 'C:\dev\talks\xmasdev2026\src\Pirloverflow.SaaS.AppHost\apphost.cs' --timeout 300 --non-interactive
aspire wait children-web --apphost 'C:\dev\talks\xmasdev2026\src\Pirloverflow.SaaS.AppHost\apphost.cs' --timeout 300 --non-interactive
aspire describe --apphost 'C:\dev\talks\xmasdev2026\src\Pirloverflow.SaaS.AppHost\apphost.cs' --format Json --non-interactive
```

Eseguire `aspire wait children-streaming-adapter` solo quando l'adapter è
abilitato esplicitamente e le risorse source/target/checkpoint sono possedute
dalla run.

Usare l'URL WebApi restituito da describe, non porte fisse:

```powershell
$apiUrl = '<URL children-webapi da aspire describe>'
$key = [guid]::NewGuid().ToString('D')
$body = @{
    childName = 'Bambino Demo'
    childEmail = 'demo@example.invalid'
    text = 'Caro Babbo Natale, vorrei due trenini e un libro.'
} | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$apiUrl/api/letters" -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = $key } -Body $body
```

## Expected scenarios

| Caso | Esito verificabile |
|------|--------------------|
| Testo con desideri espliciti | Receipt dopo T1; evento dominio e job; dopo analisi un V2 nel source CES e payload identico nel target probe. |
| Retry con la stessa chiave/body | 200, stesso LetterId; un fatto e un job, nessuna rianalisi terminale. |
| Stessa chiave/body diverso | 409, nessuna modifica. |
| Nuova chiave/body uguale | Nuova letterina distinta. |
| Testo `Ti auguro un buon Natale.` | Registrazione conservata, Discarded, zero integration events e zero forward. |
| Campo vuoto/email invalida | 400 con errors; zero record. |
| Route `/api/children/v2/letters` | 410; nessun lavoro o evento. |
| Provider fake transiente/refusal | Retry/Blocked secondo contratto, non Discarded. |
| Revisione nuova dopo Blocked | Ripresa dello stesso job/ID; nessun nuovo POST. |
| Crash worker dopo T1 / prima T3 | Ripresa tramite lease; massimo un V2. |
| Crash adapter dopo send / prima checkpoint | Possibile riconsegna stesso EventId, nessun ID nuovo. |
| Segmenti CES incompleti/interlacciati | Nessun checkpoint oltre il primo gap non risolto. |
| Evento finale oltre limite | Blocked, originale intatto, nessun troncamento. |

Il probe target verifica il V2 senza dipendere dai progetti SantaClaus.
Il test live source controlla il wire CES, source/table, segmenti e round-trip
Unicode. Gli scenari con failure injection usano fixture posseduta e isolata,
non modificano ruoli o processi condivisi.

## Migration and cleanup gates

Prima del cutover controllare pending legacy e history EF. La loro presenza
blocca lo switch finché non esiste un backfill approvato; non cancellare dati,
non reinserire eventi e non ricreare CES per simulare recupero.

Le fixture arrestano solo l'istanza esatta che possiedono. Per una run manuale
posseduta, arrestare l'AppHost indicato senza `--force`; non fermare un'istanza
condivisa o dell'editor. Nessuna cancellazione di database/hub/checkpoint.
