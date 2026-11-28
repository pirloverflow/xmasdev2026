# Feature Specification: Refactor dell'invio delle letterine

**Feature Branch**: `feature/refactor-children-process` (branch esistente)

**Created**: 2026-11-28

**Status**: Ready for planning

**Input**: "I bambini devono poter inserire una lettera specificando un nome, una mail e un testo libero. Al salvataggio l'aggregato Letter deve registrare un domain event che viene salvato su SQL Server utilizzato come event store. Per questo domain event ci deve essere un handler che usando Microsoft Agent Framework analizza il contenuto e salva sempre su SQL Server un integration event `src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV2.cs` che tramite change event stream viene poi gestito tramite Azure Event Hub. Rimane fuori scope in quanto già implementata la gestione di questo evento nel bounded context di Santa Claus."

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Inviare una letterina (Priority: P1)

Come partecipante alla dimostrazione, voglio inserire nome fittizio, email
sintetica e testo libero, per registrare la mia letterina senza dover
compilare separatamente i desideri.

**Why this priority**: La registrazione affidabile è il punto di partenza di
ogni fase successiva.

**Independent Test**: Inviare dati sintetici validi, verificare conferma e
contenuto registrato dopo un riavvio, poi ripetere la stessa richiesta.

**Acceptance Scenarios**:

1. **Given** un visitatore senza account e dati validi, **When** invia nome,
   email e testo libero, **Then** riceve una conferma con un identificatore
   stabile solo dopo la registrazione durevole della letterina e del fatto
   di dominio associato.
2. **Given** un campo obbligatorio vuoto o un'email non valida, **When**
   invia la letterina, **Then** riceve un'indicazione di correzione e non
   viene registrata alcuna letterina.
3. **Given** un invio registrato e una risposta persa, **When** ripete la
   stessa richiesta con gli stessi dati, anche contemporaneamente, **Then**
   ottiene la stessa conferma senza una seconda letterina o fatto logico.
4. **Given** la stessa richiesta con dati diversi, **When** viene ripetuta,
   **Then** il sistema segnala un conflitto senza alterare la registrazione.
   Un nuovo invio volontario, anche con testo identico, crea una nuova letterina.
5. **Given** un errore prima della registrazione durevole, **When** si tenta
   l'invio, **Then** non viene presentata una falsa conferma.

### User Story 2 - Interpretare la letterina e predisporre l'evento (Priority: P1)

Come responsabile del percorso, voglio che il testo registrato sia analizzato
per ricavare i desideri e predisporre l'evento di integrazione richiesto, così
che il destinatario esistente riceva informazioni coerenti con la letterina.

**Why this priority**: L'analisi sostituisce la compilazione separata dei
desideri e completa la responsabilità di Children.

**Independent Test**: Partire da un fatto di dominio registrato, analizzare
una letterina con desideri riconoscibili e verificare l'evento con un
destinatario di prova compatibile, senza modificare SantaClaus.

**Acceptance Scenarios**:

1. **Given** una letterina confermata con desideri riconoscibili, **When**
   il relativo fatto di dominio viene elaborato, **Then** viene registrato
   un evento di integrazione compatibile con il contratto V2 e il destinatario
   esistente, contenente i dati originali e i desideri riconosciuti.
2. **Given** una letterina registrata, **When** l'analisi fallisce o produce
   dati incompatibili, **Then** non viene prodotto un evento valido apparente;
   la letterina rimane registrata, l'errore è visibile e l'elaborazione può
   essere ripresa senza un nuovo invio.
3. **Given** una ripetizione dell'elaborazione dello stesso fatto, **When**
   l'evento di integrazione è già stato registrato, **Then** non viene creato
   un secondo evento logico e l'identità di quello registrato resta stabile.
4. **Given** un testo senza desideri espliciti, **When** l'analisi termina,
   **Then** la letterina viene scartata dal percorso successivo, l'esito è
   tracciabile e non viene prodotto alcun evento di integrazione.

### User Story 3 - Rendere disponibile l'evento e seguire il percorso (Priority: P2)

Come presentatore, voglio verificare che l'evento preparato sia disponibile
per il percorso successivo e individuare eventuali interruzioni, senza
esporre il testo della letterina nella diagnostica.

