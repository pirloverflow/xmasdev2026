# Feature Specification: Persistenza delle letterine guidata dagli eventi

**Feature Branch**: `feature/refactor-children-process` (branch esistente)

**Created**: 2026-12-01

**Status**: Ready for planning

**Input**: User description: "implementa il flusso di persistenza utilizzando IRepository di Muflone nella sua implementazione per SQL come definito sopra"

Contesto esplicito della richiesta: utilizzare `Muflone.Persistence.Sql` come
implementazione di `IRepository` per salvare l'aggregato `Letter` con i suoi
domain event. Un listener del domain event deve collegarsi al lavoro durevole
di analisi gia' esistente. Il percorso dell'evento di integrazione V2 tramite
SQL Change Event Streaming ed Event Hubs e il contesto SantaClaus restano
invariati. Questi sono vincoli tecnologici forniti dal richiedente per la
pianificazione, non nuove regole di business.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Confermare una letterina dalla sua storia durevole (Priority: P1)

Come partecipante alla dimostrazione, voglio continuare a inviare nome,
email e testo libero e ricevere una conferma affidabile, anche se l'analisi
e le rappresentazioni consultabili della letterina non sono ancora aggiornate.

**Why this priority**: Il refactor non deve trasformare una conferma in una
registrazione dipendente da dati temporanei o dall'esecuzione dell'analisi.

**Independent Test**: Inviare una letterina sintetica mentre l'analisi e'
indisponibile, riavviare l'applicazione e ricostruire la stessa letterina
dalla cronologia registrata, senza usare una rappresentazione derivata.

**Acceptance Scenarios**:

1. **Given** un invio valido, **When** viene confermata la registrazione,
   **Then** la cronologia durevole contiene il fatto che permette di
   ricostruire identita', contenuto originale e riferimenti della letterina.
2. **Given** l'analisi temporaneamente indisponibile o una rappresentazione
   derivata non ancora aggiornata, **When** la registrazione autorevole
   termina, **Then** il partecipante riceve la conferma senza attendere
   l'analisi o l'aggiornamento della rappresentazione.
3. **Given** un errore che impedisce la registrazione durevole, **When**
   il partecipante invia la letterina, **Then** non riceve una falsa conferma
   e non viene avviata l'analisi di una letterina non registrata.
4. **Given** una letterina confermata, **When** il processo viene riavviato
   e la letterina viene ricostruita dalla cronologia ordinata, **Then**
   identita', versione, riferimenti, contenuto e data di registrazione
   corrispondono all'originale e la ricostruzione non crea nuovi fatti.
5. **Given** campi non validi o un contenuto oltre i limiti gia' applicati,
   **When** si tenta l'invio, **Then** l'esito resta esplicito, senza
   registrazioni accettate parzialmente o troncamenti silenziosi.

---

### User Story 2 - Riprendere l'analisi dal fatto registrato (Priority: P1)

Come responsabile del percorso, voglio che ogni fatto di registrazione
alimenti in modo recuperabile l'analisi gia' disponibile, cosi' da non
perdere letterine quando un processo si interrompe o riceve due volte
lo stesso fatto.

**Why this priority**: La separazione tra registrazione e analisi e' utile
solo se un'interruzione tra i due passaggi non lascia letterine dimenticate.

**Independent Test**: Interrompere il processo dopo la registrazione ma
prima della presa in carico dell'analisi, ripristinarlo e verificare un solo
lavoro logico e l'esito atteso, senza richiedere un nuovo invio.

**Acceptance Scenarios**:

1. **Given** un fatto di registrazione durevole, **When** il relativo
   gestore lo riceve, **Then** il lavoro di analisi viene registrato
   durevolmente senza eseguire l'analisi nel percorso di conferma dell'invio.
2. **Given** un'interruzione dopo la registrazione e prima della creazione
   del lavoro, **When** il servizio viene ripristinato, **Then** il fatto
   viene recuperato e preso in carico senza interventi sui dati o nuovo invio.
3. **Given** lo stesso fatto ricevuto piu' volte o contemporaneamente,
   **When** il gestore lo elabora, **Then** esiste un solo lavoro logico
   di analisi e l'identita' dell'eventuale evento di integrazione resta stabile.
4. **Given** un fatto la cui presa in carico fallisce e un altro fatto
   elaborato successivamente con successo, **When** il problema viene
   risolto a servizio in esecuzione, **Then** il primo fatto viene recuperato
   senza dover riavviare il servizio e senza essere escluso dal successo del secondo.
5. **Given** una letterina con desideri espliciti, **When** l'analisi
   termina correttamente, **Then** il destinatario di prova riceve il
   contratto di integrazione V2 esistente con gli stessi dati e riferimenti.
