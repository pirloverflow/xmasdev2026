# Quickstart: validazione del percorso

Guida da eseguire dopo l'implementazione, dalla radice del repository.
Non certifica l'implementazione corrente né provisioning o servizi condivisi.
Le verifiche end-to-end non sono ancora eseguibili come prova di completamento
prima dell'implementazione e della configurazione delle risorse richieste.

## Prerequisiti

- SDK .NET 11.0.100 e dipendenze del repository già ripristinate.
- SQL Server 2025 per transazioni/concorrenza; Azure SQL Database reale,
  Event Hub reale e CES configurato manualmente sulla tabella effettiva
  prima degli INSERT per il gate live. Principal SQL runtime e migrazioni
  SantaClaus separati; privilegi CES e identità
  Event Hubs secondo [research.md](research.md). Non esporre segreti.
- Namespace Service Bus e entità `ChildrenLetterSubmittedIntegrationEvent` dedicati alla
  run, con accessi separati send/receive, e credenziali AI per la prova
  reale opzionale. Le fixture devono possedere risorse e messaggi utilizzati.
- Solo dati sintetici. Nessuna disabilitazione CES, restore, fault injection
  o pulizia su database o broker condivisi.
- La demo parte da un database dedicato vuoto; nessuna conversione di dati
  precedenti o cancellazione di database esistenti.

## Build e verifiche

```powershell
dotnet build 'src\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj' --verbosity quiet
dotnet build 'src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj' --verbosity quiet
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.UnitTests\Pirloverflow.SaaS.Children.UnitTests.csproj' --verbosity quiet
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.UnitTests\Pirloverflow.SaaS.SantaClaus.UnitTests.csproj' --verbosity quiet
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\Pirloverflow.SaaS.SantaClaus.ContractTests.csproj' --verbosity quiet
```

Le suite di integrazione dopo l'implementazione devono usare fixture SQL e
broker esplicitamente configurate e isolate:

```powershell
dotnet test 'tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Pirloverflow.SaaS.Children.IntegrationTests.csproj' --verbosity quiet
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.IntegrationTests\Pirloverflow.SaaS.SantaClaus.IntegrationTests.csproj' --verbosity quiet
```

I test senza risorse reali non certificano CES o il percorso Service Bus.
Un provider AI finto verifica i casi deterministici; una prova opt-in
separata usa provider reale e campione sintetico. Riportare come non eseguito
ogni gate privo di prerequisiti; non sostituire SQL reale con EF InMemory.

Per le fixture Aspire, configurare esplicitamente le variabili
`CHILDREN_TEST_SQL_RUNTIME_CONNECTION`, `CHILDREN_TEST_SQL_PROBE_CONNECTION`,
`CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING`, `CHILDREN_TEST_BLOB_CONNECTION_STRING`,
`CHILDREN_TEST_EVENT_HUB_NAME`, `CHILDREN_TEST_EVENT_HUB_CONSUMER_GROUP`,
`CHILDREN_TEST_BLOB_CONTAINER_NAME`, `CHILDREN_TEST_SNAPSHOT_SIZE`,
`CHILDREN_TEST_AZURE_SUBSCRIPTION_ID` e `CHILDREN_TEST_AZURE_TENANT_ID`.
Solo se SantaClaus è incluso serve anche
`CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION`. Dopo aver verificato che tutte le
risorse coinvolte siano dedicate alla run, impostare
`CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION` a
`I_CONFIRM_ALL_SQL_EVENT_HUB_BLOB_AND_SANTACLAUS_RESOURCES_ARE_DEDICATED_TO_THIS_TEST_RUN`.
Le fixture non usano gli user secrets personali dell'AppHost.

Il transport Muflone per Azure Service Bus è disabilitato per default.
Per abilitarlo nell'AppHost impostare `Muflone:ServiceBus:Enabled` a `true`
e salvare la connection string negli user secrets con chiave
`ConnectionStrings:ChildrenMufloneServiceBus`. Senza AppHost, usare
`Muflone:ServiceBus:ConnectionString`; `Muflone:ServiceBus:ClientId` è
configurato in `appsettings.json`. Il fatto non viene inoltrato direttamente
dal transport: il listener avvia l'analisi, che pubblica un evento Muflone.
Questo collegamento non è ancora certificato su risorse live.
Lo script `src\Pirloverflow.SaaS.AppHost\Set-MufloneSecrets.ps1` richiede
la connection string in modalità interattiva; nel JSON di input accetta
`Muflone.ServiceBus.ConnectionString` e abilita il transport. Se la sezione
`ServiceBus` manca, conserva le impostazioni del transport già presenti.

