# Research: Children - Invio delle letterine

**Date**: 2026-11-10
**Status**: Complete - decisioni risolte; runtime distribuito da verificare in implementazione

## RD-001 - Muflone e compatibilita .NET 11

**Decision**: Muflone 10.2.2 nel Domain, con aggregate root non generico
`Muflone.Core.AggregateRoot`, identificatore locale derivato da `DomainId`
e repository applicativo dedicato. Persistenza dello stato corrente tramite
EF Core 11.0.0; nessun event store e nessuna implementazione forzata
di `Muflone.Persistence.IRepository`.

**Rationale**: Muflone pubblica asset `net10.0` compatibili con `net11.0`.
Il sorgente al commit del pacchetto verifica `Id` di tipo `IDomainId`,
`Version` intera, `Register<T>(Action<T>)` e `RaiseEvent(object)`.
La factory di reidratazione imposta stato e versione senza nuovi eventi.
`IAggregate.ClearUncommittedEvents()` si esegue solo dopo il commit.
Il DTO pubblico e' distinto dall'evento interno Muflone.

Uno spike isolato, fuori dalla repository, ha eseguito con SDK 11.0.100
restore, compilazione ed esecuzione di un aggregate derivato, routing
esplicito di un evento, verifica Version=1 e pulizia degli eventi pendenti.
Lo stesso eseguibile ha configurato `UseSqlServer` con EF 11.0.0 e creato
un `ServiceBusMessage` 7.21.0, senza aprire connessioni. Il grafo risolto
usa `Microsoft.Extensions.Logging` 11.0.0 e non contiene driver EventStore,
MongoDB o Dapper.

La prova verifica le librerie, non database, broker, browser o applicazione
ancora da implementare. Muflone include dipendenze transitive tecniche;
non attivare i relativi servizi nel dominio.

**Alternatives considered**: aggregate custom senza Muflone non soddisfa
la richiesta; full event sourcing e adapter EventStore/Mongo aggiungono
complessita e violano lo stack approvato; il repository Muflone espone
concetti di stream/versioni non necessari al caso d'uso.

**Sources**:
- https://api.nuget.org/v3-flatcontainer/muflone/10.2.2/muflone.10.2.2.nupkg
- https://github.com/CQRS-Muflone/Muflone/blob/af6b5acd9a8b2c5981bac125f0be9f344272d061/src/Muflone/Core/AggregateRoot.cs
- https://github.com/CQRS-Muflone/Muflone/blob/af6b5acd9a8b2c5981bac125f0be9f344272d061/src/Muflone/Persistence/IRepository.cs

## RD-002 - Azure SQL, SQL 2025 e isolamento dell'emulatore

**Decision**: Aspire.Hosting.Azure.Sql 13.6.5,
`AddAzureSqlServer("sql").RunAsContainer(...)`, immagine SQL applicativa
`2025-latest`, database `saas`. Conservare il solo companion SQL Server
2022 dell'emulatore Service Bus come eccezione esplicita a DB-001.

**Approval**: il maintainer ha indicato: "tieni sql server 2022 solo per
l'emulatore. Usa l'integrazione di Azure SQL con sql server 2025 per i moduli".
Decisione architetturale approvata, non sostituzione silenziosa del database
applicativo; non cambia schema, ORM o ownership. Deployment cloud fuori ambito.

**Rationale**: il sorgente Aspire 13.6.5 crea un container companion
separato con tag `2022-latest`; le API per riutilizzare SQL presenti sul
branch principale non sono disponibili nella versione fissata.
`RunAsContainer` Azure SQL consente di configurare il container applicativo.
NuGet conferma Azure.Sql 13.6.5 e MCR conferma `2025-latest`.

**Alternatives considered**: broker Azure reale richiede una sottoscrizione
per la demo; aggiornare Aspire o manipolare annotazioni interne e' fuori
ambito. Condividere il database dell'emulatore con i moduli e' vietato.