6. **Given** una letterina senza desideri espliciti oppure un errore
   tecnico di analisi, **When** il lavoro viene elaborato, **Then** nel
   primo caso viene conservato lo scarto senza evento di integrazione;
   nel secondo caso rimangono un errore osservabile e la possibilita' di
   ripresa, senza inventare un risultato valido.

---

### User Story 3 - Ripetere un invio senza duplicare la letterina (Priority: P1)

Come partecipante, voglio poter ripetere una richiesta dopo una risposta
persa e ottenere la stessa conferma, anche se le viste consultabili non
sono ancora aggiornate.

**Why this priority**: La nuova fonte autorevole non deve indebolire la
distinzione gia' disponibile tra retry e nuovo invio volontario.

**Independent Test**: Ripetere lo stesso invio almeno otto volte
contemporaneamente, mantenendo in ritardo le rappresentazioni derivate,
e verificare una sola registrazione e la stessa conferma per tutti i retry.

**Acceptance Scenarios**:

1. **Given** la stessa richiesta con gli stessi dati, anche concorrente
   e prima dell'aggiornamento delle rappresentazioni derivate, **When**
   viene ripetuta, **Then** viene registrata una sola letterina e tutte
   le conferme identificano la medesima registrazione.
2. **Given** la stessa richiesta con dati diversi, **When** gli invii
   arrivano anche contemporaneamente, **Then** al massimo uno viene
   accettato e l'altro riceve un conflitto senza alterare la storia accettata.
3. **Given** un nuovo invio volontario con nuova identita' di richiesta
   e contenuto identico, **When** viene registrato, **Then** produce una
   letterina distinta.
4. **Given** un'interruzione o un errore di notifica dopo che il fatto e'
   gia' durevole, **When** il partecipante ripete la richiesta, **Then**
   ottiene la conferma originaria; il fatto non viene annullato e non viene
   creata una nuova letterina.

---

### User Story 4 - Conservare il percorso durante il passaggio (Priority: P2)

Come presentatore, voglio ritrovare le letterine e gli esiti gia'
registrati dopo il refactor e distinguere gli errori nei diversi passaggi,
senza far ripartire elaborazioni gia' concluse.

**Why this priority**: Il cambiamento deve preservare il materiale della
dimostrazione e permettere di verificare il percorso senza modificare il destinatario.

**Independent Test**: Preparare letterine in attesa, completate e scartate,
effettuare il passaggio e verificare conservazione dei riferimenti, ripresa
dei soli lavori necessari e assenza di nuovi eventi logici per quelli conclusi.

**Acceptance Scenarios**:

1. **Given** letterine e cronologie gia' registrate, **When** viene
   effettuato il passaggio, **Then** contenuti originali, identita',
   correlazioni ed esiti restano recuperabili e i vecchi retry conservano
   il comportamento precedente.
2. **Given** lavori in attesa, completati o scartati e relativi eventi
   gia' prodotti, **When** il servizio riparte dopo il passaggio, **Then**
   i lavori non conclusi restano recuperabili e quelli conclusi non
   generano nuove analisi o nuovi eventi logici per effetto del passaggio.
3. **Given** una ricostruzione delle rappresentazioni derivate, **When**
   viene riletta la storia, **Then** non partono nuove analisi per lavori
   gia' conclusi e non viene avviata una nuova propagazione degli eventi gia' prodotti.
4. **Given** un'interruzione in registrazione, presa in carico, analisi
   o propagazione, **When** il presentatore consulta la diagnostica,
   **Then** individua il passaggio e correla richiesta, letterina e fatti
   senza esporre testo integrale, email o credenziali.

### Edge Cases

- Retry identici o differenti arrivano prima che la vista della letterina
  rifletta la registrazione: nessun duplicato e conflitto esplicito sui dati diversi.
- Il processo cade dopo il salvataggio del fatto ma prima della risposta,
  della notifica o della registrazione del lavoro: nessuna perdita e
  riconciliazione con la registrazione gia' durevole.
- La notifica fallisce mentre fatti successivi vengono elaborati:
  il fatto fallito rimane recuperabile anche senza riavvio.
- Due gestori ricevono contemporaneamente lo stesso fatto: un solo
  lavoro logico e identita' dell'evento di integrazione invariata.
- La cronologia richiesta non esiste oppure contiene un tipo, una versione
  o una sequenza non supportati: nessuna letterina vuota o ricostruita
  parzialmente viene presentata come valida; l'esito e' esplicito.
- L'analisi non trova desideri: resta lo scarto tracciabile, non un evento vuoto.
- L'analisi o la propagazione sono temporaneamente indisponibili:
  la registrazione resta confermata e il lavoro recuperabile.
- Il passaggio incontra una cronologia non convertibile in modo verificabile:
  viene segnalato e non si procede cancellando o ignorando i dati problematici.
