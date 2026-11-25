# Feature Specification: Children - Invio delle letterine

**Feature Branch**: `main` (branch esistente; nessun hook di creazione branch configurato)

**Created**: 2026-11-10

**Status**: Ready for planning

**Input**: User description: "genera la spec partendo da @.specify\memory\domain\children-domain-carrier.md"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Compilare e inviare una letterina (Priority: P1)

Come bambino fittizio, voglio scrivere e inviare la mia letterina a Babbo
Natale, per affidare al sistema i miei desideri e sapere che l'invio e'
stato registrato.

**Why this priority**: L'invio e' la responsabilita principale di Children
e il punto di ingresso del percorso educativo della letterina.

**Independent Test**: Un partecipante usa dati sintetici per compilare una
letterina, inviarla e verificare una conferma associata alla registrazione
durevole dello stesso contenuto.

**Acceptance Scenarios**:

1. **Given** un partecipante ammesso all'esperienza e una letterina conforme
   ai dati richiesti (nome fittizio, email sintetica e testo), **When**
   conferma l'invio, **Then** Children registra
   il contenuto originale e mostra una conferma con un identificatore
   stabile della letterina.
2. **Given** una conferma di invio, **When** il sistema viene riavviato,
   **Then** la letterina registrata mantiene identificatore e contenuto
   originale.
3. **Given** una letterina registrata, **When** il partecipante legge
   la conferma, **Then** questa indica soltanto l'avvenuto invio e non
   promette approvazione, produzione o consegna dei regali.
4. **Given** un visitatore senza account, **When** apre l'esperienza
   pubblica, **Then** puo' compilare e inviare una letterina con dati
   sintetici senza registrazione o login.

---

### User Story 2 - Comprendere un invio non riuscito (Priority: P1)

Come partecipante alla dimostrazione, voglio distinguere un invio registrato
da un errore o da un esito non verificabile, per non ricevere una falsa
conferma e poter correggere i dati quando necessario.

**Why this priority**: Una conferma non attendibile compromette il valore
dell'intero percorso, anche se la pagina di compilazione funziona.

**Independent Test**: Usare separatamente dati non conformi, un'interruzione
prima della registrazione e una perdita della risposta dopo la registrazione;
verificare che ogni esito sia rappresentato senza false conferme.

**Acceptance Scenarios**:

1. **Given** nome o testo vuoti o composti soltanto da spazi, oppure
   email mancante o sintatticamente non valida,
   **When** viene richiesto l'invio, **Then** il sistema indica cosa
   correggere e non conferma una letterina come registrata.
2. **Given** l'impossibilita di registrare durevolmente la letterina,
   **When** il partecipante invia, **Then** riceve un errore esplicito,
   senza conferma di successo e senza dettagli tecnici riservati.
3. **Given** una risposta persa dopo la richiesta di invio,
   **When** il partecipante non dispone di una conferma verificabile,
   **Then** l'esperienza non presenta arbitrariamente l'invio come
   riuscito o sicuramente non registrato e permette un retry della
   stessa richiesta.
4. **Given** una letterina gia' registrata ma una conferma non ricevuta,
   **When** viene ripetuta la stessa richiesta con gli stessi dati,
   **Then** viene restituita la conferma originale con lo stesso
   identificatore, senza una seconda letterina o un nuovo evento logico.
5. **Given** retry concorrenti della stessa richiesta, **When** vengono
   elaborati, **Then** esiste una sola registrazione e tutte le conferme
   riuscite riportano il medesimo identificatore.
6. **Given** una letterina gia' inviata, **When** il partecipante avvia
   volontariamente un nuovo invio anche con contenuto identico,
   **Then** ottiene una nuova letterina con identificatore distinto.
7. **Given** una richiesta gia' registrata, **When** viene ripetuta come
   retry con dati diversi, **Then** il sistema segnala il conflitto
   senza modificare la letterina originale o crearne un'altra.
8. **Given** una letterina oltre il limite tecnico di trasporto approvato,
   **When** viene richiesto l'invio, **Then** il sistema indica di ridurne
   la dimensione, senza troncare il testo, registrare l'invio o confermarlo.

---

### User Story 3 - Rendere disponibile la letterina inviata (Priority: P2)

Come responsabile del percorso di Babbo Natale, voglio che una letterina
registrata sia resa disponibile al modulo SantaClaus con il suo contenuto
originale, senza che Children debba gestire lettura operativa o produzione.

