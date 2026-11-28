# Research: Refactor dell'invio delle letterine

**Date**: 2026-11-28
**Scope**: decisioni per fase 1; nessuna implementazione o risorsa cloud avviata.

## RD-001 - Baseline reale e differenze rispetto al piano precedente

**Decision**: partire dal codice attuale, non assumere implementato il piano 002.
Il codice ha due Letter: aggregato Muflone in `Domain.Letters.Letter`
e modello plain `Domain.Letter` con desideri obbligatori. Entrambi i percorsi
POST creano già un integration event; nessuno salva un domain event in SQL.
`InfrastructureHelper` avvia anche `ChildrenEventHubsDispatcher` e replay.
CES invece è già configurato dalle migrazioni sulla tabella pubblica.

**Rationale**: il refactor deve eliminare il doppio percorso di pubblicazione,
non aggiungere un handler lasciando attivo il producer precedente.
Non esiste un progetto EventStore nel checkout: usare il contesto Children
esistente evita una nuova infrastruttura condivisa.

**Alternatives considered**: copiare letteralmente il vecchio piano ignora
dispatcher e incompatibilità attuali; nuovo EventStore general-purpose amplia lo scope.

**Evidence**: `src\Children\Pirloverflow.SaaS.Children.Domain\Letter.cs`,
`Domain\Letters\Letter.cs`, Application `SubmitLetterHandler.cs` e
`SubmitLetterV2Handler.cs`, Infrastructure `InfrastructureHelper.cs`,
`ChildrenDbContext.cs`.

## RD-002 - Event store module-local e registrazione atomica

**Decision**: estendere `ChildrenDbContext` con `ChildrenDomainEvents` append-only
e `ChildrenLetterAnalysisJobs` mutable. Il repository committa evento, letterina,
richiesta e job insieme; la proiezione non sostituisce il fatto come fonte
per reidratazione. Un evento `LetterRegistered` versionato comprende tutte le
informazioni necessarie, incluso RequestId, ChildReference e SeasonYear.

**Rationale**: nessun gap tra conferma e lavoro recuperabile; dominio puro;
nessun dual write tra contesti o chiamata al modello dentro la transazione.
Il repository espone i dati all'Application, non un `DbContext`.

**Alternatives considered**: in-memory dispatch non durevole; nuovo contesto
event store crea un problema di atomicità non necessario; snapshot senza
evento non soddisfa l'event store.

**Source**: costituzione DB-003/DB-004/DB-005/DB-007 e test Muflone esistenti
`tests\Children\Pirloverflow.SaaS.Children.UnitTests\Domain\LetterTests.cs`.

## RD-003 - Un handler di dominio con scheduler SQL, non un consumer broker

**Decision**: handler `AnalyzeLetterHandler` in Application; scheduler
`BackgroundService` nella WebApi che acquisisce lavori dal SQL module-local.
Solo dopo commit il lavoro è visibile. Questo polling riguarda il processo
di analisi, non sostituisce CES né pubblica dal transaction log.
Un'istanza iniziale elabora un lavoro alla volta, lease/fencing proteggono
riavvii e più istanze.

**Rationale**: pochi host e nessun Service Bus aggiuntivo per dispatch interno.
Il callback sul fatto appena creato non basta a garantire la ripresa.

**Alternatives considered**: AI nel POST blocca la conferma; worker analisi
separato non necessario per la demo; nuovo broker interno amplia lo scope.

## RD-004 - Agent Framework e provider

**Decision**: riusare le versioni centralizzate
`Microsoft.Agents.AI.OpenAI` 1.28.0, `Azure.AI.OpenAI` 2.1.0 e
`Azure.Identity` 1.21.0. Adapter Infrastructure sopra un Azure OpenAI
Chat Completions client; endpoint/deployment esterni con structured outputs.
Nessun tool, memory store, browsing o workflow autonomo dell'agente.
Inviare solo il testo sintetico, non nome/email o credenziali.