**Why this priority**: La propagazione affidabile e la tracciabilità rendono
utilizzabile e dimostrabile il percorso tra i due contesti.

**Independent Test**: Osservare l'evento presso un destinatario di prova,
interrompere temporaneamente la propagazione e verificare recupero e diagnosi.

**Acceptance Scenarios**:

1. **Given** un evento di integrazione registrato, **When** la propagazione
   è disponibile, **Then** un destinatario di prova riceve il contratto V2
   e può correlare evento, richiesta e letterina.
2. **Given** una temporanea interruzione della propagazione, **When** la
   disponibilità viene ripristinata, **Then** l'evento registrato resta
   recuperabile senza richiedere un nuovo invio.
3. **Given** un'interruzione in registrazione, analisi o propagazione,
   **When** il presentatore consulta la diagnostica, **Then** distingue il
   passaggio e l'esito senza visualizzare il testo completo o le credenziali.

### Edge Cases

- Nome o testo vuoti, email mancante o sintatticamente non valida: rifiuto
  esplicito, senza registrazione.
- Perdita della risposta o retry concorrenti: una sola letterina per richiesta;
  una nuova richiesta volontaria rimane distinta.
- Analisi indisponibile, risultato non valido o interruzione dopo la conferma:
  registrazione preservata, errore visibile e ripresa possibile.
- Testo senza desideri espliciti: letterina scartata dal percorso successivo,
  senza evento di integrazione e senza inventare desideri.
- Rielaborazione concorrente o ripresa dopo interruzione: al massimo un
  evento di integrazione logico per la letterina.
- Riconsegna durante la propagazione: identità dell'evento invariata.
- Contenuto troppo grande per la propagazione: nessun troncamento silenzioso;
  l'errore è visibile e la letterina già confermata non viene persa.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Children MUST offrire un'esperienza pubblica senza account per
  inviare nome, email e testo libero, senza richiedere desideri strutturati.
- **FR-002**: Il sistema MUST richiedere nome e testo non vuoti e un'email
  sintatticamente valida; MUST indicare i campi non conformi senza confermare
  o registrare l'invio.
- **FR-003**: Children MUST conservare durevolmente la letterina originale
  e un fatto di dominio immutabile che ne registra l'invio; MUST confermare
  solo quando entrambi sono durevoli, con un riferimento stabile.
- **FR-004**: La conferma MUST attestare esclusivamente la registrazione,
  non il completamento dell'analisi, la ricezione da parte di SantaClaus,
  l'approvazione o la produzione di regali.
- **FR-005**: Il sistema MUST distinguere una richiesta ripetuta da un nuovo
  invio volontario: retry identici, anche concorrenti, restituiscono la stessa
  conferma; dati diversi per la stessa richiesta producono un conflitto.
- **FR-006**: Un elaboratore del fatto di dominio MUST analizzare il testo
  originale per identificare i desideri e le eventuali quantità espresse,
  senza modificare il testo originale o inventare desideri non presenti.
- **FR-007**: A seguito di un'analisi valida, Children MUST registrare
  durevolmente un evento di integrazione conforme al contratto V2 richiesto
  e accettabile dal destinatario esistente: identità e correlazione,
  dati originali, stagione e riferimento del bambino, desideri identificati
  e ordinati, con quantità originale quando presente.
- **FR-008**: Ogni letterina registrata MUST produrre al massimo un evento
  di integrazione logico; retry o concorrenza MUST NOT cambiarne l'identità
  né creare duplicati logici.
- **FR-009**: Analisi non disponibile, risultato non valido o errore di
  registrazione dell'evento MUST lasciare la letterina confermata intatta,
  rendere osservabile il problema e consentire la ripresa senza nuovo invio.
  MUST NOT essere pubblicato un risultato inventato o incompatibile.
- **FR-010**: Gli eventi di integrazione registrati MUST essere resi
  disponibili tramite il percorso di propagazione richiesto; interruzioni
  temporanee MUST consentire la ripresa e la riconsegna MUST mantenere
  invariata l'identità dell'evento.
- **FR-011**: Children e SantaClaus MUST collaborare esclusivamente tramite
  eventi; gestione, lettura, stato e produzione nel contesto SantaClaus
  sono fuori ambito e non devono essere modificati.