**Why this priority**: Collega l'invio alle fasi successive mantenendo
le responsabilita distinte.

**Independent Test**: Osservare l'evento prodotto da Children con un
destinatario di prova indipendente, senza implementare SantaClaus.

**Acceptance Scenarios**:

1. **Given** una letterina registrata, **When** Children rende disponibile
   il relativo evento di integrazione, **Then** il destinatario dispone
   dell'identificatore, del contenuto originale e delle informazioni
   di correlazione necessarie a proseguire il percorso.
2. **Given** una letterina non registrata, **When** l'invio fallisce,
   **Then** Children non pubblica un evento che dichiari l'invio avvenuto.
3. **Given** una letterina registrata e un'interruzione della consegna
   dell'evento, **When** la disponibilita viene ripristinata,
   **Then** l'evento rimane recuperabile per la consegna, senza richiedere
   al partecipante un nuovo invio della letterina.
4. **Given** la riconsegna dello stesso evento, **When** il destinatario
   di prova lo riceve, **Then** puo' riconoscere che riguarda lo stesso
   evento e la stessa letterina.

---

### User Story 4 - Seguire l'invio durante la dimostrazione (Priority: P2)

Come presentatore, voglio seguire una letterina dalla compilazione alla
registrazione e alla disponibilita dell'evento, per spiegare cosa e'
successo e individuare un'interruzione senza leggere il codice.

**Why this priority**: La tracciabilita e' un obiettivo educativo confermato,
distinto da una regola di assegnazione dei regali.

**Independent Test**: Eseguire un invio e un caso di errore controllato;
ricostruire gli esiti tramite le informazioni diagnostiche e il riferimento
della letterina, senza esporre il suo testo.

**Acceptance Scenarios**:

1. **Given** un invio registrato, **When** il presentatore ne segue il
   riferimento, **Then** puo' distinguere ricezione, registrazione e
   disponibilita dell'evento come passaggi correlati.
2. **Given** un errore controllato nella registrazione o nella consegna,
   **When** il presentatore consulta le informazioni diagnostiche,
   **Then** puo' individuare il passaggio interrotto e distinguere
   l'errore tecnico da una decisione di Babbo Natale.

### Edge Cases

- Dati incompleti o non conformi: segnalazione secondo FR-010, senza
  inventare criteri di ammissibilita dei bambini o dei desideri.
- Interruzione prima della registrazione: nessuna falsa conferma e
  nessun evento che dichiari un invio avvenuto.
- Risposta persa dopo la registrazione: esito non verificabile per il
  partecipante fino al retry, che recupera la registrazione precedente.
- Retry concorrenti: una sola letterina e un solo evento logico, anche
  se vengono eseguiti piu' tentativi di consegna dello stesso evento.
- Stessa richiesta ripresentata con dati diversi: conflitto esplicito,
  senza alterare la registrazione precedente.
- Nuovo invio volontario con dati identici: letterina distinta; non
  deduplicare soltanto in base a nome, email o testo.
- Destinatario temporaneamente indisponibile: l'invio registrato non
  si perde e non dipende dalla presenza di SantaClaus.
- Riconsegna di un evento: identita' stabile, distinta da un nuovo invio
  volontario di una letterina.
- Riavvio dopo la conferma: conservazione del contenuto originale e
  delle informazioni necessarie alla consegna dell'evento.
- Richiesta di approvazione o produzione: nessuna di queste operazioni
  viene eseguita da Children.
- Dimensione oltre il limite tecnico approvato: errore esplicito prima
  della registrazione, senza troncamento del contenuto originale.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Children MUST offrire un'esperienza pubblica di compilazione,
  invio e visualizzazione dell'esito della letterina.
- **FR-002**: Children MUST possedere il caso d'uso di invio; l'esperienza
  pubblica MUST passare attraverso il punto di ingresso di invio del
  modulo, senza eseguire autonomamente una seconda procedura di registrazione.
- **FR-003**: Children MUST conservare durevolmente ogni letterina
  confermata, con identificatore stabile e contenuto originale non alterato
  dalle successive elaborazioni.
- **FR-004**: Il sistema MUST confermare l'invio soltanto dopo la registrazione
  durevole della letterina e delle informazioni necessarie a rendere
  disponibile il relativo evento; la conferma MUST includere il riferimento
  della letterina e MUST NOT dichiarare approvazione o produzione.