- Rilettura storica o ripresa di un lavoro concluso: nessuna nuova analisi
  o nuova emissione per il solo fatto della rilettura.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Children MUST conservare come fonte autorevole la storia
  immutabile dei fatti della letterina; la letterina MUST essere
  ricostruibile da tale storia senza dipendere da rappresentazioni derivate.
- **FR-002**: Il salvataggio della letterina MUST rendere durevoli i fatti
  prodotti dalla sua operazione di dominio, senza generare una seconda
  descrizione indipendente dello stesso fatto che possa divergere dall'originale.
- **FR-003**: La conferma MUST essere emessa soltanto dopo la registrazione
  autorevole e MUST attestare esclusivamente tale registrazione, non
  l'aggiornamento delle viste, il completamento dell'analisi o la ricezione
  da parte di SantaClaus.
- **FR-004**: Il percorso pubblico di invio, i campi richiesti, le
  validazioni, i limiti di contenuto e i significati delle risposte
  esistenti MUST essere conservati; MUST NOT essere richiesti desideri
  strutturati o un account come effetto del refactor.
- **FR-005**: Richieste identiche con la stessa identita', anche concorrenti,
  MUST produrre una sola letterina e la stessa conferma, indipendentemente
  dal ritardo delle rappresentazioni derivate; dati differenti per la stessa
  richiesta MUST produrre conflitto senza modificare la registrazione accettata.
- **FR-006**: Una nuova identita' di richiesta MUST permettere un nuovo
  invio volontario distinto, anche se il contenuto coincide con uno precedente.
- **FR-007**: La ricostruzione della letterina MUST applicare la cronologia
  nell'ordine delle versioni e ripristinare identita', versione, riferimenti
  e contenuto originali senza produrre nuovi fatti. Storia assente o non
  supportata MUST avere un esito esplicito, senza risultati apparentemente validi.
- **FR-008**: Ogni fatto durevole di registrazione MUST essere preso in
  carico da un gestore che rende durevole il lavoro necessario al processo
  di analisi esistente; l'analisi MUST restare fuori dal percorso di conferma.
- **FR-009**: La consegna del fatto e la presa in carico MUST tollerare
  interruzioni, riconsegne e concorrenza senza perdere lavori o crearne
  duplicati logici. Un fatto non preso in carico MUST restare recuperabile
  anche se fatti successivi sono stati elaborati; il recupero MUST poter
  avvenire a servizio in esecuzione, senza imporre un riavvio.
- **FR-010**: Un errore successivo alla registrazione autorevole MUST NOT
  annullare il fatto durevole o provocare un nuovo invio logico; un retry
  MUST riconoscere e restituire la registrazione gia' avvenuta.
- **FR-011**: Il processo di analisi MUST conservare i comportamenti
  esistenti di presa in carico esclusiva, ripresa dopo interruzione,
  tentativi successivi e distinzione tra scarto senza desideri ed errore tecnico.
- **FR-012**: Ogni letterina ammessa al percorso successivo MUST produrre
  al massimo un evento di integrazione logico conforme al contratto V2
  esistente. Identita', correlazioni, contenuto originale e desideri
  MUST restare compatibili con il destinatario attuale anche dopo retry.
- **FR-013**: Una letterina senza desideri espliciti MUST conservare
  cronologia ed esito di scarto e MUST NOT produrre un evento di integrazione.
  Un errore tecnico MUST NOT essere trasformato in scarto o in un risultato inventato.
- **FR-014**: Il percorso di propagazione degli eventi di integrazione
  esistente MUST restare invariato. Children e SantaClaus MUST collaborare
  esclusivamente tramite gli eventi di integrazione; i fatti interni di
  Children MUST NOT diventare automaticamente contratti pubblici.
- **FR-015**: Il passaggio MUST conservare dati, identita', cronologia
  logica, conferme ripetibili, correlazioni, lavori ed esiti esistenti;
  MUST NOT implicare cancellazione o reset dei dati. I lavori non conclusi
  MUST restare recuperabili senza nuovo invio.
- **FR-016**: Il passaggio e la ricostruzione delle rappresentazioni
  derivate MUST NOT riavviare lavori gia' completati o scartati, creare nuovi
  eventi logici o attivare nuovamente la propagazione per il solo fatto di
  rileggere la storia.
- **FR-017**: Diagnostica ed esiti MUST distinguere registrazione,
  presa in carico, analisi e propagazione e permettere la correlazione
  attraverso identita' stabili, senza esporre testo integrale, email o credenziali.
- **FR-018**: Il refactor MUST NOT modificare funzionalita', persistenza,
  elaborazione degli eventi o produzione dei regali nel contesto SantaClaus,
  ne' introdurre nuovi flussi di business.

