# Santa Cloud: storia di come SaaS salvò il Natale (XmasDev2026)
Quest’anno Babbo Natale è nei guai. Le letterine dei bambini arrivano da ogni parte del mondo, in ogni formato possibile. Gli elfi non riescono più a reggere il carico delle richieste. La produzione è in ritardo e la slitta rischia di partire con metà dei regali mancanti.

Disperato, Babbo Natale si è rivolto al team di PirlOverflow: “Mi serve un sistema moderno, scalabile e orchestrato come si deve. Il Natale dipende da voi.”

In questa sessione racconteremo come il team ha progettato SaaS (Santa as a Service), un’architettura distribuita basata su Azure che permette di gestire l’intero flusso delle letterine e coordinare la produzione dei regali. Partiremo da un’app pubblica dove i bambini possono inviare la loro letterina; useremo Azure AI Services per interpretare i desideri dei bambini e salvarli in Azure SQL. Da qui, un’app gestionale interna permette a Babbo Natale di approvare i regali e avviare la produzione tramite un sistema a eventi basato su Azure Service Bus.
Il tutto partendo in locale usando Aspire, che ci consente di modellare, osservare e validare l’intero ecosistema prima del deploy nel cloud.
Una storia natalizia, certo, ma soprattutto un caso concreto di integrazione, orchestrazione e architettura cloud-native su Azure per salvare il Natale… e la reputazione degli elfi.

## Avvio in locale

L'AppHost Aspire avvia localmente i servizi Web e WebApi e ne mostra stato,
log ed endpoint nella dashboard. Non avvia container per SQL Server, Event
Hubs o Blob Storage: queste dipendenze devono essere già disponibili e
configurate. Per il flusso Children completo si usano risorse Azure dedicate,
come descritto nel quickstart qui sotto.

### Prerequisiti

- Windows con PowerShell 7.
- .NET SDK **11.0.100**, richiesto da `global.json`.
- Aspire CLI.
- SQL Server 2025 e risorse Event Hubs e Blob Storage raggiungibili, con
  connessioni e autorizzazioni configurate per l'ambiente di sviluppo.
- Azure Service Bus, se abiliti il relativo trasporto Muflone.
- Certificato HTTPS di sviluppo attendibile, se richiesto dal browser:
  `dotnet dev-certs https --trust`.

Installa Aspire CLI se non è già presente:

```powershell
dotnet tool install --global Aspire.Cli
```

### Configurazione dei secrets dell'AppHost

Gli script salvano la configurazione nei secrets locali dell'AppHost. Dalla
root del repository, puoi lasciare che chiedano i valori interattivamente:

```powershell
.\src\Pirloverflow.SaaS.AppHost\Set-MufloneSecrets.ps1
.\src\Pirloverflow.SaaS.AppHost\Set-FoundrySecrets.ps1
```
In alternativa, puoi passare i file JSON di configurazione:

```powershell
.\src\Pirloverflow.SaaS.AppHost\Set-MufloneSecrets.ps1 -MufloneConfigPath .\muflone.json
.\src\Pirloverflow.SaaS.AppHost\Set-FoundrySecrets.ps1 -FoundryConfigPath .\foundry.json
```

I JSON di esempio contengono segnaposto: sostituiscili solo in copie locali
con i valori del tuo ambiente e non versionare file che contengono credenziali.
Senza un file JSON, `Set-MufloneSecrets.ps1` chiede anche la connection string
di Service Bus e abilita quel trasporto. Gli script avvisano che i secrets
locali non sono cifrati.

Se preferisci configurare direttamente l'ambiente locale dell'AppHost, i nomi
delle variabili equivalenti sono:

| Variabile | Valore |
|-----------|--------|
| `ConnectionStrings__SqlServer` | Connection string SQL |
| `ConnectionStrings__ChildrenDomainEventHub` | Connection string Event Hubs |
| `ConnectionStrings__ChildrenDomainCheckpointBlob` | Connection string Blob Storage |
| `ConnectionStrings__ChildrenMufloneServiceBus` | Connection string Service Bus, se il trasporto è abilitato |
| `Muflone__ServiceBus__Enabled` | `true` per abilitare il trasporto Service Bus |
| `Parameters__mufloneSnapshotSize` | Dimensione snapshot Muflone |
| `Parameters__mufloneEventHubName` | Nome dell'Event Hub |
| `Parameters__mufloneEventHubConsumerGroup` | Consumer group |
| `Parameters__mufloneBlobContainerName` | Container Blob per checkpoint |
| `Children__Analysis__Endpoint`, `Children__Analysis__Deployment`, `Children__Analysis__ApiKey` | Configurazione Foundry facoltativa |

Non inserire credenziali o chiavi nei file versionati.

### Avvio

Dalla root del repository:

```powershell
dotnet tool restore
dotnet restore .\Pirloverflow.SaaS.slnx
aspire run --apphost .\src\Pirloverflow.SaaS.AppHost\apphost.cs
```

Apri la dashboard Aspire e usa gli endpoint mostrati per raggiungere i servizi.
Per arrestare l'esecuzione in primo piano, premi `Ctrl+C`.

## Children: invio delle letterine

La dimostrazione di invio usa Azure SQL Database ed Event Hubs Standard
preesistenti e dedicati; non e' una verifica interamente locale e non
provisiona o cancella risorse Azure. Prerequisiti, configurazione esterna,
comandi di avvio e verifiche sono descritti in
[`specs/002-children-letter-submission/quickstart.md`](specs/002-children-letter-submission/quickstart.md).
Usare esclusivamente dati sintetici.

I test unitari non richiedono Azure. IntegrationTests ed EndToEndTests
richiedono le risorse dedicate e le variabili indicate nel quickstart; un
prerequisito mancante deve fallire esplicitamente, senza skip o fallback a
container/emulatori come prova CES. La workflow manuale
`.github/workflows/children-validation.yml` usa GitHub OIDC e secrets/vars
configurati dall'operatore, non credenziali versionate.