- **FR-005**: Il sistema MUST distinguere gli errori di compilazione,
  il fallimento noto e l'assenza di un esito verificabile; MUST mostrare
  messaggi comprensibili senza dettagli interni o credenziali.
- **FR-006**: Children MUST pubblicare un evento di integrazione per ogni
  letterina registrata, con identita' stabile dell'evento, riferimento
  della letterina, contenuto originale e informazioni di correlazione.
  MUST NOT dichiarare inviata una letterina non registrata.
- **FR-007**: Un'interruzione nella consegna dell'evento MUST NOT perdere
  una letterina gia' confermata o richiederne un nuovo invio; la consegna
  MUST poter riprendere al ripristino della disponibilita.
- **FR-008**: L'unica collaborazione tra Children e SantaClaus MUST avvenire
  tramite eventi indipendenti dalle loro implementazioni, senza accessi
  reciproci ai dati o chiamate dirette. La riconsegna dello stesso evento
  MUST essere riconoscibile dal destinatario.
- **FR-009**: Children MUST NOT leggere operativamente le lettere per conto
  di Babbo Natale, approvare desideri o avviare produzione; tali
  responsabilita rimangono in SantaClaus.
- **FR-010**: Il sistema MUST richiedere nome del bambino, email e testo
  della letterina. Nome e testo MUST contenere almeno un carattere diverso
  da spazi; l'email MUST essere presente e sintatticamente valida.
  Tutti e tre i valori MUST essere sintetici. Il sistema MUST segnalare
  i campi non conformi senza confermare l'invio.
- **FR-011**: Il sistema MUST distinguere una stessa richiesta ripetuta
  da un nuovo invio volontario. I retry con gli stessi dati, anche
  concorrenti, MUST produrre una sola letterina e un solo evento logico;
  se gia' registrata, MUST restituire la conferma e l'identificatore
  originali. Dati diversi associati alla stessa richiesta MUST generare
  un conflitto esplicito senza modifiche alla registrazione originale.
  Un nuovo invio volontario MUST creare una letterina distinta anche
  quando nome, email e testo coincidono.
- **FR-012**: L'esperienza di compilazione e invio MUST essere pubblica
  e accessibile senza login o registrazione di account, esclusivamente
  per la dimostrazione con dati sintetici.
- **FR-013**: Il presentatore MUST poter correlare ricezione, registrazione,
  consegna dell'evento ed eventuali errori, senza consultare il codice
  e senza includere il testo completo della letterina nella diagnostica.
- **FR-014**: L'esperienza MUST utilizzare esclusivamente bambini e
  letterine sintetici; il percorso dimostrativo MUST NOT richiedere dati
  personali reali.
- **FR-015**: Il sistema MUST rifiutare prima della registrazione gli invii
  che superano il limite tecnico di trasporto approvato, indicando di
  ridurne la dimensione. MUST NOT troncare il contenuto o confermare una
  letterina che non puo' essere resa disponibile alle fasi successive.

### Key Entities *(include if feature involves data)*

- **Letterina**: identificatore stabile, nome fittizio del bambino,
  email sintetica e testo originale. La registrazione appartiene a Children.
- **Richiesta di invio**: identita' della singola operazione volontaria,
  dati associati ed eventuale riferimento alla letterina registrata;
  permette di riconoscere retry senza confonderli con nuovi invii.
- **Esito di invio**: informazione presentata al partecipante che distingue
  conferma con riferimento, errore noto ed esito non verificabile.
- **Evento di letterina inviata**: fatto che rende disponibile a SantaClaus
  una letterina registrata; comprende identita' dell'evento, identificatore
  della letterina, contenuto originale e correlazione.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Tutti i casi di accettazione con dati sintetici conformi
  terminano con una conferma riferita a una letterina effettivamente
  registrata; ogni conferma rimane verificabile dopo un riavvio.
- **SC-002**: Nel 100% dei casi di errore controllato prima della
  registrazione non viene mostrata una falsa conferma e non viene
  dichiarato un invio avvenuto alle fasi successive.
- **SC-003**: Nel 100% dei casi di interruzione temporanea della consegna,
  le letterine confermate risultano disponibili al destinatario di prova
  dopo il ripristino, senza nuovi invii da parte del partecipante.
