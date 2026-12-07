# Feature Specification: Analisi delle letterine e invio degli eventi

**Feature Branch**: `feature/refactor-children-process` (branch esistente)

**Created**: 2026-12-07

**Status**: Draft

**Input**: "ai fini della demo potrebbe non avere senso salvare la letterina. Il flusso potrebbe essere semplicemente RegisterLetter -> LetterRegistered -> handler che tramite Microsoft Agent Framework analizza la letterina e crea un integration event che viene inviato su Azure service bus e recepito dal Bounded context di santa claus. Il salvataggio del domain event LetterRegistered avviene direttamente nell'eventstore esposto tramite Muflone.Persistence.Sql che dovrebbe garantire anche l'invio dell'evento su azure eventhub"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Registrare una letterina per la demo (Priority: P1)

Come partecipante alla dimostrazione, voglio inviare nome, email e testo
libero e ricevere una conferma affidabile, senza dover compilare un elenco
separato di desideri.

**Why this priority**: La registrazione del fatto è il punto di partenza
dell'intero percorso.

**Independent Test**: Inviare dati sintetici validi, verificare la conferma
e ritrovare il fatto registrato dopo un riavvio, senza una copia separata
della letterina.

**Acceptance Scenarios**:

1. **Given** dati validi, **When** il partecipante invia la letterina,
   **Then** riceve una conferma con un riferimento stabile solo dopo la
   registrazione durevole del fatto, contenente i dati necessari all'analisi.
2. **Given** nome o testo vuoti oppure email non valida, **When** invia la
   letterina, **Then** riceve un'indicazione di correzione e nessun fatto
   viene registrato.
3. **Given** una risposta persa, **When** la stessa richiesta è ripetuta,
   **Then** può essere registrato un nuovo fatto; la conferma non promette
   la deduplicazione dei retry.
4. **Given** più invii contemporanei con la stessa identità di richiesta,
   **When** sono accettati, **Then** ciascuno riceve il proprio riferimento
   di registrazione, senza garanzia di un solo fatto logico.
5. **Given** un errore che impedisce la registrazione durevole, **When**
   viene tentato l'invio, **Then** non viene mostrata una falsa conferma.

### User Story 2 - Analizzare e consegnare a SantaClaus (Priority: P1)

Come responsabile della dimostrazione, voglio che il fatto registrato
avvii l'analisi del testo e renda disponibili a SantaClaus i desideri
riconosciuti, così che possa leggere la letterina nel proprio contesto.

**Why this priority**: L'analisi e la ricezione completano il percorso
richiesto tra i due contesti.

**Independent Test**: Registrare una letterina sintetica con desideri
riconoscibili e verificare che SantaClaus riceva una sola letterina logica
con contenuto originale e desideri corrispondenti.

**Acceptance Scenarios**:

1. **Given** un fatto registrato con desideri espliciti, **When** l'analisi
   termina correttamente, **Then** viene predisposto un evento di
   integrazione distinto dal fatto interno, con dati originali e desideri
   riconosciuti, e SantaClaus lo riceve nel proprio contesto.
2. **Given** un testo senza desideri espliciti, **When** l'analisi termina,
   **Then** lo scarto è tracciabile e non viene prodotto un evento di
   integrazione; non vengono inventati desideri.
3. **Given** un'analisi non disponibile o un risultato non valido, **When**
   il fatto viene elaborato, **Then** l'errore è visibile, il fatto resta
   conservato e non viene presentato un risultato valido inventato.
4. **Given** una riconsegna del fatto o dell'evento di integrazione,
   **When** viene elaborata nuovamente, **Then** non si creano una seconda
   letterina ricevuta; un eventuale conflitto viene segnalato.

### User Story 3 - Osservare e riprendere il percorso (Priority: P2)

Come presentatore, voglio distinguere la registrazione, la diffusione del
fatto interno, l'analisi e la consegna a SantaClaus, per riconoscere le
interruzioni e comprendere quali passaggi della demo sono riusciti.

**Why this priority**: La diagnosi evita di interpretare una conferma di
registrazione come prova della consegna o dell'analisi.

**Independent Test**: Interrompere separatamente diffusione, analisi e
consegna e verificare fatto registrato, errore e correlazione disponibili.

**Acceptance Scenarios**:

1. **Given** un fatto registrato, **When** il canale di diffusione del
   fatto è disponibile, **Then** il fatto viene reso disponibile a tale
   canale con la stessa identità della registrazione.
2. **Given** un'interruzione di analisi o invio dopo la registrazione,
   **When** la fase interessata torna disponibile, **Then** il fatto resta
   conservato, ma la ripresa automatica non è garantita.
3. **Given** un errore in una fase del percorso, **When** il presentatore
   consulta la diagnostica, **Then** identifica fase e riferimento
   correlato senza esporre testo integrale, email o credenziali.
4. **Given** un contenuto non trasportabile dopo la conferma, **When**
   la consegna viene tentata, **Then** l'errore è visibile, il contenuto
   non viene troncato e il fatto resta recuperabile.
