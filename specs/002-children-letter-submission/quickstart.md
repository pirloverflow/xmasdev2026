# Quickstart: Children - Invio delle letterine

Questa guida descrive il flusso Children aggiornato per Azure SQL e CES.
AppHost, migrazioni e fixture richiedono risorse Azure preesistenti e dedicate;
non avviano SantaClaus e non creano risorse. Le verifiche CES end-to-end con
Event Hubs reale restano da eseguire con la configurazione test descritta qui:
la compilazione del probe e i test senza Azure non certificano la consegna CES.

Riferimenti: [piano](plan.md), [modello dati](data-model.md),
[contratto HTTP](contracts/http-api.openapi.yaml),
[evento](contracts/integration-event.md).

**Revisione del 2026-11-25**: questa guida richiede il binding SQL tramite
`AddConnectionString` descritto in RD-013. L'adeguamento dell'AppHost e delle
fixture e' ancora da implementare nei task riaperti T059/T064/T066.

## Prerequisiti

- SDK .NET 11.0.100, Aspire CLI 13.6.5 e PowerShell 7.
- Sottoscrizione e risorse Azure dedicate gia' predisposte: Azure SQL
  Database, namespace Event Hubs Standard con hub `children-letter-submitted-v1`
  e consumer group `children-probe`. Sono risorse a pagamento.
- Identita' gestita del logical server Azure SQL con ruolo Event Hubs
  Data Sender sul solo hub; identita' probe distinta con Data Receiver.
  Configurazione CES con credential Managed Identity, endpoint pubblico
  raggiungibile da Azure SQL via Kafka/TLS 9093.
- Identita' privilegiata per migration/configurazione, distinta dal
  principal WebApi con soli permessi applicativi. Nessuna credenziale
  amministrativa o di invio broker negli host Web/WebApi.
- Configurare fuori dalla repository connessioni SQL distinte per runtime
  (`ConnectionStrings:SqlServer`) e migrations
  (`ConnectionStrings:SqlServerMigrations`), entrambe dirette al database
  esistente `saas`. L'AppHost le registra con
  `AddConnectionString("SqlServer")` e
  `AddConnectionString("SqlServerMigrations")`, non con
  `AddAzureSqlServer`/`AsExisting`/`AddDatabase`. Esporre la prima soltanto
  alla WebApi e la seconda soltanto alla risorsa migrations, entrambe con
  alias locale `SqlServer`; Web non riceve connessioni SQL.
  Le variabili ambiente equivalenti sono `ConnectionStrings__SqlServer`
  e `ConnectionStrings__SqlServerMigrations`. Nome risorsa Azure del server
  e resource group non sono parametri richiesti dall'AppHost per SQL.
  Connection string, credenziali e configurazione hub/probe non vanno committate.
  Configurare inoltre il parametro non segreto `eventHubNamespace` e il
  parametro segreto `cesMasterKeyPassword`, esposto soltanto alla risorsa
  migrations e usato per creare la master key solo se il database non ne
  possiede gia' una.
  Per i test, database e hub sono univoci per run, non risorse condivise
  con la demo.
- SQL Server Linux ed Event Hubs emulator non sono sostituti validi
  per la verifica CES. Non e' piu' un quickstart interamente locale.
- Certificato HTTPS di sviluppo attendibile, se richiesto dal browser:
  `dotnet dev-certs https --trust`.
- Solo dati sintetici, inclusi gli indirizzi email. Non usare dati reali.

### Configurazione della fixture Azure

Prima di eseguire IntegrationTests o EndToEndTests, configurare le seguenti
variabili nell'ambiente del processo di test, senza salvarle nella repository:

| Variabile | Contenuto |
|-----------|-----------|
| `CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION` | Conferma letterale `I_CONFIRM_THE_CHILDREN_SQL_AND_EVENT_HUB_ARE_DEDICATED_TO_THIS_TEST_RUN`, solo dopo aver verificato l'ownership |
| `CHILDREN_TEST_AZURE_SUBSCRIPTION_ID` / `CHILDREN_TEST_AZURE_TENANT_ID` | Subscription e tenant attesi; devono coincidere con `az account show` |
| `CHILDREN_TEST_EVENT_HUB_NAMESPACE` | Namespace Event Hubs dedicato alla run |
| `CHILDREN_TEST_SQL_RUNTIME_CONNECTION` | Connessione del principal WebApi, con soli permessi runtime |
| `CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION` | Connessione del principal privilegiato per migrazioni/CES |
| `CHILDREN_TEST_SQL_PROBE_CONNECTION` | Connessione di un principal test distinto, limitato a snapshot e fault injection |
| `CHILDREN_TEST_CES_MASTER_KEY_PASSWORD` | Segreto usato solo se la migration deve creare una master key mancante |
| `CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING` | Credenziale receiver del probe, con Data Receiver sull'hub dedicato |

