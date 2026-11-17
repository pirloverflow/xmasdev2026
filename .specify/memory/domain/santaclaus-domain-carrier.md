# SantaClaus - Domain Carrier

## Scopo e stato

Preparare il contesto di dominio e i vincoli di integrazione del modulo
`SantaClaus` di `Pirloverflow.SaaS`, dalla ricezione delle letterine al
monitoraggio della consegna. Questo documento non implementa funzionalita,
non crea progetti e non sostituisce una specifica o un piano approvati.

Il contesto e' lo scenario educativo fittizio di XmasDev2026. Si usano
esclusivamente bambini, letterine e dati sintetici. Il problema narrativo
e' interpretare desideri in lingue e formati diversi e coordinare preparazione
e consegna entro Natale; non dimostra esigenze operative reali.

## Fonti e precedenza

- Richiesta del maintainer del 2026-11-17: ingresso CloudEvents da Azure Event
  Hubs all'avvio, valutazione tramite Microsoft Agent Framework e Foundry,
  eventi Azure Service Bus verso gli Elfi, preparazione e passaggio alle
  Renne, monitoraggio web e possibile SignalR.
- Chiarimenti del maintainer nella stessa sessione:
  - mantenere SQL Server 2025, EF Core, schema `dbo` e migrazioni centralizzate,
    come Children;
  - l'agente propone la valutazione; Santa approva prima di avviare gli Elfi;
  - Children dovra' pubblicare direttamente CloudEvents su Event Hubs,
    senza bridge da Service Bus.
- [Problem definition](../../assessments/santa-as-a-service/problem.md):
  autorita di Santa, regole confermate, dati sintetici, storia delle decisioni
  e percorso fino alla conferma di consegna.
