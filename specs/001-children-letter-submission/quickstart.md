# Quickstart: Children - Invio delle letterine

Questa guida descrive la verifica dopo l'implementazione. Al momento del
piano i progetti non sono ancora generati: i comandi applicativi richiedono
il completamento delle successive attivita. Non avviano SantaClaus e non
eseguono deployment Azure.

Riferimenti: [piano](plan.md), [modello dati](data-model.md),
[contratto HTTP](contracts/http-api.openapi.yaml),
[evento](contracts/integration-event.md).

## Prerequisiti

- SDK .NET 11.0.100, Aspire CLI 13.6.5 e PowerShell 7.
- Docker Desktop o runtime compatibile con container Linux e risorse
  sufficienti per SQL Server 2025, Service Bus emulator e il suo SQL 2022.
- Accettazione delle licenze dei container da parte dell'operatore.
  Nessuna sottoscrizione Azure necessaria per l'esecuzione locale.
- Certificato HTTPS di sviluppo attendibile, se richiesto dal browser:
  `dotnet dev-certs https --trust`.
- Solo dati sintetici, inclusi gli indirizzi email. Non usare dati reali.

## Preparazione e controlli automatici

Eseguire dalla root della repository:

```powershell
dotnet --list-sdks
aspire --version
dotnet tool restore
dotnet restore .\Pirloverflow.SaaS.slnx
dotnet build .\Pirloverflow.SaaS.slnx --no-restore
dotnet format .\Pirloverflow.SaaS.slnx --verify-no-changes --no-restore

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
Avviano Aspire con `--isolated`, volume SQL univoco e porte dinamiche,
leggono gli endpoint da `aspire describe` e arrestano soltanto l'AppHost
del proprio percorso. Non condividono un'istanza con altri utenti.
Test di architettura e dominio non avviano container.

Esito atteso: test su dominio Muflone, riferimenti, HTTP, transazione,
concorrenza, outbox, contratto evento e browser interattivo tutti riusciti.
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

Atteso: SQL applicativo 2025, SQL 2022 soltanto sotto l'emulatore,
migrazione conclusa con successo, host pronti. Subscription `children-probe`
presente prima del primo invio. Nessuna risorsa SantaClaus.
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
dimensione serializzata dell'evento, non il numero di caratteri:
131072 byte accettati, 131073 rifiutati, con casi Unicode/escaping.
Nessun errore deve restituire payload originali, dettagli SQL o segreti.

## Durabilita, broker e diagnostica

| Scenario | Risultato da verificare |
|----------|------------------------|
| Riavvio dopo conferma | Retry restituisce stessa letterina e stesso istante |
| Interruzione prima del commit | Nessuna letterina/evento; errore esplicito |
| Commit con risposta persa | Retry recupera il risultato originale |
| Collegamento al broker interrotto prima dell'ack | Invio confermato, outbox pendente; ripristino consegna senza nuovo invio |
| Crash dispatcher dopo ack ma prima del marcatore | Possibile doppia consegna dello stesso EventId; un solo effetto nel probe |
| Lease scaduto dopo crash | Nuovo dispatcher recupera il lavoro senza riscrivere l'evento |
| Guasto permanente di configurazione | Stato diagnostico degradato/Blocked, evento conservato e recuperabile |
| Migrazione fallita | WebApi non pronta e nessuna falsa conferma |

Il probe esiste soltanto come supporto di test/demo e non implementa lettura
operativa o produzione. I test confrontano il payload con lo schema e
verificano che tutte le tabelle applicative siano in `dbo` del database 2025.

Per seguire gli invii:

```powershell
aspire logs children-webapi --apphost $appHost --non-interactive
aspire otel traces --apphost $appHost --non-interactive
```

Il presentatore deve distinguere ricezione, commit e consegna, individuare
l'interruzione controllata usando identificatori e telemetria, senza codice
o testo della letterina. Nome/email/testo non compaiono nei log, span o
label delle metriche.

Non cancellare volumi o ricreare l'emulatore per simulare una semplice
indisponibilita: un reset del broker dopo l'ack non prova il recupero
della consegna. Per i guasti usare le fixture con connettivita interrotta
e stato conservato.

## Arresto

```powershell
aspire stop --apphost $appHost --non-interactive
```

Arrestare soltanto l'istanza avviata da questa guida. Non usare `--all`,
`--force` o cancellazioni dei volumi. Le fixture eliminano soltanto
snapshot e risorse temporanee da loro create e identificate univocamente.