5. **Given** un ambiente dedicato inizialmente vuoto, **When** viene
   avviata la demo, **Then** il percorso non richiede la conversione o
   la ripresa di invii precedenti.
6. **Given** la diffusione del fatto è stata disabilitata, **When** viene
   riattivata, **Then** i fatti registrati durante la disabilitazione restano
   conservati ma non sono pubblicati retroattivamente sul
   canale dei fatti; l'interruzione è segnalata al presentatore.

### Edge Cases

- Retry concorrenti o risposta persa: possono creare fatti distinti; la
  chiave della richiesta non garantisce deduplicazione o conflitto.
- Il processo si interrompe dopo la registrazione ma prima dell'analisi
  o della consegna: il fatto rimane conservato, senza ripresa garantita.
- Se la diffusione del fatto viene disabilitata o il database ripristinato,
  i fatti scritti durante l'intervallo non vengono acquisiti dal canale
  dei fatti; rimangono comunque conservati.
- Analisi senza desideri, errore tecnico e risultato non valido sono esiti
  distinti; nessuno produce desideri inventati.
- Interruzione della consegna: nessun recupero automatico garantito;
  un'eventuale riconsegna non duplica la letterina ricevuta.
- Contenuto oltre i limiti accettati o non trasportabile: errore esplicito,
  nessun troncamento silenzioso e conservazione del fatto già confermato.
- I dati storici sono fuori dall'ambito della demo: usare un ambiente
  dedicato vuoto, senza cancellare database o risorse esistenti.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Children MUST consentire l'invio senza account di nome,
  email e testo libero, senza richiedere desideri strutturati.
- **FR-002**: Il sistema MUST rifiutare nome o testo vuoti ed email non
  valida, indicando i campi da correggere, senza registrare l'invio.
- **FR-003**: Children MUST registrare durevolmente il fatto di
  registrazione con identità, riferimenti e contenuto necessari alla
  successiva analisi, senza richiedere una copia autonoma della letterina.
- **FR-004**: La conferma MUST essere emessa soltanto dopo la registrazione
  durevole e MUST attestare tale registrazione, non l'analisi, la ricezione
  da parte di SantaClaus o la produzione dei regali.
- **FR-005**: La chiave della richiesta MUST permettere la correlazione
  dell'invio; retry con la stessa chiave, anche concorrenti o con dati
  diversi, MAY creare fatti distinti. Non sono richiesti deduplicazione
  dei retry o conflitto per il riutilizzo della chiave.
- **FR-006**: Il fatto registrato mentre la diffusione è abilitata MUST
  rendersi disponibile sul canale dei fatti interni; l'analisi best effort
  e la consegna dell'evento di integrazione MUST essere esiti distinti.
- **FR-007**: Un elaboratore del fatto MUST analizzare il testo originale,
  identificare i desideri espliciti e le eventuali quantità espresse, senza
  alterare il testo originale o inventare desideri.
- **FR-008**: Per un'analisi valida con desideri espliciti, Children MUST
  produrre un evento di integrazione distinto dal fatto interno, con
  identità e correlazione stabili, dati originali e desideri riconosciuti,
  e renderlo disponibile a SantaClaus per la ricezione.
- **FR-009**: SantaClaus MUST poter ricevere l'evento di integrazione e
  mantenere una sola letterina ricevuta per invio logico anche in presenza
  di riconsegne; i due contesti MUST comunicare esclusivamente tramite
  eventi di integrazione.
- **FR-010**: Se non sono individuati desideri espliciti, il sistema MUST
  registrare uno scarto tracciabile e MUST NOT produrre l'evento di
  integrazione. Un errore tecnico o un risultato non valido MUST NOT essere
  assimilato allo scarto o a un risultato valido.
- **FR-011**: Analisi e invio dell'evento di integrazione MUST essere
  best effort, senza lavori di analisi o outbox persistiti. Un'interruzione
  MAY impedirne il completamento anche dopo la registrazione; il fatto
  confermato MUST restare conservato e l'errore rilevato MUST essere
  visibile. Non è richiesta la ripresa automatica di queste fasi.
- **FR-012**: La diagnostica MUST distinguere registrazione, diffusione
  del fatto, analisi e consegna, correlare gli esiti e non esporre testo
  integrale, email o credenziali.
- **FR-013**: Contenuti non accettabili o non trasportabili MUST produrre
  un errore esplicito senza troncamento silenzioso; un fatto già confermato
  MUST restare recuperabile.
- **FR-014**: La demo MUST partire da un ambiente dedicato vuoto; migrazione
  di dati e ripresa di lavori precedenti sono fuori ambito. Non sono
  autorizzate cancellazioni di database o risorse esistenti.
- **FR-015**: Il fatto interno MUST rimanere distinto dal contratto di
  integrazione e MUST NOT essere ricevuto direttamente da SantaClaus.
- **FR-016**: Se la diffusione viene disabilitata o il database ripristinato,
  i fatti registrati nell'intervallo MUST restare conservati,
  e l'interruzione MUST essere segnalata. La loro diffusione retroattiva sul
  canale dei fatti interni non è richiesta.

