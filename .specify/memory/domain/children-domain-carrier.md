# Children - Domain Carrier

## Scopo e stato

Definire la struttura e i vincoli infrastrutturali del modulo `Children` di
`Pirloverflow.SaaS`. Questo documento guida la successiva implementazione:
non crea i progetti e non rappresenta una specifica di nuove regole di business.

Il modulo comprende due host dello stesso modulo, una Blazor Web App e una
Web API, oltre alle class library necessarie a separare dominio, casi d'uso,
contratti e infrastruttura. Tutti i nuovi progetti usano .NET 11
(`TargetFramework` uguale a `net11.0`).

## Fonti e precedenza

- Richiesta del maintainer: Blazor Web App con interattivita server, Web API
  con Minimal API, class library di dominio basate su Muflone, .NET 11 e
  orchestrazione nell'AppHost Aspire esistente.
- Chiarimento del maintainer: Blazor chiama via HTTP gli endpoint della Web API;
  entrambi i progetti appartengono a `Children`.
- Revisione del maintainer del 2026-11-19: il commit della letterina propaga
  l'evento tramite SQL Change Event Streaming verso Azure Event Hubs.
  Ambiente scelto esplicitamente: Azure SQL Database reale; motivazione
  e limiti in `specs\002-children-letter-submission\research.md`, RD-009-RD-012.
- Revisione del maintainer del 2026-11-25: l'AppHost riceve Azure SQL
  tramite `AddConnectionString`, non tramite `AddAzureSqlServer` o
  `AsExisting`; binding e separazione dei privilegi sono definiti in RD-013.
- `.specify\memory\constitution.md`: ownership dei moduli, integrazione a eventi,
  SQL Server 2025, EF Core e isolamento della persistenza.
- `.specify\assessments\santa-as-a-service\problem.md`: scenario educativo
  fittizio, dati esclusivamente sintetici e tracciabilita della letterina.
- `src\Pirloverflow.SaaS.AppHost\apphost.cs`: AppHost Aspire file-based
  esistente, attualmente senza risorse applicative.
- `Pirloverflow.SaaS.slnx`: solution esistente nella quale registrare i progetti.

La costituzione corrente prevale sulle precedenti memorie di architettura e
database: usare il prefisso `Pirloverflow.SaaS`, la baseline SQL Server 2025
con l'eccezione di ambiente Azure SQL approvata in RD-009, e lo schema
condiviso `dbo`, non introdurre uno schema dedicato a Children.
La data di ratifica nella costituzione e' ancora da completare; questo
documento non la modifica.

## Responsabilita e confini

Children possiede l'invio della letterina e la conservazione del contenuto
originale. L'esperienza pubblica permette al bambino fittizio di compilare
e inviare la letterina e visualizzare l'esito dell'invio.

La lettura operativa da parte di Babbo Natale e l'avvio della produzione
appartengono a `SantaClaus`, non a Children. Elfi e Babbo Natale sono
stakeholder delle fasi successive, non ulteriori servizi da creare qui.
Il percorso complessivo arriva alla consegna; questo carrier copre soltanto
l'invio e il relativo confine di integrazione.

Non introdurre regole non approvate su identita, eta, ammissibilita, numero
massimo di desideri, priorita, formati, lingue o scadenze di invio.
Non utilizzare dati di bambini reali.

## Struttura dei progetti

```text
Pirloverflow.SaaS.slnx
src\
  Directory.Packages.props
  Pirloverflow.SaaS.AppHost\
    apphost.cs
  Pirloverflow.SaaS.ServiceDefaults\
  Children\
    Pirloverflow.SaaS.Children.Web\
    Pirloverflow.SaaS.Children.WebApi\
    Pirloverflow.SaaS.Children.Contracts\
    Pirloverflow.SaaS.Children.Domain\
    Pirloverflow.SaaS.Children.Application\
    Pirloverflow.SaaS.Children.Infrastructure\
  Contracts\
    Pirloverflow.SaaS.Children.IntegrationEvents\
  Pirloverflow.SaaS.Migrations\
```

Le cartelle indicano la destinazione dei progetti da realizzare, non cartelle
vuote da creare anticipatamente. `ServiceDefaults`, contratti di integrazione
e migrazioni sono progetti di supporto, non nuovi moduli di business o host
autonomi.

