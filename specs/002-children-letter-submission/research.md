# Research: Children - Invio delle letterine

**Date**: 2026-11-19
**Status**: Complete - decisioni risolte; runtime distribuito da verificare in implementazione

**Revisione CES**: RD-009-RD-013 sono le decisioni correnti per ambiente,
pubblicazione, formato wire e verifica. Sostituiscono le parti incompatibili
di RD-002, RD-004, RD-005, RD-007 e RD-008. Le verifiche storiche di libreria
non dimostrano l'esecuzione di CES o delle nuove risorse Azure.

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

## RD-002 - Azure SQL, SQL 2025 e isolamento dell'emulatore (superata da RD-009)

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
Un unico commit EF salva stato letterina, chiave richiesta ed evento.
Con la revisione CES non si salvano metadati di consegna applicativi.
L'unicita SQL risolve la concorrenza.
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

## RD-005 - Outbox ed eventi immutabili (trasporto superato da RD-010)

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
envelope applicativo; serializzare prima del commit e conservare proprio
quella rappresentazione. HTTP 413 se eccedente, senza registrazione o evento.
RD-011 distingue questo limite dalla dimensione del CloudEvent CES esterno.

**Approval**: il maintainer ha approvato il limite tecnico di 128 KiB
con errore esplicito prima della registrazione.

**Rationale**: il limite approvato viene conservato nel cambio di trasporto,
non e' una quota Event Hubs o CES. Si misurano byte serializzati,
non caratteri. Envelope CES, schema riga, escaping e segmentazione
richiedono una verifica separata, descritta in RD-011.

**Alternatives considered**: troncamento perde il testo; accettare eventi
irrecapitabili impedisce il progresso; claim-check verso i dati Children
viola l'isolamento del consumer.

## RD-008 - Test e osservabilita

**Decision**: xUnit v2 con Microsoft.Playwright, senza adapter specifico;
integrazione con SQL reale e probe idempotente. Il precedente broker
emulato e' sostituito dalle dipendenze reali di RD-009/RD-012.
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
| Azure.Messaging.EventHubs (solo test/probe) | 5.12.2 |
| AppHost SDK | 13.6.5 |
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
in esecuzione il sottoinsieme storico Muflone/EF/ServiceBus, non il nuovo
SDK Event Hubs. La versione Event Hubs e' stata verificata nell'indice NuGet;
restore, build e round-trip restano attivita implementative. Le integrazioni
hosting Azure.Sql/Azure.ServiceBus non sono necessarie con risorse esterne
referenziate tramite connection string; rimuoverle se non hanno altri usi.
Fonte per ciascuna versione: indice
`https://api.nuget.org/v3-flatcontainer/<package-id-minuscolo>/index.json`
e relativo nuspec versionato.

## RD-009 - Ambiente CES approvato

**Decision**: Azure SQL Database ed Azure Event Hubs Standard reali,
gia' predisposti. Il maintainer ha scelto `azure-sql` dopo il chiarimento
sull'assenza di supporto CES su SQL Server 2025 Linux.
Si tratta della decisione architetturale esplicita di ambiente ammessa
da DB-001: la baseline SQL Server 2025 locale e il container standard
DB-009 sono sostituiti per questa feature, non per l'intero repository.
Provider EF SqlServer 11.0.0, `ChildrenDbContext`, dbo e migrazioni
centralizzate rimangono invariati.

**Rationale**: CES e' in preview, non supporta SQL Server Linux e usa
solo endpoint pubblici Event Hubs. Il precedente percorso tutto locale
non puo' verificare il requisito, neppure sostituendo soltanto il broker.
La demo richiede sottoscrizione, permessi, connettivita e costi Azure.

**Alternatives considered**: SQL Server 2025 Windows + Event Hubs reale,
proposto ma non scelto; container Linux, Event Hubs emulator e CDC/custom
publisher non soddisfano il percorso richiesto. Non sostituire CES con
un dispatcher se il servizio non e' raggiungibile.

## RD-010 - Pubblicazione nativa dal commit SQL