**Rationale**: la richiesta è estrazione delimitata, non approvazione dei
regali; mantiene verificabilità tramite fake `ILetterWishAnalyzer`.
La scelta del deployment è configurazione, non una nuova decisione di business.

**Alternatives considered**: parser manuale non soddisfa Agent Framework;
nuovo provider/nuove versioni non richiesti; database per memoria AI viola
il perimetro di persistenza.

**Sources**:
- https://learn.microsoft.com/agent-framework/integrations/by-component/model-providers/azure-openai
- https://learn.microsoft.com/agent-framework/agents/structured-outputs
- https://www.nuget.org/packages/Microsoft.Agents.AI.OpenAI/1.28.0

I documenti correnti descrivono `RunAsync<T>` e
`AgentRunOptions.ResponseFormat` con `ChatResponseFormat.ForJsonSchema<T>()`.
Sono indicazioni di API, non firme assunte per il pacchetto fissato:
la prima attività implementativa dell'adapter deve compilare il piccolo
percorso tipizzato contro quella versione, senza installare un'altra baseline.
La compatibilità effettiva net11/provider va provata con build e smoke opt-in.

## RD-005 - Structured output ed evidenza verbatim

**Decision**: wrapper JSON `wishes` con `originalText` e
`originalQuantityText` required-but-nullable; tutte le proprietà richieste,
`additionalProperties: false`. Schema in `contracts\wish-analysis.schema.json`.
L'applicazione valida ogni testo come sottostringa esatta del testo originale,
attribuisce occorrenze in ordine e richiede la quantità verbatim nella stessa
evidenza. Identificatori e ordinali sono applicativi, mai decisi dal modello.

**Rationale**: structured output garantisce forma, non verità semantica.
Non tradurre, completare o inventare desideri. Input trattato come dati,
non come istruzioni; l'agente non dispone di tool con effetti.
Un array vuoto è lo scarto solo dopo risposta completata e validata;
refusal, truncation, timeout e JSON invalido sono errori, non array vuoti.

**Alternatives considered**: testo libero difficile da validare;
ID/ordine generati dall'agente non affidabili; fallback inventato rompe FR-006.

**Sources**:
- https://learn.microsoft.com/azure/foundry/openai/how-to/structured-outputs
- https://learn.microsoft.com/agent-framework/agents/structured-outputs

## RD-006 - Retry, fencing e unica decisione

**Decision**: configurazione iniziale timeout 60 s, lease 120 s, otto tentativi
per ciclo, backoff 5-60 s con jitter; rispettare retry-after e impedire
retry sovrapposti SDK/scheduler. Il timeout deve restare inferiore al lease.
Persistire token di lease, rowversion, tentativi e NextAttemptAtUtc.
Al commit verificare ancora proprietà/validità del lease: un worker vecchio
non può committare dopo un reclaim.

Esaurimento retry o output invalido -> `Blocked`, motivo sicuro visibile.
Il processo rileva una nuova `Children:Analysis:Revision` approvata
dall'operatore e riapre solo lavori Blocked con revisione diversa.
`Completed` e `Discarded` non vengono rianalizzati da restart o revisione.
Revision è una configurazione operativa, non un endpoint pubblico di retry.

**Rationale**: nessuna perdita e nessun loop infinito silenzioso.
Una nuova revisione rende la ripresa deliberata e tracciabile;
no-wishes non è un guasto tecnico.

**Alternatives considered**: infinite immediate retries consumano quota;
tenere la transazione aperta durante AI blocca SQL; aggiornare il solo
lease senza fencing permette doppie conclusioni.

**Source**: https://learn.microsoft.com/azure/foundry/openai/how-to/quota

## RD-007 - Contratto V2 invariato