Le tre connessioni SQL devono appartenere a principal distinti. La fixture
verifica i valori attesi di subscription/tenant, rimuove le variabili
`CHILDREN_TEST_*` dall'ambiente dei processi Aspire e passa solo la
configurazione necessaria alle rispettive risorse. Mappa
`CHILDREN_TEST_SQL_RUNTIME_CONNECTION` su `ConnectionStrings__SqlServer` e
`CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION` su
`ConnectionStrings__SqlServerMigrations` nell'ambiente AppHost; la connessione
SQL del probe resta soltanto nel processo di test. Non richiedere
`CHILDREN_TEST_EXISTING_SQL_SERVER_NAME` o
`CHILDREN_TEST_EXISTING_SQL_SERVER_RESOURCE_GROUP` per il binding SQL.
I controlli di ownership e dell'ambiente Azure restano obbligatori.
La credenziale Event Hubs
del probe resta nel processo di test e non viene inoltrata all'AppHost, Web o
WebApi. Non passare segreti come argomenti CLI, non scriverli nei log e non
copiarli nello snapshot temporaneo dei sorgenti.

La workflow manuale
`.github/workflows/children-validation.yml` richiede inoltre la variable
GitHub `CHILDREN_TEST_AZURE_CLIENT_ID` per il login OIDC; i valori della
tabella vanno configurati come GitHub Actions secrets. La federated
credential deve essere autorizzata solo sulle risorse Azure dedicate e
`az account show` deve restituire tenant e subscription dichiarati. La
workflow interrompe esplicitamente l'esecuzione se manca un prerequisito;
non provisiona risorse e non converte i test Azure in skip.

### Gate fail-closed per l'ambiente Azure

Prima di avviare l'AppHost, una migration o una fixture, verificare che
il contesto Azure attivo punti al tenant e alla subscription previsti;
che il logical server e il database `saas` esistano e siano dedicati alla
run; che l'Event Hubs Standard, l'hub `children-letter-submitted-v1` e il
consumer group `children-probe` esistano e siano dedicati alla run; e che
l'ownership di ciascuna risorsa sia verificabile. Verificare anche la
raggiungibilita dell'endpoint pubblico, i ruoli Data Sender/Receiver delle
identita distinte, il principal privilegiato per migrations/configurazione
e le due connessioni esterne separate per runtime e migrations.

Se un prerequisito manca o l'ownership non e' dimostrabile, interrompere
la run prima di applicare migration, inviare richieste o eseguire fault
injection. Il controllo deve fallire esplicitamente: non creare risorse,
non assegnare ruoli automaticamente e non ripiegare su container SQL,
emulatori o credenziali condivise.

## Preparazione e controlli automatici

Eseguire dalla root della repository:

```powershell
dotnet --list-sdks
dotnet tool install --global Aspire.Cli --version 13.6.5
aspire --version
dotnet tool restore
dotnet restore .\Pirloverflow.SaaS.slnx
dotnet build .\Pirloverflow.SaaS.slnx --no-restore
dotnet format whitespace .\Pirloverflow.SaaS.slnx --verify-no-changes --no-restore
dotnet format style .\Pirloverflow.SaaS.slnx --verify-no-changes --no-restore

dotnet test .\tests\Children\Pirloverflow.SaaS.Children.UnitTests\Pirloverflow.SaaS.Children.UnitTests.csproj --no-build
dotnet test .\tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Pirloverflow.SaaS.Children.IntegrationTests.csproj --no-build

pwsh .\tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\bin\Debug\net11.0\playwright.ps1 install chromium
dotnet test .\tests\Children\Pirloverflow.SaaS.Children.EndToEndTests\Pirloverflow.SaaS.Children.EndToEndTests.csproj --no-build
```

Il manifest locale contiene `dotnet-ef` 11.0.0. La migration iniziale e'
gia' generata e versionata dall'implementazione, non creata automaticamente
ad ogni esecuzione. La risorsa `children-migrations` la applica prima
che WebApi sia avviata.