**Sources**:
- https://aspire.dev/integrations/databases/efcore/azure-sql/azure-sql-host/
- https://raw.githubusercontent.com/microsoft/aspire/v13.6.5/src/Aspire.Hosting.Azure.Sql/AzureSqlExtensions.cs
- https://raw.githubusercontent.com/microsoft/aspire/v13.6.5/src/Aspire.Hosting.Azure.ServiceBus/AzureServiceBusExtensions.cs
- https://raw.githubusercontent.com/microsoft/aspire/v13.6.5/src/Aspire.Hosting.Azure.ServiceBus/ServiceBusEmulatorContainerImageTags.cs
- https://mcr.microsoft.com/v2/mssql/server/tags/list

## RD-003 - AppHost file-based e migrazioni centralizzate

**Decision**: mantenere AppHost file-based e SDK 13.6.5; usare l'overload
`AddProject(name, projectPath)` con percorsi relativi alla sua directory.
Usare `Aspire.Hosting.EntityFrameworkCore` 13.6.5-preview.1.26559.7 e
`AddEFMigrations` sul progetto WebApi, configurando il progetto centrale
Migrations con `WithMigrationsProject`, la connessione `SqlServer`,
`RunDatabaseUpdateOnStart` e `WaitForCompletion` prima dell'avvio WebApi.

**Rationale**: il progetto Migrations referenzia Infrastructure e ospita
una factory `IDesignTimeDbContextFactory<ChildrenDbContext>`. Il tool EF
usa WebApi come startup project; la project reference WebApi -> Migrations
rende l'assembly disponibile nell'output richiesto dal tool, senza far
applicare migrazioni dal processo WebApi. Infrastructure non referenzia
Migrations e non si crea un host applicativo aggiuntivo.

**Alternatives considered**: migrazioni in Infrastructure violano la
costituzione. Un Worker o un eseguibile manuale di migrazione aggiunge
orchestrazione duplicata rispetto all'integrazione Aspire approvata.
Nessuna conversione dell'AppHost o migrazione ad API Project v2.

**Sources**:
- https://aspire.dev/reference/api/csharp/aspire.hosting/projectresourcebuilderextensions/methods/
- https://raw.githubusercontent.com/microsoft/aspire/v13.6.5/src/Aspire.Hosting/ExecutableResourceBuilderExtensions.cs
- https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/projects
- https://api.nuget.org/v3-flatcontainer/aspire.hosting.entityframeworkcore/index.json

## RD-004 - Idempotenza e stato persistito

**Decision**: `Idempotency-Key` UUID distingue la richiesta volontaria.
Un unico commit EF salva stato letterina, chiave richiesta, evento e
metadati di consegna. L'unicita SQL risolve la concorrenza.
Stessa chiave e stessi dati restituiscono l'esito originale; stessa chiave
con dati diversi produce 409; chiavi diverse producono nuove letterine.

**Rationale**: la correttezza non dipende dal doppio click disabilitato,
dal processo attivo o dall'email. Un contesto nuovo verifica il risultato
dopo un conflitto di unicita o commit ambiguo; se la verifica non e'
possibile il risultato rimane esplicitamente ignoto. Un singolo
`SaveChangesAsync` usa la transazione EF per tutte le righe correlate.

**Alternatives considered**: cache in memoria perde la garanzia al riavvio;
deduplicare per contenuto impedisce gli invii volontari identici;
ritentare un POST con una chiave nuova puo' duplicare una letterina.

## RD-005 - Outbox ed eventi immutabili

**Decision**: record evento append-only separato dalla riga di consegna
mutabile, dispatcher nel processo WebApi, lease concorrente e invio
at-least-once. Topic `children-letter-submitted-v1`; subscription
`children-probe` predisposta prima dell'invio per la dimostrazione.
Identita' messaggio e contenuto non cambiano fra i tentativi.

**Rationale**: SQL e broker non partecipano alla stessa normale transazione
EF. Separare evento e consegna rispetta DB-007 e consente retry senza
riscrivere la storia. Il destinatario deduplica per identita' dell'evento.

**Alternatives considered**: invio senza outbox introduce perdita o eventi
fantasma; marcare consegnato prima dell'ack perde messaggi; promettere
exactly-once e' scorretto. Non serve un Worker indipendente.

## RD-006 - UI Interactive Server e retry

**Decision**: pagina `/letterina` Interactive Server, senza prerender del
form; client HTTP server-side verso WebApi, richiesta pendente conservata
in `sessionStorage` nella stessa scheda.