| Progetto | Tipo | Responsabilita |
|----------|------|----------------|
| `Children.Web` | Blazor Web App | Pagine di compilazione, invio ed esito; interattivita Interactive Server; client HTTP verso WebApi. |
| `Children.WebApi` | ASP.NET Core Web API | Minimal API per l'invio; composizione DI; validazione del trasporto e traduzione dei risultati in risposte HTTP. |
| `Children.Contracts` | Class library | DTO HTTP di richiesta, risposta ed errore condivisi tra Web e WebApi, senza tipi di dominio. |
| `Children.Domain` | Class library | Aggregate root definiti tramite Muflone, entita, value object, identificatori ed eventi di dominio di Children. |
| `Children.Application` | Class library | Caso d'uso di invio, invocazione degli aggregati e astrazioni per repository e pubblicazione affidabile. |
| `Children.Infrastructure` | Class library | Adapter di persistenza e messaggistica, `ChildrenDbContext`, mapping EF Core e registrazione DI. |
| `Children.IntegrationEvents` | Class library indipendente | Contratti degli eventi pubblicati da Children, senza dipendenze dalle implementazioni di Children o SantaClaus. |
| `ServiceDefaults` | Class library tecnica | Service discovery, resilienza HTTP, health check e OpenTelemetry per entrambi gli host. |
| `Migrations` | Class library | Migrazioni EF Core centralizzate secondo la costituzione; nessuna logica di dominio. |

I nomi abbreviati nella tabella hanno tutti il prefisso `Pirloverflow.SaaS`.

## Dipendenze consentite

```text
Children.Web            -> Children.Contracts, ServiceDefaults
Children.WebApi         -> Children.Application, Children.Infrastructure,
                           Children.Contracts, ServiceDefaults
Children.Application    -> Children.Domain, Children.Contracts,
                           Children.IntegrationEvents
Children.Infrastructure -> Children.Application, Children.Domain,
                           Children.IntegrationEvents
Children.Domain         -> Muflone e librerie base .NET
Children.Contracts      -> librerie base .NET
Children.IntegrationEvents -> librerie base .NET
Migrations              -> Children.Infrastructure
```

Muflone e' una dipendenza esplicitamente richiesta per il modello di dominio,
non un'autorizzazione a introdurre dipendenze da database o trasporti nel
dominio. Eventuali pacchetti adapter di Muflone appartengono a Infrastructure
e devono rispettare SQL Server 2025 ed EF Core.

Web non referenzia Domain, Application o Infrastructure e non invoca
direttamente i casi d'uso, anche se Interactive Server esegue il codice sul
server. La comunicazione Web-WebApi avviene esclusivamente via HTTP.
AppHost compone gli host, non referenzia i livelli di business.

## Flusso di invio interno a Children

```text
Browser
  -> Children.Web (Blazor Interactive Server)
  -> HTTP POST Children.WebApi (Minimal API)
  -> Children.Application
  -> Children.Domain (aggregate root Muflone)
  -> Children.Infrastructure (persistenza e pubblicazione affidabile)
```

Web registra i componenti Razor con supporto Interactive Server e abilita
il corrispondente render mode per le pagine di invio. Non usare WebAssembly
come sostituto dell'interattivita server richiesta.

Web usa un client HTTP configurato tramite service discovery Aspire, senza
URL o porte locali hard-coded. La Web API espone il caso d'uso tramite
Minimal API, non controller MVC. Route e payload precisi saranno definiti
insieme al contratto HTTP.

Gli endpoint delegano ad Application: niente logica di dominio, accesso
diretto al DbContext o invio diretto al bus nei delegate HTTP.
La conferma di invio richiede il completamento della registrazione durevole,
non equivale all'approvazione dei desideri o all'avvio della produzione.
Gli errori HTTP usano Problem Details senza dettagli interni; la UI mostra
un errore esplicito quando l'invio fallisce, senza simulare un successo.

## Persistenza e integrazione

Children usa la baseline SQL Server 2025 con l'ambiente Azure SQL Database
approvato in RD-009, tramite EF Core e il provider
`Microsoft.EntityFrameworkCore.SqlServer`. `ChildrenDbContext` e le classi
`IEntityTypeConfiguration<T>` risiedono in Infrastructure; le migrazioni
generate risiedono in `Pirloverflow.SaaS.Migrations`.

Le tabelle sono in `dbo` e hanno ownership Children: nessun accesso alle
tabelle SantaClaus, nessun DbContext condiviso e nessuna foreign key tra
tabelle di moduli diversi. La connessione si chiama `SqlServer` ed e'
fornita dalla configurazione dell'host, senza credenziali nel repository.

L'evento di integrazione della letterina inviata contiene le informazioni
necessarie a SantaClaus per leggerla, mantenendo identificatore della
letterina, contenuto originale e metadati di correlazione. Gli eventi di
dominio Muflone non sono automaticamente contratti pubblici.

La registrazione della letterina, richiesta ed evento immutabile avviene
nella stessa transazione EF. La revisione approvata usa Azure SQL Database
con Change Event Streaming nativo sulla sola tabella pubblica degli eventi,
che propaga gli INSERT committati verso Azure Event Hubs reale.
Nessun dispatcher/publisher applicativo, polling, trigger SQL custom o
dual write database/broker. La precedente indicazione Azure Service Bus
non si applica piu' a questo flusso.