Le fixture Integration/EndToEnd devono usare uno snapshot temporaneo
buildable dei sorgenti applicativi necessari, senza segreti o stato
runtime, e un percorso AppHost distinto per esecuzione.
Avviano Aspire con `--isolated` e porte dinamiche,
leggono gli endpoint da `aspire describe` e arrestano soltanto l'AppHost
del proprio percorso. Non condividono un'istanza con altri utenti.
Verificano identita' e ownership di database/hub della run prima di test
di guasto. Non cancellano risorse preesistenti o condivise.
Test di architettura e dominio non richiedono Azure.

Esito atteso: test su dominio Muflone, riferimenti, HTTP, transazione,
concorrenza, CES reale, contratto evento e browser interattivo tutti riusciti.
Un servizio o una dipendenza indisponibile fa fallire esplicitamente
il relativo test, non viene convertito in skip o successo.

## Avvio della dimostrazione

Usare un checkout dedicato alla dimostrazione. Prima di avviare verificare
che non esista gia' un'altra istanza con lo stesso percorso AppHost;
non arrestare istanze non possedute.

```powershell
$appHost = (Resolve-Path .\src\Pirloverflow.SaaS.AppHost\apphost.cs).Path
aspire start --apphost $appHost --non-interactive
aspire wait children-webapi --apphost $appHost --timeout 180 --non-interactive
aspire wait children-web --apphost $appHost --timeout 180 --non-interactive
aspire describe --apphost $appHost --format Json --non-interactive
```

Atteso: connessioni esterne ad Azure SQL reale tramite `AddConnectionString`,
senza risorse SQL gestite dall'AppHost; migration e configurazione CES
concluse con successo prima dell'invio, host pronti. Nessun container SQL,
Service Bus o worker. Consumer group `children-probe` presente prima del
primo invio; avviare il probe tramite la fixture di integrazione, che
registra gli offset iniziali. Nessuna risorsa SantaClaus.
Aprire l'URL di `children-web` mostrato da Aspire, percorso `/letterina`.

## Percorso utente

1. Senza login compilare nome `Bambino Demo`, email
   `bambino@example.invalid` e un testo inventato.
2. Inviare dal form. La pagina deve essere realmente interattiva server
   e passare tramite HTTP a WebApi; non basta una pagina statica.
3. Verificare conferma con riferimento della letterina, senza promessa
   di approvazione o produzione.
4. Verificare nome/testo mancanti o solo spazi ed email non valida:
   indicazione dei campi, nessuna conferma.
5. Simulare una risposta persa dopo il commit con il test controllato
   della fixture; ricaricare la stessa scheda e ritentare.
   Identificatore invariato, una sola letterina e un solo evento logico.
6. Scegliere esplicitamente una nuova letterina con testo identico:
   il riferimento deve essere diverso.

La fixture implementa le interruzioni solo nell'ambiente di test; non
aggiungere endpoint pubblici di fault injection all'applicazione.

## Contratto HTTP e idempotenza

Usare l'URL HTTPS di `children-webapi` riportato da Aspire:

```powershell
$apiUrl = (Read-Host 'URL HTTPS di children-webapi').TrimEnd('/')
$requestId = [guid]::NewGuid().ToString()
$headers = @{ 'Idempotency-Key' = $requestId }
$payload = @{
    childName = 'Bambino Demo'
    childEmail = 'bambino@example.invalid'
    text = 'Caro Babbo Natale, vorrei un trenino di fantasia.'
} | ConvertTo-Json -Compress
$bytes = [System.Text.Encoding]::UTF8.GetBytes($payload)

$first = Invoke-WebRequest "$apiUrl/api/letters" -Method Post -Headers $headers -ContentType 'application/json; charset=utf-8' -Body $bytes
$retry = Invoke-WebRequest "$apiUrl/api/letters" -Method Post -Headers $headers -ContentType 'application/json; charset=utf-8' -Body $bytes
$first.StatusCode
$retry.StatusCode
$first.Content
$retry.Content
```

Atteso: 201 poi 200, body della conferma identico con stessi requestId,
letterId e submittedAt. I test automatizzati verificano anche retry
concorrenti, JSON con ordine diverso, cambiamento di maiuscole/spazi
nel contenuto e conflitto con dati diversi associati alla stessa chiave.