**Decision**: usare il record esistente senza nuovi campi:
EventId, OccurredAtUtc, Data e trace opzionali; Data contiene LetterId,
RequestId, ChildReference, SeasonYear, ChildName, ChildEmail, OriginalText,
Wishes. CorrelationId = LetterId; CausationId = RequestId.
Generare e persistire l'EventId previsto nel job fin dalla registrazione;
in conclusione atomica salvare desideri, evento e stato Completed.

**Rationale**: l'evento pubblico è distinto dal fatto privato e può essere
prodotto solo dopo analisi; la causation pubblica resta compatibile col contratto.
Nessun desire array vuoto viene inviato al destinatario attuale.

**Alternatives considered**: cambiare contratto o usare DomainEvent come
payload pubblico rompe il consumer; creazione del V2 nel POST precede l'analisi.

**Evidence**: `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV2.cs`,
Infrastructure `Serialization\ChildrenIntegrationEventSerializer.cs`.

## RD-008 - CES reale e persistenza pubblica

**Decision**: conservare l'eccezione Azure SQL di RD-009 del piano 002,
EF SqlServer, `dbo` e SQL esterno. CES resta configurato solo su
`ChildrenIntegrationEvents`, `PayloadJson` in `nvarchar(max)`, non SQL `json`.
Source hub reale `children-letter-submitted-v1`: il nome storico del trasporto
non cambia l'EventType V2. Non attivare il vecchio dispatcher per i nuovi eventi.

**Rationale**: CES preview non supporta SQL Server Linux, richiede endpoint
pubblico Event Hubs e non cattura retroattivamente INSERT preesistenti.
Le colonne oltre 1 MiB possono essere troncate: limite applicativo 128 KiB UTF-8,
controlli round-trip e LOB rimangono necessari.

**Alternatives considered**: emulatore non prova CES; rename dello stream
gratuito rischia storico/checkpoint; publisher diretto dalla WebApi sostituisce CES.

**Sources**:
- `specs\002-children-letter-submission\research.md`, RD-009-RD-013
- https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/overview?view=sql-server-ver17
- https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/configure?view=sql-server-ver17

## RD-009 - Adapter approvato per il gap CES/V2

**Decision**: nuovo host Children.StreamingAdapter: CES source hub ->
reassembly -> riga pubblica -> payload applicativo originale -> target
`children-letters`. Nessuna modifica a SantaClaus. Blob dedicato per
ownership/checkpoint, identità source Receiver e target Sender.

**Rationale**: il consumer attuale esegue direttamente `reader.Read(body)`;
richiede `type=children.letter-submitted.v2`, `source=urn:pirloverflow:saas:children`,
array Wishes non vuoto. Il wire CES usa `com.microsoft.SQL.CES.DML.V1`.
Il maintainer ha scelto `include_adapter` invece di ampliare SantaClaus.
Questo adapter è forwarding downstream di CES, non un secondo publisher SQL.

**Alternatives considered**: consumer SantaClaus modificato fuori scope;
considerare identici envelope CES/applicativo produce quarantena.

**Evidence**: SantaClaus Infrastructure `Messaging\ChildrenLetterReceiver.cs`,
`Messaging\ChildrenCloudEventReader.cs`; letti come evidenza, non dipendenze.

Il binding AppHost attuale usa emulatori e forza `UseLocalTransports=true`.
La scelta del target live deve essere esplicita e coerente con i parametri
supportati dal receiver esistente; non confondere compatibilità del payload
con configurazione runtime già funzionante. Il piano include il collegamento
del trasporto, non provisioning o modifiche di dominio SantaClaus.

## RD-010 - Reassembly e checkpoint sicuri

**Decision**: estrarre e adattare il reassembler test-side esistente,
oggi V1-specifico, in codice CES Infrastructure con test V2. Raggruppare
segmenti per source/logicalid, ordinare per segmentindex, completare fino a
finalsegment. Riconoscere duplicati identici e rifiutare duplicati conflittuali.
Per partizione avanzare solo il prefisso contiguo completamente inoltrato;
mai checkpoint oltre frammenti incompleti o send non confermati.