**Rationale**: conservare richiesta e payload prima dell'invio permette
di riutilizzarli dopo riconnessione/ricaricamento. Recupero fra dispositivi
e dopo chiusura della scheda non sono requisiti.

**Alternatives considered**: chiamare Application direttamente viola il
carrier; WebAssembly/Auto non soddisfano la richiesta; un campo del circuito
non sopravvive al riavvio.

**Source**:
https://learn.microsoft.com/en-us/aspnet/core/blazor/components/render-modes?view=aspnetcore-11.0

## RD-007 - Dimensione dei messaggi

**Decision**: massimo 131072 byte (128 KiB) per il JSON UTF-8 dell'intero
envelope evento; serializzare prima del commit e conservare proprio quella
rappresentazione. HTTP 413 se eccedente, senza registrazione o evento.

**Approval**: il maintainer ha approvato il limite tecnico di 128 KiB
con errore esplicito prima della registrazione.

**Rationale**: margine rispetto ai 256 KiB del trasporto Standard/emulatore.
MessageId, CorrelationId, Subject, ContentType e trace context restano
piccoli e limitati; non copiare header arbitrari o dati utente nelle
application properties. Si misurano byte serializzati, non caratteri.

**Alternatives considered**: troncamento perde il testo; accettare eventi
irrecapitabili impedisce il progresso; claim-check verso i dati Children
viola l'isolamento del consumer.

## RD-008 - Test e osservabilita

**Decision**: xUnit v2 con Microsoft.Playwright, senza adapter specifico;
integrazione con SQL reale, broker emulato e probe idempotente.
End-to-end usa Aspire CLI e URL da `aspire describe`.

**Rationale**: la documentazione esclude `DistributedApplicationTestingBuilder`
per AppHost senza `.csproj`. Non cambiarlo per adattarlo ai test.
Log/span riportano solo identificatori, passaggi e codici errore, non nome,
email o testo; le metriche non hanno label ad alta cardinalita per letterina.

**Alternatives considered**: EF InMemory non certifica SQL Server;
SantaClaus reale allarga lo scope; chiamare solo Application non prova
l'HTTP tra host o l'interattivita server.

**Source**: documentazione Aspire `advanced-testing-scenarios`,
sezione `File-based AppHost limitations`, letta tramite Aspire docs.

## Versioni da fissare

Versioni verificate su NuGet, non dedotte dalla data. Aggiungere solo
le dipendenze effettivamente necessarie a ciascun progetto.

| Dipendenza | Versione |
|------------|----------|
| Muflone | 10.2.2 |
| Microsoft.EntityFrameworkCore.SqlServer / Design / dotnet-ef | 11.0.0 |
| Azure.Messaging.ServiceBus | 7.21.0 |
| Aspire.Hosting.Azure.Sql / Aspire.Hosting.Azure.ServiceBus; AppHost SDK | 13.6.5 |
| Microsoft.Extensions.ServiceDiscovery / Microsoft.Extensions.Http.Resilience | 10.11.0 |
| OpenTelemetry.Extensions.Hosting / OpenTelemetry.Exporter.OpenTelemetryProtocol / OpenTelemetry.Instrumentation.Runtime | 1.20.1 |
| OpenTelemetry.Instrumentation.AspNetCore / OpenTelemetry.Instrumentation.Http | 1.20.2 |
| xunit | 2.9.3 |
| xunit.runner.visualstudio | 3.1.5 |
| Microsoft.NET.Test.Sdk | 18.11.1 |
| Microsoft.Playwright | 1.64.1 |

Design e runner di test sono dipendenze private di sviluppo. Le versioni
ServiceDefaults/test sono pubblicate; il restore completo dei futuri
progetti resta una verifica implementativa. Lo spike ha verificato
in esecuzione il sottoinsieme Muflone/EF/ServiceBus.
Fonte per ciascuna versione: indice
`https://api.nuget.org/v3-flatcontainer/<package-id-minuscolo>/index.json`
e relativo nuspec versionato.

## Stato finale

Scelte risolte; nessuna nuova policy di ammissibilita, numero di desideri
o produzione. Eccezione SQL emulatore e limite di trasporto approvati.
Non sono stati avviati container o risorse cloud durante la pianificazione.
