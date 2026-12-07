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
- Namespace Service Bus e coda `children-letter-submitted` dedicati alla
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