### Key Entities *(include if feature involves data)*

- **Letterina**: identita' stabile, riferimento del bambino, stagione,
  nome, email, testo originale e data di registrazione, ricostruibili dalla sua storia.
- **Fatto di registrazione**: evidenza immutabile prodotta dalla letterina,
  con identita', versione e riferimenti necessari a ricostruzione e presa in carico.
- **Richiesta di invio**: identita' della singola operazione volontaria e
  contenuto associato, distinguibile da retry e nuovi invii.
- **Rappresentazione derivata**: copia consultabile di informazioni tratte
  dalla storia, ricostruibile e non autorevole per l'accettazione dell'invio.
- **Lavoro di analisi**: presa in carico durevole del fatto, con identita'
  stabile, avanzamento, tentativi, eventuali errori ed esito.
- **Evento di integrazione V2**: fatto pubblico gia' previsto per il
  destinatario, distinto dalla storia interna e con identita' stabile.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Nel 100% degli invii confermati del campione, un riavvio e
  la ricostruzione dalla sola storia restituiscono la stessa letterina,
  con gli stessi riferimenti e contenuti, anche senza viste aggiornate.
- **SC-002**: Con almeno otto invii identici simultanei per ciascuna
  richiesta del campione si ottengono una sola registrazione e una sola
  conferma logica; nel 100% dei casi con dati differenti il retry e'
  segnalato come conflitto e non altera la letterina accettata.
- **SC-003**: Nel 100% delle interruzioni simulate tra registrazione e
  presa in carico, ogni fatto durevole torna elaborabile senza nuovo invio,
  duplicati logici o modifiche manuali dei dati, anche quando fatti
  successivi sono gia' stati elaborati.
- **SC-004**: Nel 100% dei casi del campione con desideri espliciti, il
  destinatario di prova accetta l'evento secondo il contratto esistente;
  nei casi senza desideri si osservano zero eventi di integrazione.
- **SC-005**: Nel campione di passaggio, il 100% delle letterine e degli
  esiti esistenti conserva identita', contenuto e correlazioni; si osservano
  zero nuove analisi o emissioni causate dal passaggio per lavori gia' conclusi.
- **SC-006**: In tutti i casi di guasto controllato, il presentatore
  distingue il passaggio interrotto e collega richiesta e letterina senza
  consultare contenuti integrali, email o credenziali nella diagnostica.
- **SC-007**: Nel 100% dei casi di ricostruzione del campione, non vengono
  prodotti nuovi fatti, nuove analisi concluse o nuove emissioni per effetto
  della sola rilettura della storia.

## Assumptions

- Il progetto resta una dimostrazione educativa con soli dati sintetici;
  non vengono raccolti dati di bambini reali.
- Il comportamento di riferimento e'
  `specs\003-refactor-children-letters\spec.md`. Questa feature modifica la
  fonte autorevole e il collegamento tra registrazione e analisi, non
  l'esperienza pubblica o gli esiti di business.
- La conferma dipende dalla storia durevole; le rappresentazioni derivate
  e la presa in carico dell'analisi possono seguirla. Non viene imposto di
  conservare il precedente salvataggio contestuale di tutte le rappresentazioni.
- In assenza di autorizzazione esplicita al reset, i dati gia' registrati
  vengono conservati. La scelta tecnica di conversione e passaggio deve
  dimostrare questa conservazione prima della dismissione del percorso precedente.
- Il percorso di analisi, lo scarto senza desideri, il contratto pubblico
  V2 e il destinatario esistenti sono dipendenze da preservare; non viene
  richiesto un nuovo canale di integrazione tra i moduli.
- Le limitazioni della dipendenza richiesta emerse nell'analisi preliminare
  sono rischi da verificare e risolvere in pianificazione, non autorizzazioni
  a indebolire i requisiti di durabilita', idempotenza e recupero.
- La richiesta non modifica automaticamente
  `.specify\memory\constitution.md` o le memorie approvate. La pianificazione
  deve chiarire ownership della persistenza e gestione delle evoluzioni
  dello schema e ottenere gli eventuali emendamenti necessari prima
  dell'implementazione; i riferimenti storici incoerenti non valgono come deroghe.
- Non sono autorizzate modifiche ad altri repository. Un'eventuale
  correzione della dipendenza esterna richiede una decisione esplicita;
  una dipendenza non adeguata non deve essere aggirata con un secondo
  percorso autorevole di salvataggio.
- Sono esclusi modifiche a SantaClaus, nuovi host o moduli di business,
  nuovi servizi infrastrutturali esterni, modifiche del form, nuovi eventi
  pubblici, rianalisi storiche automatiche, modifica o cancellazione delle
  letterine, allegati, invio di email e produzione dei regali.