**Decision**: registrare letterina, richiesta idempotente e riga pubblica
`ChildrenIntegrationEvents` in una sola transazione EF; iscrivere solo
quest'ultima tabella a CES. L'INSERT committato scatena la pubblicazione
su Event Hubs. Nessuna tabella `ChildrenOutboxDeliveries`, lease,
`BackgroundService`, SDK producer nella WebApi o trigger SQL custom.

**Rationale**: mantenere una riga di integrazione append-only evita che
il contratto tra bounded context coincida con tutte le tabelle private.
Non e' un dispatcher outbox: CES legge il transaction log e gestisce
invio/avanzamento at-least-once. L'evento conserva EventId applicativo
e payload autonomo; SantaClaus non deve leggere Children.

Configurare CES prima del primo invio: non esegue snapshot degli insert
precedenti. Migrazioni e configurazione passano dalla pipeline EF, con
identita' privilegiata distinta da quella runtime. Verificare recovery FULL,
master key, credential Managed Identity e ruolo Event Hubs Data Sender
dell'identita' SQL sul solo hub. Stream group con `destination_type=AzureEventHubs`,
encoding `JSON`, `max_message_size_kb=256`, partition scheme `Table`.
Non usare i destination type SQL Server/MI o AMQP deprecato.

Azure SQL non richiede `PREVIEW_FEATURES=ON`, diversamente da SQL Server
2025. Parametri di ambiente e password master key provengono dal secret
store; non sono inseriti nelle migration versionate. La pipeline verifica
configurazioni esistenti senza disabilitare/ricreare lo stream a ogni avvio.

**Alternatives considered**: streaming di tutte le tabelle espone dettagli
privati e genera piu' eventi per invio; streaming della sola letterina
accoppia lo schema dell'aggregate al consumer; transformer aggiuntivo o
publisher WebApi duplica la responsabilita' affidata a CES.

## RD-011 - CloudEvent CES e contratto applicativo

**Decision**: conservare il JSON applicativo originale in `PayloadJson`
`nvarchar(max)`, non nel tipo SQL `json` (colonna ignorata da CES).
Il JSON schema esistente descrive il payload applicativo, non il messaggio
wire CES. Il messaggio Event Hubs e' un CloudEvent nativo
`com.microsoft.SQL.CES.DML.V1`: il consumer decodifica `data`, poi
`eventrow.current`, quindi `PayloadJson`. Il trasporto non puo' essere
configurato per emettere direttamente il vecchio body Service Bus.

**Rationale**: l'envelope esterno e' prodotto dal motore, non da Children.
`id`, `logicalid` e offset non sostituiscono EventId. Consegna almeno una
volta, possibili segmenti identificati da logicalid/segmentindex/finalsegment.
Il probe deve gestire segmenti fuori ordine/duplicati e segnalare gruppi
incompleti; non interpretarli come eventi applicativi distinti.

Il limite 128 KiB si applica al JSON applicativo prima del commit.
Verificare anche la dimensione delle colonne, inferiore al limite CES
di 1 MiB per colonna: CES tronca valori eccedenti senza errore.
In `nvarchar`, 128 KiB UTF-8 danno al massimo 256 KiB UTF-16 per il
documento, sotto tale soglia. Configurare il limite LOB `max text repl size`
se applicabile all'ambiente; verificare esplicitamente con un INSERT
oltre 65536 byte sulla piattaforma Azure SQL scelta. Nessun fallback
che accetti un valore troncato o riduca il limite approvato.

Le migration preservano contenuto e identificatori esistenti convertendo
PayloadUtf8 in PayloadJson senza normalizzare/riscrivere il JSON; validare
il round-trip UTF-8 e fermare la migrazione in caso di divergenza.
Non eliminare eventi pendenti durante il cutover: CES non li cattura
retroattivamente. La migrazione verifica l'assenza di storico da trasferire;
se presente, il cutover resta bloccato fino a una procedura esplicita di
backfill verificata, senza cancellazione o reinserimento degli eventi.

**Alternatives considered**: considerare il CES CloudEvent identico al
DTO applicativo rompe il parsing; presumere un unico messaggio ignora
escaping e segmentazione; aumentare il limite business non e' richiesto.

## RD-012 - Verifica e gestione operativa, senza worker SantaClaus