Provare anche chiave assente/non UUID (400), Content-Type non supportato
(415) e payload oltre il limite (413). Nei test del limite usare la
dimensione serializzata dell'evento applicativo, non il numero di caratteri:
131072 byte accettati, 131073 rifiutati, con casi Unicode/escaping.
Nessun errore deve restituire payload originali, dettagli SQL o segreti.

## Durabilita, CES e diagnostica

La pipeline deve verificare, prima di aprire l'invio:
recovery FULL, credential/permessi, stream group JSON con destination type
`AzureEventHubs` e iscrizione della sola `dbo.ChildrenIntegrationEvents`.
Configurare idempotentemente tramite EF Core nella pipeline, non tramite
script SQL copiati ed eseguiti manualmente. CES non cattura insert antecedenti
all'abilitazione; un setup fallito deve essere visibile e bloccare l'invio.

| Scenario | Risultato da verificare |
|----------|------------------------|
| Riavvio dopo conferma | Retry restituisce stessa letterina e stesso istante |
| Interruzione prima del commit | Nessuna letterina/evento; errore esplicito |
| Commit con risposta persa | Retry recupera il risultato originale |
| Accesso SQL -> Event Hubs interrotto dalla fixture dedicata | Commit confermato, errore CES/log trattenuto; ripristino consegna senza nuovo invio |
| Replay dal medesimo offset Event Hubs | Stesso EventId applicativo, due elaborazioni e un solo effetto nel probe |
| Riavvio WebApi dopo commit, prima della ricezione | CES prosegue indipendentemente dal processo WebApi |
| Evento CES segmentato | Ricomposizione senza troncamento, un solo contratto applicativo |
| CES assente o disabilitato | Readiness negativa e nessun nuovo invio accettato |
| Guasto di consegna su CES gia' configurato | Diagnostica degradata; monitorare crescita log, senza marcatore Published inventato |
| Migrazione fallita | WebApi non pronta e nessuna falsa conferma |

Il probe esiste soltanto come supporto di test/demo e non implementa il
worker SantaClaus, lettura operativa o produzione. I test ricevono un vero
CloudEvent CES, decodificano data/eventrow.current/PayloadJson e confrontano
il contratto applicativo con lo schema. Verificano tre righe correlate
in `dbo`, nessuna ChildrenOutboxDeliveries e nessun evento su rollback.
Verificare Unicode/escaping, payload oltre 65536 byte e ai limiti 128 KiB;
non basta inviare manualmente un JSON all'hub.

Per seguire gli invii:

```powershell
aspire logs children-webapi --apphost $appHost --non-interactive
aspire otel traces --apphost $appHost --non-interactive
```

Il presentatore deve distinguere ricezione, commit e consegna, individuare
l'interruzione controllata usando identificatori e telemetria, senza codice
o testo della letterina. Nome/email/testo non compaiono nei log, span o
label delle metriche.

La traccia WebApi usa lo span HTTP per la ricezione e gli span
`children.letter.submit`, `children.database.commit` e
`children.ces.readiness` per validazione/esito, commit e gate di
configurazione. Gli attributi applicativi sono limitati a RequestId,
LetterId, EventId ed esito; il motore CES non genera uno span publisher
WebApi. Correlare la consegna usando EventId/LetterId/RequestId riportati
dal probe e la diagnostica CES del database, non un marcatore `Published`.

Le tracce CES e gli errori del motore Azure SQL vanno verificati nella
diagnostica del database/Azure insieme alla ricezione del probe: non sono
telemetria emessa dall'applicazione WebApi.
Non disabilitare CES, eliminare stream group o cancellare log per simulare
un guasto. Interrompere soltanto l'autorizzazione sul namespace/hub di test
dedicato, registrare e ripristinare il grant originale nel cleanup anche
in caso di fallimento; rispettare i tempi di propagazione RBAC.
Monitorare capacita del log e interrompere esplicitamente il test prima
di esaurirla. Non promettere recupero automatico oltre la retention
Event Hubs: il backfill e' una procedura distinta.

## Arresto

```powershell
aspire stop --apphost $appHost --non-interactive
```

Arrestare soltanto l'istanza avviata da questa guida. Non usare `--all`,
`--force` o cancellazioni di dati. Lo stop Aspire non elimina Azure SQL
o Event Hubs e non ferma la relativa fatturazione. Le fixture eliminano
soltanto snapshot propri e ripristinano i permessi di test; la gestione
del ciclo di vita delle risorse cloud resta all'operatore.