Un publish riuscito seguito da crash prima del checkpoint può generare
duplicate delivery, sempre dello stesso EventId/payload. Non promettere
exactly-once. Bounding di gruppi/byte/tempo e poison -> errore safe,
nessun checkpoint oltre il blocco; arresto/recovery senza perdita.
Alla chiusura di partizione scartare il solo buffer volatile e rileggere
dal checkpoint sicuro; non salvare payload business in Blob.

**Rationale**: solo checkpoint dopo l'ultimo messaggio ricevuto perde segmenti
interlacciati. La topologia/partizionamento dei segmenti va verificata live:
se non consente ricostruzione sotto ownership indipendenti, bloccare il
rilascio invece di presumere che ogni logicalid sia locale a una partizione.

**Alternatives considered**: auto-checkpoint prima del send perde eventi;
dedup cache volatile non è garanzia dopo crash; bridge che ricrea EventId duplica
effetti nel consumer.

**Sources**:
- `tests\Children\Pirloverflow.SaaS.Children.IntegrationTests\Messaging\LetterSubmittedProbe.cs`
- https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/message-format?view=sql-server-ver17
- https://learn.microsoft.com/azure/event-hubs/event-processor-balance-partition-load

## RD-011 - Compatibilità HTTP approvata

**Decision**: preservare POST `/api/letters`, body `childName/childEmail/text`
e receipt `requestId/letterId/submittedAt/status=submitted`.
Status significa solo registrazione. Route manuale
`/api/children/v2/letters` restituisce 410 Problem Details con indicazione
di `/api/letters`; il maintainer ha approvato la dismissione.
Nessun endpoint pubblico di stato analisi o gestione job richiesto.

**Rationale**: la Web esistente usa già il form libero e questa route;
la receipt V2 con Wishes immediati non è compatibile con AI successiva al commit.

**Alternatives considered**: rendere il POST sincrono per preservare Wishes
viola la conferma post-registrazione; due pipeline attive aggirano il domain event.

## RD-012 - Migrazioni, storico e readiness

**Decision**: migrazioni EF additive per eventi/job, nessuna re-baseline.
Non riscrivere eventi storici, non rianalizzare lettere che hanno già un
integration event e non crearne uno secondo per la stessa letterina.
Nel cutover controllare pending legacy e revisioni CES; se presenti eventi
da trasferire senza percorso verificato, interrompere prima di disattivare
il dispatcher. Backfill storico richiede una decisione separata.

`ChildrenCesReadiness` oggi usa direttamente ADO.NET: il refactor della
readiness dipendente da CES usa le facility EF per il risultato tipizzato
della procedura esistente, preservando permessi e query. Niente nuovo accesso
raw SqlCommand. Readiness verifica migrazioni, source/destinazione e configurazione,
senza rendere il POST dipendente dalla disponibilità immediata del modello.

**Rationale**: snapshot/migrazioni attuali contengono il vecchio cutover e
pipeline outbox; non ricreare CES a ogni restart e non eliminare evidenze.

**Alternatives considered**: automatico insert di storico crea doppie
registrazioni; cancellazione dell'outbox può perdere consegne.

## RD-013 - Test e configurazione isolata

**Decision**: riusare suite e fixture Children; adapter test con input CES
e fake target producer/checkpoint, live fixture con source e target reali.
Provider test opt-in; nessun invio di codice o credenziali al modello.
Azure risorse isolate, ownership esplicita, retention sufficiente, nessun
fault injection su risorse condivise.

**Rationale**: unit fake prova le decisioni, non il wire CES o il modello;
build prova compatibilità API, non estrazione corretta o delivery.

**Alternatives considered**: usare SantaClaus reale nei test di Children
introduce dipendenza tra implementazioni; dichiarare successo con emulatore
ignora il gap CES.

**Resolution**: nessun chiarimento di scope irrisolto. I controlli build/live,
credenziali esterne e cutover sicuro sono prerequisiti di implementazione/rilascio.