- **FR-012**: Il presentatore MUST poter correlare registrazione, analisi,
  disponibilità dell'evento ed errori senza esporre testo completo,
  indirizzo email o credenziali nella diagnostica.
- **FR-013**: Un testo che supera i limiti di propagazione MUST NOT essere
  troncato silenziosamente; l'esito MUST essere esplicito e ogni letterina
  già confermata MUST restare recuperabile.
- **FR-014**: Se l'analisi non rileva desideri espliciti, Children MUST
  scartare la letterina dal percorso successivo, registrare l'esito e non
  produrre l'evento di integrazione. Lo scarto MUST NOT cancellare o
  modificare la cronologia immutabile del fatto già registrato.

### Key Entities *(include if feature involves data)*

- **Letterina**: identità stabile, nome fittizio, email sintetica e testo
  originale, appartenenti a Children.
- **Richiesta di invio**: identità della singola operazione volontaria e dati
  associati, usati per distinguere retry e nuovi invii.
- **Fatto di dominio**: registrazione immutabile dell'invio, collegata alla
  letterina e utilizzabile per avviarne l'analisi.
- **Desiderio riconosciuto**: riferimento stabile, ordine, testo originale
  e quantità originale opzionale ricavati dalla letterina.
- **Evento di integrazione V2**: fatto indipendente che trasporta identità,
  correlazione, dati originali e desideri verso il contesto destinatario.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Nel 100% degli invii validi del campione, la conferma identifica
  una letterina e un fatto registrati e verificabili dopo il riavvio.
- **SC-002**: Nel 100% dei casi di retry identico, anche concorrente, si
  ottiene una sola letterina e lo stesso riferimento; i nuovi invii volontari
  ricevono riferimenti distinti.
- **SC-003**: Nel 100% dei casi del campione con desideri riconoscibili,
  l'evento ricevuto dal destinatario di prova conserva il testo originale,
  contiene i desideri presenti e viene accettato secondo il contratto esistente.
- **SC-004**: Nel 100% delle interruzioni temporanee simulate di analisi
  o propagazione, una letterina confermata rimane recuperabile e il percorso
  può riprendere senza nuovo invio o duplicati logici.
- **SC-005**: In tutti i casi di errore controllato, il presentatore individua
  il passaggio interrotto senza consultare il testo completo della letterina.
- **SC-006**: Un partecipante completa un invio valido senza account e senza
  inserire manualmente un elenco strutturato di desideri.
- **SC-007**: Nel 100% dei casi del campione senza desideri espliciti,
  la letterina viene scartata e non viene prodotto un evento di integrazione;
  la cronologia della registrazione resta verificabile.

## Assumptions

- Il progetto è una dimostrazione educativa con dati sintetici; non si
  raccolgono dati di bambini reali. L'email non viene verificata né utilizzata
  per inviare messaggi nell'ambito di questa feature.
- La specifica precedente `specs\002-children-letter-submission\spec.md`
  fornisce i comportamenti di invio, conferma e idempotenza conservati,
  ma la sua esclusione dell'analisi automatica è sostituita da questa richiesta.
- I vincoli tecnologici esplicitamente richiesti nell'Input e la costituzione
  `.specify\memory\constitution.md` vincolano la fase di pianificazione.
  Il contratto V2 e il comportamento del destinatario esistente sono
  dipendenze; la gestione nel contesto SantaClaus è esclusa.
- L'analisi avviene dopo la registrazione: una conferma non dipende dalla
  disponibilità immediata dell'analisi o dalla consegna al destinatario.
- Chiarimento del 2026-11-28: le letterine senza desideri espliciti sono
  scartate dopo l'analisi e non producono eventi di integrazione. Lo scarto
  non implica la cancellazione della cronologia già registrata.
- Non sono incluse modifiche o cancellazioni delle letterine, allegati,
  decisioni sui regali, produzione o consegna fisica.
- Chiarimento di pianificazione del 2026-11-28: è incluso un adapter di
  trasporto separato per rendere il messaggio compatibile con il destinatario
  attuale; non sono incluse modifiche al bounded context SantaClaus.
- Chiarimento di pianificazione del 2026-11-28: la route pubblica esistente
  viene conservata; la precedente route che richiede desideri strutturati
  viene dismessa con errore esplicito, senza modificare il contratto
  dell'evento di integrazione V2.