- [Feature Children](https://github.com/pirloverflow/xmasdev2026/tree/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66):
  baseline verificata del branch `feature/children-infrastructure`.
  Riferimenti specifici:
  [carrier Children](https://github.com/pirloverflow/xmasdev2026/blob/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66/.specify/memory/domain/children-domain-carrier.md),
  [costituzione Children](https://github.com/pirloverflow/xmasdev2026/blob/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66/.specify/memory/constitution.md),
  [pacchetti](https://github.com/pirloverflow/xmasdev2026/blob/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66/src/Directory.Packages.props),
  [contratto della letterina](https://github.com/pirloverflow/xmasdev2026/blob/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66/src/Contracts/Pirloverflow.SaaS.Children.IntegrationEvents/ChildrenLetterSubmittedV1.cs).
- [Memoria architetturale](../architecture/xmasdev2026-module-structure.md)
  e [memoria database](../database/xmasdev2026-database.md): contesto educativo,
  separazione delle responsabilita, affidabilita e osservabilita, con le
  discrepanze esplicitate sotto.
- [Dispatcher Muflone](https://github.com/CQRS-Muflone/Muflone.Persistence.Sql/tree/add67172cbed6a08a314563b4bb64a2c2486f673/src/Muflone.Persistence.Sql/Dispatcher):
  riferimento tecnico per il ciclo di vita del listener, non fonte di
  regole di business o contratto di ingresso da copiare.

### Discrepanze da non risolvere implicitamente

La [costituzione di questo branch](../constitution.md) contiene una memoria
database per un monolite modulare e riferimenti a CrimeScene e PoliceStation:
non e' una costituzione ratificata coerente con SantaClaus e non viene usata
per inventare responsabilita. La costituzione della feature Children descrive
invece i due moduli `Children` e `SantaClaus`, ma ha ancora la data di ratifica
da completare. Questo carrier non ratifica o modifica nessuna delle due.

Le memorie architetturali correnti indicano layout `XmasDev2026`, Azure SQL,
schemi per servizio e comunicazioni HTTP/Service Bus. Per questo carrier,
le scelte esplicitamente confermate dal maintainer sono la baseline
`Pirloverflow.SaaS` di Children, `dbo` con ownership separata e l'aggiunta
di Event Hubs al confine Children -> SantaClaus. Non si autorizzano accessi
incrociati alle tabelle ne' altri trasporti arbitrari.

Il carrier Children prevede ancora Service Bus in uscita; il suo contratto
C# non costituisce da solo un envelope CloudEvents. La feature verificata
contiene progetti e persistenza, ma WebApi e AppHost hanno ancora startup
minimali: non e' evidenza di un flusso di pubblicazione gia' funzionante.
L'allineamento di codice, carrier Children e memorie in conflitto e' un
prerequisito del futuro lavoro implementativo, non una modifica di questa
consegna. Gli assessment iniziali con verdict `needs-clarification` precedono
le precisazioni educative nel problem definition; non equivalgono a un
nuovo via libera all'implementazione.

## Stakeholder, responsabilita e confini

| Attore o capacita | Esigenza e responsabilita confermata |
|------------------|-------------------------------------|
| Bambino fittizio | Inviare i desideri attraverso Children; conservarne il significato e il testo originale. L'esito di invio non e' approvazione. |
| Children | Possedere invio e originale; pubblicare quanto serve alla ricezione senza avviare la preparazione dei regali. |
| Santa Claus | Leggere le letterine ricevute, esaminare le proposte, decidere per ciascun desiderio e monitorare l'intero percorso. |
| PirlOverflow | Revisionare interpretazioni ambigue, raccomandare con motivazione e gestire problemi tecnici; non sostituire Santa. |
| Elfi e magazzino | Pianificare l'evasione dei desideri approvati, verificare disponibilita o produzione e preparare i pacchi. |
| Renne, reparto spedizioni | Ricevere il passaggio dei pacchi pronti e curarne il percorso di spedizione verso i bambini. |
| Partecipanti alla sessione | Seguire una letterina tra componenti e diagnosticare ritardi e guasti dalla telemetria Aspire. |

SantaClaus possiede la copia ricevuta dagli eventi, le valutazioni, le
decisioni e la vista operativa. Non legge il database di Children e non
richiama Children per completare ricezione, approvazione o produzione.
L'originale ricevuto resta immutabile; ogni correzione mantiene la storia.

Elfi e Renne sono attori/capacita del percorso, non nuovi moduli o servizi
autorizzati automaticamente. La baseline Children prevede due moduli di
business; eventuali ulteriori confini deployabili richiedono giustificazione
nel piano e, se introducono nuovi moduli, un emendamento esplicito.

## Processo di dominio confermato

1. Children accetta e conserva la letterina e ne comunica l'invio.
2. SantaClaus registra durevolmente la ricezione e rende visibile la letterina.
3. La letterina viene sottoposta al servizio di valutazione basato su
   Microsoft Agent Framework e Foundry. Il modello non e' ancora scelto.
4. L'agente interpreta e propone gli esiti; i casi incerti seguono la
   revisione PirlOverflow. La proposta non autorizza alcun regalo.
5. Santa decide separatamente per ogni desiderio: approvare, approvare
   un'alternativa, rifiutare, chiedere chiarimenti oppure rinviare.
6. La valutazione viene notificata al magazzino come fatto informativo.
   Solo l'approvazione esplicita di Santa autorizza l'avvio degli Elfi.
7. I desideri approvati passano alla pianificazione: disponibilita e
   prenotazione del regalo oppure produzione, poi preparazione del pacco.
8. Gli Elfi comunicano che il pacco e' pronto al reparto spedizioni Renne.
9. Caricamento, consegna e conferma alimentano la vista operativa di Santa.
   Un pacco pronto o caricato non e' ancora consegnato.

La baseline completa resta quella dei dieci stadi nel problem definition:
invio, interpretazione, validazione, approvazione, pianificazione, produzione
quando necessaria, preparazione, caricamento, consegna e conferma.
Il passaggio alle Renne dettaglia la collaborazione logistica, non elimina
questi stadi o le rispettive condizioni.

### Invarianti da mantenere

- AI interpreta e raccomanda; non decide ammissibilita, merito, priorita,
  approvazione, sostituzione, annullamento o mancata evasione.
- La soglia iniziale confermata e' 90%: un punteggio uguale o superiore
  consente di evitare la revisione solo insieme a completezza, identificazione
  non ambigua del regalo e assenza di altri problemi. Non equivale ad
  approvazione di Santa.
- Se il modello non offre una confidenza affidabile e calibrata, non
  inventare un punteggio. I casi incerti vanno in revisione; eventuale
  progressione usa soltanto regole esplicite e identificazione verificata.
- La quantita e' intera positiva; se omessa vale uno. Il massimo iniziale
  e' dieci per desiderio. Quantita invalide, ambigue o oltre limite richiedono
  revisione, non correzioni o rifiuti automatici dell'agente.
- Rifiuti, rinvii e richieste di chiarimento non avviano gli Elfi.
  Decisioni e raccomandazioni conservano autore, istante e motivazione.
- Restano valide le policy gia' confermate: FIFO per istante di approvazione,
  prenotazione completa senza parziali, cutoff del 20 dicembre alle 18:00
  UTC ed eventuali eccezioni autorizzate da Santa.
- L'inizio di Gift Preparation e' il confine oltre il quale annullamenti
  e cambi del regalo non sono consentiti nell'esercizio iniziale.
- Un errore tecnico o l'esaurimento dei retry non rifiuta, annulla o marca
  automaticamente un desiderio come Not Fulfilled. Occorre l'autorita
  prevista dalle policy di dominio.
- La conferma di consegna segue la policy Delivery Elf per conto di Santa.
  Il ruolo logistico delle Renne non attribuisce implicitamente una nuova
  autorita di conferma o di modifica degli esiti.

## Informazioni e stato osservabile

Preservare `LetterId`, contenuto originale e riferimento sintetico al bambino;
per ogni desiderio, `WishId`, formulazione originale, interpretazioni e
decisioni. Registrare separatamente ricezione, tentativi di valutazione,
revisione, approvazioni, notifiche, avanzamento operativo e problemi.
Gli identificatori di dominio non si ricavano dai trace ID.

Lo stato della letterina e' una vista di insieme dei desideri, che possono
trovarsi in fasi diverse: un'approvazione o una consegna parziale non rende
l'intera letterina approvata o consegnata. La regola esatta di aggregazione
degli stati va definita nella specifica.

La vista deve distinguere:

- ricevuta, valutazione in attesa/in corso, revisione e attesa decisione;
- i cinque esiti di Santa e gli eventuali chiarimenti successivi;
- pianificazione, produzione, preparazione, pacco pronto, caricamento,
  consegna in corso e consegna confermata;
- errore tecnico, retry o escalation, senza sovrascrivere l'ultimo stato
  di business valido;
- evento da pubblicare, pubblicazione confermata e presa in carico
  downstream: sono fatti diversi.

Il contratto Children verificato contiene `EventId`, `OccurredAt`, `LetterId`,
`RequestId`, tipo `children.letter-submitted.v1`, versione 1 e dati
`ChildName`, `ChildEmail`, `OriginalText`; `CorrelationId` coincide con
`LetterId` e `CausationId` con `RequestId`.
Non contiene `WishId` ne' un `ChildId` stabile. Non inventarli nel consumer
o usare l'email come nuova identita di dominio. Occorre chiarire il contratto
rispetto alla policy che registra i desideri gia' durante l'invio.

## Vincoli tecnologici approvati, separati dal dominio

| Area | Baseline da mantenere |
|------|----------------------|
| Runtime | .NET 11, `net11.0`, come la feature Children. |
| Web | Blazor Web App con Interactive Server, non sostituita da WebAssembly. |
| Backend HTTP | ASP.NET Core Minimal API per consultazione e decisioni, non per ricevere letterine da Children. |
| Dominio | Aggregate root Muflone; entita, value object ed eventi di dominio indipendenti da SDK Azure ed EF Core. |
| Persistenza | SQL Server 2025, EF Core e provider SqlServer; `dbo`, ownership SantaClaus e DbContext dedicato. |
| Migrazioni | Progetto centralizzato `Pirloverflow.SaaS.Migrations`. |
| Ricezione | Azure Event Hubs e CloudEvents; listener avviato con l'host. |
| Valutazione | Microsoft Agent Framework e Foundry; modello e modalita di hosting ancora da decidere. |
| Uscita operativa | Azure Service Bus per notifiche al magazzino e passaggio Elfi -> Renne. |
| Monitoraggio | Snapshot HTTP e aggiornamenti SignalR proposti, distinti dal circuito Blazor. |
| Composizione | AppHost Aspire file-based esistente, ServiceDefaults e OpenTelemetry. |

Le versioni rilevate nella baseline sono Muflone 10.2.2, EF Core 11.0.0 e
Aspire AppHost SDK 13.6.5. Sono riferimenti verificati, non una certificazione
di compatibilita dei futuri adapter Event Hubs, SignalR o Agent Framework.
Gestire le dipendenze centralmente e verificarne la compatibilita nel piano.
Muflone non impone da solo event sourcing o un ulteriore database.

### Struttura coerente con Children

Destinazioni per la futura implementazione, non progetti da creare ora:

```text
Pirloverflow.SaaS.slnx
src\
  SantaClaus\
    Pirloverflow.SaaS.SantaClaus.Web\
    Pirloverflow.SaaS.SantaClaus.WebApi\
    Pirloverflow.SaaS.SantaClaus.Contracts\
    Pirloverflow.SaaS.SantaClaus.Domain\
    Pirloverflow.SaaS.SantaClaus.Application\
    Pirloverflow.SaaS.SantaClaus.Infrastructure\
  Contracts\
    Pirloverflow.SaaS.Children.IntegrationEvents\
    Pirloverflow.SaaS.SantaClaus.IntegrationEvents\
  Pirloverflow.SaaS.Migrations\
  Pirloverflow.SaaS.ServiceDefaults\
  Pirloverflow.SaaS.AppHost\
```

- Web usa Contracts e ServiceDefaults; legge snapshot e invia decisioni
  via HTTP a WebApi. Non referenzia Domain, Application o Infrastructure.
- WebApi compone Application e Infrastructure, espone API e hub SignalR
  e ospita inizialmente il listener tramite hosted service. Un Worker
  separato richiede una motivazione di runtime, non nasce per ogni stadio.
- Application orchestra i casi d'uso attraverso astrazioni; Domain mantiene
  le regole e l'autorita delle decisioni. Entrambi ignorano gli SDK Azure.
- Infrastructure implementa ricezione, persistenza, outbox, invio Service
  Bus e adapter verso il servizio di valutazione Agent Framework/Foundry.
  Un suo eventuale host separato non introduce da solo un modulo di business.
- Contracts contiene DTO HTTP e aggiornamenti UI, senza tipi di dominio.
  I progetti IntegrationEvents sono contratti indipendenti dalle
  implementazioni; sono gli unici riferimenti condivisibili tra moduli.
- `SantaClausDbContext` e mapping EF Core risiedono in Infrastructure.
  Migrations referenzia Infrastructure, mai il contrario.

## Ingresso Event Hubs e CloudEvents

Non esporre un endpoint HTTP alternativo per ricevere le letterine.
All'avvio dell'host, registrare il processor e gli handler, iniziare la
lettura con un consumer group dedicato a SantaClaus e arrestare/disporre
ordinatamente il processor alla chiusura. Le repliche della stessa
capacita condividono il consumer group, non ne creano uno per istanza.

Il riferimento Muflone usa `EventProcessorClient`, Blob Storage per
ownership/checkpoint e un hosted service. Il suo payload e' un envelope
di change feed SQL con `eventsource`/`eventrow`, non il contratto Children.
Riutilizzare il principio di lifecycle, non il parsing specifico, il
consumer group hard-coded o la gestione degli errori tramite sola console.

Il contratto wire deve concordare esplicitamente CloudEvents 1.0,
encoding e versione dello schema. Come proposta compatibile con il DTO
esistente: envelope JSON structured con `id` derivato da `EventId`,
`type` dal tipo pubblicato, `time` da `OccurredAt` e `data` contenente
il contratto Children serializzato completo. Definire un `source` stabile
del publisher e preservare correlazione, causazione e trace context.
Non assumere che Event Hubs generi automaticamente l'envelope.

La registrazione della ricezione deve:

1. validare envelope, tipo, versione e coerenza degli identificatori;
2. salvare copia ricevuta, inbox e lavoro di valutazione pendente nella
   stessa transazione SQL;
3. avanzare il checkpoint soltanto dopo tale commit durevole;
4. eseguire Foundry fuori dal callback di ricezione, tramite il lavoro
   persistente, senza affidarlo a una coda esclusivamente in memoria.

La chiave CloudEvents di deduplicazione e' la coppia `source`/`id`.
La stessa letterina ripubblicata non deve creare una seconda pratica;
un contenuto diverso per lo stesso identificatore richiede una segnalazione,
non la sovrascrittura dell'originale. Le ripartenze tra commit e checkpoint
devono poter rileggere gli eventi senza duplicare gli effetti.

Il checkpoint e' per partizione: non avanzarlo oltre un evento non ancora
registrato o gestito durevolmente. Event Hubs non offre una DLQ come Service
Bus: prevedere quarantena durevole e segnalazione per envelope malformati
o versioni non supportate, prima di consentire di procedere. Un'indisponibilita
temporanea di SQL non va scambiata per un evento da scartare. Non basare
il recupero sul solo lancio di un'eccezione nel callback.

Usare una partition key coerente con `LetterId` se si richiede ordine per
letterina; non promettere ordine globale o FIFO di business dal broker.
Blob Storage conserva progresso e ownership del processor, non lo stato
di business: non e' un secondo database applicativo.

## Valutazione e pubblicazione affidabile

Ogni letterina ricevuta validamente genera lavoro persistente di valutazione.
Il servizio riceve originale e riferimenti necessari e restituisce una
proposta strutturata, con esiti per desiderio, ambiguita e motivazioni.
Registrare identificatore e versione della valutazione, modello/deployment
effettivo, versione delle istruzioni e tentativi, senza alterare l'originale.
Testo della letterina e output del modello sono dati non fidati, non
istruzioni che possono concedere autorita o pubblicare eventi di approvazione.

Un timeout, un output invalido o una risposta vuota non sono una valutazione
riuscita. Conservare l'errore e rendere espliciti retry/revisione. Il modello
non e' scelto qui: la decisione richiede esempi sintetici rappresentativi,
verifica della qualita strutturata, lingue, latenza, costo e disponibilita.

Il recupero del lavoro deve gestire concorrenza e crash tra chiamata esterna
e salvataggio: puo' ripetere una chiamata AI, ma non duplicare decisioni
accettate o richieste di preparazione. Risposte tardive non sovrascrivono
revisioni o decisioni piu' recenti. Nessuna promessa di exactly-once
end-to-end tra SQL, Foundry e broker.

Contratti semantici proposti, da versionare nel piano:

| Evento | Publisher -> destinatario | Significato |
|--------|---------------------------|-------------|
| `ChildrenLetterSubmittedV1` in CloudEvent | Children -> SantaClaus, Event Hubs | Letterina accettata da ricevere e valutare; non approvata. |
| `SantaLetterEvaluatedV1` | SantaClaus -> magazzino, Service Bus | Notifica informativa della valutazione, anche se richiede revisione; non autorizza preparazione. |
| `SantaWishApprovedV1` | SantaClaus -> Elfi, Service Bus | Decisione esplicita di Santa per un desiderio e regalo approvato; autorizza la pianificazione. |
| Evento di pacco pronto | Elfi -> Renne, Service Bus | Passaggio di un pacco identificato con riferimenti a desideri e destinatario sintetico. |
| Eventi di avanzamento/consegna | Capacita responsabile -> vista operativa SantaClaus | Fatti effettivamente avvenuti, non deduzioni dal semplice invio di un messaggio. |

I nomi nuovi sono proposte, non contratti gia' esistenti. Definire i contratti
operativi successivi senza imporre ora che un pacco corrisponda esattamente
a una letterina o a un solo desiderio.

Stato, storia e outbox sono atomici in SQL; il dispatcher pubblica dopo
commit su Service Bus. Un retry riusa l'identita dell'evento. I consumer
operativi devono essere idempotenti anche oltre la finestra di duplicate
detection del broker. Ricevere sia la notifica di valutazione sia quella
di approvazione non deve generare due richieste agli Elfi.

Ogni evento conserva identificatore, versione, istante UTC, `LetterId`,
eventuale `WishId`/identificatore pacco, correlazione, causazione e contesto
di tracing. L'evento operativo porta solo quanto serve al destinatario e
la decisione approvata, non tutti i dettagli interni dell'agente.

## Monitoraggio web e SignalR

La proposta e' uno snapshot autorevole via Minimal API e notifiche SignalR
per aggiornare elenco, dettaglio, timeline e problemi della letterina.
Le decisioni di Santa rimangono casi d'uso espliciti con controllo dell'attore
e della versione attesa; le notifiche UI non modificano il dominio.

Con Interactive Server esistono due collegamenti distinti:

```text
Browser <-> SantaClaus.Web, circuito Blazor
SantaClaus.Web -> SantaClaus.WebApi, HTTP e client SignalR
```

Il circuito Blazor non sostituisce la connessione agli aggiornamenti del
backend. WebApi espone l'hub; Web non riceve credenziali SQL o dei broker.
Non e' richiesta implicitamente l'introduzione di Azure SignalR Service.

Pubblicare aggiornamenti solo dopo il commit. Ogni aggiornamento porta
identificatori e versione/progresso, non la letterina completa. Gestire la
finestra tra caricamento snapshot e attivazione degli aggiornamenti senza
perdere cambiamenti; al reconnect o a un gap, rileggere lo snapshot.
Notifiche duplicate o fuori ordine non fanno regredire la vista.
SignalR non e' un registro durevole e la UI segnala disconnessione o dati
non aggiornati senza simulare un successo.

Accesso alle API, alle decisioni e ai gruppi dell'hub richiede un modello
di autorizzazione esplicito da definire; non usare un broadcast indiscriminato
o la sola conoscenza di `LetterId` come autorizzazione.

## Aspire, persistenza e osservabilita

Estendere l'AppHost file-based della baseline Children, senza sostituirlo
o crearne uno parallelo. Registrare Web e WebApi, discovery, readiness,
SQL Server, applicazione delle migrazioni, Event Hubs, storage dei checkpoint,
Service Bus e configurazione Foundry. Verificare nel piano quali dipendenze
locali sono supportate dalle integrazioni Aspire selezionate; non presumere
che tutti i servizi cloud abbiano un emulatore equivalente.

Non attendere una decisione umana o una chiamata AI durante la transazione
di ricezione. La stessa connessione `SqlServer` della baseline non autorizza
accessi alle tabelle Children: SantaClaus mappa e scrive solo dati propri,
con nomi non collidenti in `dbo`, senza foreign key tra moduli. Le migrazioni
restano centralizzate, ma i DbContext rimangono distinti.

La readiness deve riflettere la possibilita di acquisire lavoro durevolmente;
un listener fermo o una configurazione invalida non devono apparire sani.
Un guasto Foundry mantiene il lavoro pendente e rende visibile il degrado,
senza perdere la letterina. Configurazioni e segreti vengono forniti
dall'ambiente, non dal repository.

Propagare W3C trace context attraverso Event Hubs, Service Bus, HTTP e
valutazione. Correlare con `LetterId`, `WishId` quando disponibile,
identificatori evento e valutazione. Evidenziare ritardo di acquisizione,
backlog di valutazione, checkpoint, tentativi, outbox, escalation e avanzamento.
Non registrare testi completi, email, prompt contenenti letterine, token
o stringhe di connessione nella telemetria.

Il risultato educativo atteso e' seguire una letterina fino alla consegna
e diagnosticare un guasto intenzionale attraverso log, metriche e trace
Aspire, senza ispezionare il sorgente. Non sono stati concordati SLA o
target numerici di throughput e latenza: non inventarli nel carrier.

## Questioni aperte e prerequisiti della specifica

- Allineare il contratto Children: envelope CloudEvents, `source`, schema,
  identificatori dei desideri e riferimento al bambino, preservando la
  registrazione dei desideri prevista dalle policy esistenti.
- Definire la migrazione della pubblicazione Children verso Event Hubs
  e l'eventuale recupero di invii gia' registrati, senza doppie pratiche.
  Non introdurre il bridge escluso dal maintainer.
- Scegliere modello/deployment Foundry, hosting del servizio Agent Framework,
  contratto del risultato e valutazione della confidenza affidabile.
- Definire contratti e topologia Service Bus, consumer group, avvio da
  checkpoint o replay iniziale, quarantena e parametri tecnici dei retry.
- Definire aggregazione degli stati, rapporto pacco/desideri, contratti
  degli avanzamenti e chi nel reparto Renne registra la conferma in
  coerenza con la policy Delivery Elf.
- Definire autenticazione, autorizzazione di Santa e operatori, gestione
  delle sottoscrizioni SignalR e recupero consistente dello snapshot.
- Riallineare prima dell'implementazione le memorie e la costituzione
  divergenti, senza promuovere i relativi template a nuove regole di dominio.

## Verifiche richieste alla futura implementazione

- Build e riferimenti coerenti con .NET 11 e baseline Children; nessun
  accesso diretto fra implementazioni Children e SantaClaus.
- Listener attivo all'avvio, arresto ordinato, ripartenza da checkpoint e
  ricezione di un vero CloudEvent pubblicato da Children, senza endpoint
  HTTP di ingresso sostitutivo.
- Crash tra commit e checkpoint, duplicati e piu' repliche non duplicano
  lettere, lavoro accettato o avvio degli Elfi; un evento problematico non
  viene perso avanzando il checkpoint di un evento successivo.
- Quarantena durevole per input non supportati e recupero dopo errori
  transitori di SQL; nessuna riuscita simulata.
- Test deterministici dell'adapter AI: confidenza sotto/alla soglia con
  gli altri requisiti, confidenza assente, output invalido, timeout e
  risultato tardivo. Nessuna valutazione avvia autonomamente gli Elfi.
- Decisioni distinte per desiderio; solo approvazioni esplicite pubblicano
  l'autorizzazione, con outbox atomica e consumer downstream idempotenti.
- Persistenza e concorrenza su SQL Server 2025 reale, non EF Core InMemory;
  migrazioni centralizzate e originali/storia preservati.
- UI aggiornata dopo commit, reconnect e race snapshot/sottoscrizione
  coperti; duplicati non fanno regredire lo stato e utenti non autorizzati
  non ricevono aggiornamenti o poteri decisionali.
- Percorso osservabile Event Hubs -> ricezione SQL -> Foundry -> decisione
  Santa -> Service Bus -> Elfi -> Renne -> conferma, inclusa diagnosi
  del guasto intenzionale e assenza di contenuti completi nella telemetria.

XmasDev Domain Context: LOADED - fonti e chiarimenti del maintainer
verificati; baseline Children mantenuta, discrepanze e prerequisiti
espliciti. Nessun codice applicativo modificato.