Il CloudEvent CES contiene il contratto applicativo nella riga pubblica:
non equivale direttamente al DTO dell'evento. Identita' e contenuto
applicativi rimangono stabili; il consumer gestisce riconsegne e segmenti.
CES e' in preview, non e' supportato su SQL Server Linux e richiede
un ambiente reale compatibile; l'eccezione Azure SQL e' documentata in RD-009.

Questa integrazione e' distinta dall'HTTP interno a Children:
Children e SantaClaus comunicano solo tramite eventi, senza riferimenti
reciproci ai progetti di implementazione. Qui si definisce il contratto
di uscita, non si implementa SantaClaus. Anche il futuro worker Event Hubs,
i relativi checkpoint, handler e stato sono proprieta' di SantaClaus e
sono interamente fuori scope di questa feature.

## Orchestrazione Aspire

Estendere `src\Pirloverflow.SaaS.AppHost\apphost.cs`, senza creare un secondo
AppHost o sostituire quello file-based con un progetto diverso.

- Registrare i due host con nomi risorsa stabili `children-web` e
  `children-webapi`, utilizzando l'integrazione progetti supportata
  dall'AppHost esistente.
- Fornire a `children-web` il riferimento per la discovery di
  `children-webapi` e la dipendenza di readiness.
- Fornire soltanto a `children-webapi` la connessione `SqlServer` ad Azure
  SQL esterno; Web non riceve connessioni database. La pubblicazione e'
  del motore CES: nessun producer o credenziale Event Hubs negli host web.
  SQL ha la propria identita' di invio, il probe di test quella di ricezione.
- Registrare le connessioni esterne con `AddConnectionString("SqlServer")`
  e `AddConnectionString("SqlServerMigrations")`. Esporre la prima alla
  WebApi e la seconda soltanto alla risorsa migrazioni, entrambe con alias
  locale `SqlServer`. Non modellare server o database con
  `AddAzureSqlServer`, `AsExisting` o `AddDatabase`; nome risorsa Azure del
  server e resource group non sono parametri richiesti dall'AppHost per SQL.
- Modellare le dipendenze di avvio e l'applicazione delle migrazioni prima
  che WebApi diventi pronta a ricevere invii, inclusa la configurazione
  CES prima degli INSERT. Non aggiungere un host worker SantaClaus.
- Registrare ServiceDefaults in entrambi gli host, con health check,
  log, metriche e trace correlabili tramite identificatore della letterina.
  Non inserire il contenuto completo delle letterine nella telemetria.
- Registrare tutti i nuovi progetti nella solution esistente e gestire le
  versioni dei pacchetti centralmente in `src\Directory.Packages.props`.

## Verifiche richieste alla successiva implementazione

- Compilazione di tutti i nuovi progetti per `net11.0` e compatibilita
  verificata delle versioni scelte di Muflone, EF Core e Aspire.
- Invio dalla pagina realmente interattiva server attraverso l'endpoint
  HTTP di WebApi, senza bypass tra UI e Application.
- Test del caso d'uso e degli aggregati senza database; integrazione della
  persistenza e del flusso CES su Azure SQL Database ed Event Hubs reali
  secondo RD-009, non EF Core InMemory o container Linux come prova CES.
- Verifica della durabilita della conferma di invio, del comportamento
  in caso di errore e della pubblicazione affidabile dell'evento.
- Verifica dei riferimenti tra progetti e dell'assenza di accessi o chiamate
  dirette tra Children e SantaClaus.
- Avvio dei due host dall'AppHost esistente e correlazione del percorso
  Web -> WebApi -> persistenza e pubblicazione nella telemetria Aspire.

## Questioni ancora aperte

Definire nel piano implementativo le versioni compatibili dei pacchetti e
le API Muflone effettivamente disponibili, senza assumere firme non verificate.
L'uso di Muflone per gli aggregate root non decide da solo se adottare
event sourcing: un eventuale event store deve comunque rispettare i
vincoli costituzionali di persistenza.

Restano da specificare contratto e route HTTP, campi della letterina,
validazioni di business approvate, politica per i reinvii e requisiti di
autenticazione. Non assegnare valori arbitrari a questi aspetti durante
lo scaffolding.

Il contesto di dominio e' caricato dalle fonti sopra indicate; gli assessment
piu' vecchi contengono dubbi sul contesto educativo superati dal `problem.md`.
Non usarli per inventare policy di invio o per estendere questo carrier
alla produzione dei regali.

XmasDev Domain Context: LOADED - contesto educativo e confini Children
verificati; discrepanze delle memorie precedenti esplicitate.