Configurare `Children:Analysis:Endpoint`, `Children:Analysis:Deployment` e
`Children:Analysis:ApiKey` negli user secrets dell'AppHost; la chiave viene
passata all'analizzatore come parametro segreto. Gli user secrets non sono
cifrati. Per configurarli dalla radice del repository:

```powershell
.\src\Pirloverflow.SaaS.AppHost\Set-FoundrySecrets.ps1
```

Lo script richiede l'endpoint HTTPS della risorsa Azure OpenAI (senza percorso),
il nome del deployment e la chiave API, inserita senza visualizzarla. In
alternativa, `-FoundryConfigPath` accetta un file JSON con le proprietà
`Endpoint`, `Deployment` e `ApiKey`. Il file contiene la chiave in chiaro:
proteggerlo e non inserirlo nel repository. Senza AppHost, usare le stesse
chiavi nella configurazione protetta della WebApi.
Il consumer Service Bus SantaClaus attuale non è compatibile con il nuovo
evento Muflone e deve essere sostituito da un `IntegrationEventHandlerAsync`.
L'entità Service Bus con il nome del tipo va predisposta prima dell'invio;
non abilitare il consumer precedente per questa prova.
Il limite configurato del body V3 è 200 KiB; il broker può applicare limiti
ulteriori e un errore di invio non viene riprovato automaticamente.

Il listener Muflone 10.4.0 va considerato un blocco al rilascio finché non
sono verificate compatibilità dell'envelope e gestione dei segmenti CES:
nel sorgente esaminato non è presente una ricomposizione dei segmenti e le
eccezioni vengono scritte sulla console tramite il loro messaggio. Non
considerare sicuro o completo il percorso sulla sola base della ricezione
di un evento nell'hub.

## Invio manuale

Con entrambi i contesti avviati e pronti nell'ambiente isolato, ottenere
l'URL della WebApi dalla configurazione dell'ambiente:

```powershell
$apiUrl = '<URL Children WebApi>'
$key = [guid]::NewGuid().ToString('D')
$body = @{
    childName = 'Bambino Demo'
    childEmail = 'demo@example.invalid'
    text = 'Caro Babbo Natale, vorrei due trenini e un libro.'
} | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri "$apiUrl/api/letters" -ContentType 'application/json' -Headers @{ 'Idempotency-Key' = $key } -Body $body
```

La receipt attesta solo la registrazione. Ripetere stessa chiave e body può
creare un nuovo fatto; non affidarsi alla deduplicazione dei retry.

## Matrice di accettazione

| Prova | Risultato atteso |
|-------|------------------|
| Invio valido | Fatto durevole senza copia autonoma; dopo riavvio il fatto resta leggibile. |
| Retry concorrenti | Otto tentativi: ogni receipt corrisponde a un fatto, duplicati ammessi. |
| Probe CES dedicato | Righe evento committate, identità e contenuto integri dopo ricomposizione; Event Hubs non riceve il contratto pubblico. |
| Con desideri | Un V3 inviato direttamente e una letterina ricevuta in SantaClaus tramite Service Bus. |
| Senza desideri | Scarto visibile, nessun evento pubblico. |
| AI indisponibile o risposta invalida | Errore visibile, nessuno scarto fittizio; ripresa automatica non garantita. |
| CES abilitato con destinazione interrotta | Fatto durevole, errore e log monitorati; CES ritenta finché abilitato, senza garantire l'analisi. |
| CES disabilitato su fixture isolata | Interruzione segnalata; fatto scritto nell'intervallo conservato in SQL ma non trasmesso retroattivamente. |
| Riconsegna dopo commit inbox | Stesso EventId e payload: un solo effetto SantaClaus; payload diverso: conflitto. |
| Payload vicino ai limiti | Nessun troncamento silenzioso di colonne, segmenti o body; errore esplicito se non trasportabile. |
| Ambiente nuovo | Schema Muflone e CES sono predisposti prima dell'invio, senza conversione di dati preesistenti. |

Verificare il wire secondo [contracts\messaging.md](contracts\messaging.md)
e gli stati secondo [data-model.md](data-model.md).