- **SC-004**: Per ogni letterina del campione dimostrativo, il contenuto
  conservato e quello reso disponibile al destinatario corrispondono al
  100% al contenuto originale inviato.
- **SC-005**: Un presentatore ricostruisce correttamente sia il percorso
  di un invio riuscito sia il punto di interruzione di un invio fallito,
  usando soltanto il riferimento e la diagnostica, senza leggere codice
  o testo completo della letterina.
- **SC-006**: Tutti gli scenari di invio vengono dimostrati senza che
  SantaClaus sia attivo e senza eseguire approvazioni o avviare produzioni.
- **SC-007**: Nel 100% dei casi di retry, inclusi quelli concorrenti e
  successivi alla perdita della conferma, viene registrata una sola
  letterina e restituito lo stesso riferimento; ogni nuovo invio volontario
  produce invece un riferimento distinto.
- **SC-008**: Un partecipante senza account completa il percorso pubblico
  con nome fittizio, email sintetica e testo, senza passaggi di login;
  ogni caso di campo obbligatorio non conforme riceve un'indicazione
  comprensibile del campo da correggere.

## Assumptions

- Il contesto e' una dimostrazione educativa fittizia, non un servizio
  destinato a bambini reali. Non si assumono volumi, tempi di risposta o
  livelli di servizio non concordati.
- Chiarimenti del maintainer del 2026-11-10: i dati richiesti sono nome
  del bambino, email e testo; i retry recuperano la registrazione senza
  duplicarla, mentre un nuovo invio volontario crea una nuova letterina;
  l'accesso e' pubblico senza login, solo con dati sintetici.
- La validazione iniziale controlla presenza di nome e testo e sintassi
  dell'email; non assume limiti di eta, ammissibilita, numero di desideri
  o altre policy non approvate. Il campione dimostrativo usa indirizzi
  email fittizi; verifica della casella e invio di email sono fuori ambito.
- La riconoscibilita dei retry riguarda l'identita' della richiesta,
  non la somiglianza del testo o l'indirizzo email. La riconsegna dello
  stesso evento e' un fenomeno distinto, che ne preserva l'identita'.
- La dimostrazione dell'evento usa un destinatario di prova: implementare
  SantaClaus, la lettura operativa e la produzione e' fuori ambito.
  Chiarimento del maintainer del 2026-11-19: il futuro worker ricevente
  appartiene al bounded context SantaClaus e non viene implementato,
  ospitato o configurato da questa feature. Il meccanismo di propagazione
  dal salvataggio e' definito nel piano aggiornato.
- Sono fuori ambito interpretazione automatica dei desideri, modifiche
  e cancellazioni dopo l'invio, allegati e ulteriori fasi di consegna;
  nessuna di queste capacita e' richiesta per dimostrare l'invio iniziale.
- Il testo e' libero e non richiede la compilazione di desideri strutturati;
  i campi sintetici non attestano un'identita' reale e non introducono
  anagrafiche, registrazione account o verifiche di proprieta' dell'email.
- I vincoli tecnici approvati rimangono nel documento sorgente
  `.specify\memory\domain\children-domain-carrier.md` e devono essere
  ripresi dal piano senza trasformarli in regole di business.
- La costituzione in `.specify\memory\constitution.md` prevale sulle
  memorie precedenti nei confini dei moduli e nell'ownership dei dati.
  La sua data di ratifica ancora incompleta non viene risolta da questa feature.
- L'ambiente dimostrativo e le sue dipendenze devono consentire la
  registrazione durevole, la consegna affidabile e la diagnosi correlata;
  le scelte implementative e le relative verifiche appartengono al piano.
- Chiarimento infrastrutturale del maintainer del 2026-11-25: il database
  gia' predisposto viene fornito tramite connessioni configurate
  esternamente, senza registrare o gestire la risorsa cloud
  nell'orchestratore. Restano distinti gli accessi applicativi e quelli
  privilegiati per le migrazioni; il binding tecnico e' definito nel carrier
  e nella decisione RD-013, senza modificare i requisiti funzionali.
- Durante la pianificazione il maintainer ha approvato un limite tecnico
  di trasporto, distinto da regole di business sul numero di desideri.
  La misura e il criterio di calcolo sono documentati in
  `research.md`, decisione RD-007; US2 copre il relativo rifiuto.