**Decision**: probe test-side tramite Azure.Messaging.EventHubs 5.12.2,
consumer group dedicato `children-probe`, soltanto permessi di ricezione.
Nessun servizio worker o checkpoint store di business. Il futuro worker
e le sue proiezioni appartengono esclusivamente a SantaClaus, fuori scope.

Verificare il percorso EF -> CES -> hub su risorse dedicate alla run.
Provocare un'interruzione controllata del solo accesso SQL -> hub della
fixture, poi ripristinarlo senza disabilitare CES o ricreare lo stream.
Il commit resta confermabile durante l'interruzione, finche' SQL dispone
di spazio; il recupero non richiede un nuovo POST.

**Rationale**: CES trattiene il log non ancora consegnato, che puo'
crescere fino a esaurire lo spazio. Monitorare DMVs CES/errori, utilizzo
log e ricezione probe, separando commit da consegna osservata.
Nessun marcatore Published inventato nella WebApi.
La retention Event Hubs e' finita: verificarne l'adeguatezza al test;
un consumer spento oltre retention non ha recupero automatico garantito.
Replay dal medesimo offset prova che il probe deduplica per EventId.
Un singolo consumer non certifica l'idempotenza del futuro worker.

**Alternatives considered**: mock ed emulatori sono utili nei test unitari
ma non provano CES; avviare SantaClaus estende lo scope; resettare il broker
o cancellare log non simula un'interruzione senza perdita.

## RD-013 - Azure SQL esterno tramite AddConnectionString

**Decision (aggiornata dal maintainer il 2026-11-25)**: fornire Azure SQL
Database gia' predisposto all'AppHost esclusivamente tramite
`builder.AddConnectionString("SqlServer")` e
`builder.AddConnectionString("SqlServerMigrations")`. Questa revisione
sostituisce la precedente registrazione con `AddAzureSqlServer` e
`AsExisting`: non modellare logical server o database con risorse hosting
Azure.Sql e non usare `AddDatabase`. Nessun provisioning o fallback locale.

Le connessioni SQL runtime e migrations restano esterne e distinte, entrambe
dirette al database `saas`: il principal WebApi mantiene i soli permessi
applicativi, mentre quello privilegiato e' esposto solo al job migrations.
Usare rispettivamente `WithReference(runtimeSqlConnection, "SqlServer")` e
`WithReference(migrationsSqlConnection, "SqlServer")`, conservando l'alias
`SqlServer` atteso dal contesto EF in ciascun processo. Web non riceve
connessioni SQL.

**Rationale**: l'AppHost deve distribuire la configurazione di connessione,
non descrivere o gestire la risorsa Azure SQL. `AddConnectionString` evita
la dipendenza dai metadati Azure del server e mantiene la separazione dei
privilegi senza salvare segreti nella repository. La raggiungibilita' del
database e' verificata esplicitamente, non tramite readiness di una risorsa
SQL locale inesistente.

**Required external inputs**: `ConnectionStrings:SqlServer` e
`ConnectionStrings:SqlServerMigrations`, da ambiente o secret store, con
database `saas` e principal distinti. I parametri AppHost
`existingSqlServerName` e `existingSqlServerResourceGroup` non sono piu'
richiesti e devono essere rimossi. Subscription/tenant, ownership delle
risorse, nomi namespace/hub e identita' Sender/Receiver restano prerequisiti
di verifica Azure/CES definiti da RD-009-RD-012, non input della registrazione
SQL in Aspire. Rimuovere la dipendenza hosting Azure.Sql se inutilizzata.

## Fonti CES verificate il 2026-11-19

- https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/overview?view=sql-server-ver17
- https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/configure?view=sql-server-ver17
- https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/message-format?view=sql-server-ver17
- https://learn.microsoft.com/sql/relational-databases/system-stored-procedures/sys-sp-create-event-stream-group-transact-sql?view=sql-server-ver17
- https://api.nuget.org/v3-flatcontainer/azure.messaging.eventhubs/index.json

## Stato finale

Scelte risolte; nessuna nuova policy di ammissibilita, numero di desideri
o produzione. Ambiente Azure SQL scelto esplicitamente; limite applicativo
invariato. CES rimane preview e il round-trip reale e' una verifica
implementativa obbligatoria. Nessuna risorsa cloud avviata o modificata
durante la pianificazione.