### Key Entities *(include if feature involves data)*

- **Richiesta di invio**: chiave di correlazione e dati inviati; la chiave
  può essere riutilizzata e non distingue necessariamente un retry.
- **Fatto di registrazione**: evidenza durevole e immutabile con identità,
  correlazione e contenuto necessario all'analisi.
- **Desiderio riconosciuto**: desiderio esplicito estratto dal testo, con
  eventuale quantità espressa.
- **Evento di integrazione**: comunicazione distinta dal fatto interno,
  con dati e desideri necessari al destinatario.
- **Letterina ricevuta**: rappresentazione posseduta da SantaClaus,
  identificabile senza consultare lo stato di Children.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Nel 100% degli invii validi confermati del campione, il fatto
  e i dati necessari all'analisi sono recuperabili dopo il riavvio senza
  una copia separata della letterina.
- **SC-002**: Nel campione di retry, inclusi otto tentativi concorrenti,
  ogni conferma ottenuta identifica un fatto registrato; sono ammessi
  fatti distinti anche quando la chiave è ripetuta.
- **SC-003**: Nel 100% delle letterine del campione con desideri espliciti,
  SantaClaus riceve una sola letterina logica con contenuto e desideri
  corrispondenti all'originale.
- **SC-004**: Nel 100% dei casi del campione senza desideri espliciti,
  è rilevabile lo scarto e non viene ricevuto un evento di integrazione.
- **SC-005**: Nel 100% delle interruzioni simulate dopo la registrazione,
  il fatto confermato resta conservato e gli errori rilevati sono visibili;
  non è garantita la ripresa automatica dell'analisi o della consegna.
  Una prova CES disabilitato segnala l'interruzione senza promettere
  diffusione retroattiva.
- **SC-006**: In tutti i guasti controllati del campione, il presentatore
  individua la fase interrotta senza consultare testo integrale o email.
- **SC-007**: In un ambiente dedicato vuoto, il 100% degli invii validi
  del campione può essere registrato senza conversione di dati precedenti.

## Assumptions

- La demo utilizza esclusivamente dati sintetici, non dati di bambini reali;
  l'email non viene verificata né usata per inviare messaggi in questa feature.
- La richiesta sostituisce la necessità di una letterina persistita
  separatamente prevista dalle specifiche precedenti: il fatto durevole
  contiene comunque i dati originali necessari. Non equivale quindi a
  eliminare la persistenza del testo o della cronologia.
- I comportamenti precedenti di validazione e scarto senza desideri restano
  validi. La demo parte da un ambiente dedicato vuoto: conversione dei dati
  precedenti e ripresa dei vecchi lavori sono fuori ambito. I database e le
  risorse esistenti non vengono cancellati. La deduplicazione dei retry non
  è più richiesta.
  Lettura e produzione dei regali restano responsabilità di SantaClaus;
  gli adattamenti necessari alla ricezione sono inclusi, non nuove funzioni
  di produzione o consegna fisica.
- La richiesta identifica `RegisterLetter` e `LetterRegistered`, Microsoft
  Agent Framework per l'analisi, `Muflone.Persistence.Sql` per l'event store,
  Azure Event Hubs per la diffusione del fatto di dominio e Azure Service Bus
  per l'evento di integrazione verso SantaClaus. Questi sono vincoli e
  ipotesi da approfondire nella pianificazione, non prove di funzionalità.
- Chiarimento del 2026-12-07: la diffusione del fatto su Event Hubs deriva
  dal salvataggio su SQL con Change Event Streaming (CES) attivo sulla
  tabella degli eventi, non da una pubblicazione diretta di
  `Muflone.Persistence.Sql`. La pianificazione deve verificare configurazione,
  compatibilità della tabella, gestione di guasti e ripresa del percorso CES,
  senza introdurre un secondo publisher applicativo per il fatto.
- Chiarimento del 2026-12-07: si accetta il limite di CES per i fatti
  registrati mentre è disabilitato o dopo ripristino prima della
  riattivazione; non è previsto un publisher di recupero verso Event Hubs.
  Il fatto resta conservato in SQL.
- Chiarimento del 2026-12-07: per la demo analisi e consegna sono best effort;
  non si persistono lavori di analisi o outbox e non è garantito il recupero
  automatico dopo un'interruzione.
- Chiarimento del 2026-12-07: anche la deduplicazione dei retry di
  registrazione è best effort; invii concorrenti con la stessa chiave possono
  registrare fatti distinti.
- Chiarimento del 2026-12-07: non occorrono attività o verifiche di
  transizione dei dati allo store Muflone; la demo parte da zero.
- La richiesta cambia il precedente canale di integrazione verso SantaClaus.
  La deroga costituzionale DB-003b autorizza il contesto e il bootstrap
  Muflone dedicati a Children.
- La conferma non attende analisi o consegna. Aggiornamenti e cancellazioni
  delle letterine, allegati e invio di email sono fuori ambito.
