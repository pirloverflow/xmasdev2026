# Feature Specification: SantaClaus - Ricezione e gestione delle letterine

**Feature Branch**: `feature/santaclaus-infrastructure`

**Created**: 2026-11-17

**Status**: Draft - perimetro confermato, validata per la pianificazione

**Input**: User description: "implement the SantaClaus infrastructure as well as describe in @santaclaus-domain-carrier.md"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Ricevere le letterine senza perderle (Priority: P1)

Come Santa, voglio trovare le letterine inviate attraverso Children anche
dopo interruzioni o ricezioni ripetute, mantenendo il contenuto originale
e il collegamento al bambino fittizio corretto.

**Why this priority**: Senza una ricezione affidabile non esiste una pratica
su cui valutare, decidere o monitorare il lavoro.

**Independent Test**: Inviare comunicazioni sintetiche di letterine senza
usare la pagina operativa e verificare la ricezione, quindi interrompere
e riprendere il sistema e ripetere le comunicazioni.

**Acceptance Scenarios**:

1. **Given** una letterina accettata da Children, **When** SantaClaus entra
   in funzione e ne riceve la comunicazione, **Then** registra la pratica
   senza un intervento di Santa, conserva originale e riferimenti e rende
   disponibile il lavoro di valutazione.
2. **Given** una pratica gia' ricevuta, **When** la stessa comunicazione
   arriva piu' volte o viene ripresentata con un diverso identificatore
   tecnico ma per la stessa letterina, **Then** esiste una sola pratica
   e non nasce un secondo lavoro logico di valutazione.
3. **Given** una ricezione interrotta prima o dopo la registrazione
   durevole, **When** il sistema riparte, **Then** la letterina viene
   recuperata senza perdita o duplicazione degli effetti gia' registrati.
4. **Given** una comunicazione non interpretabile, non supportata o con
   contenuto incompatibile con un originale gia' registrato, **When** viene
   ricevuta, **Then** il problema e' conservato e segnalato, l'originale
   non viene sostituito e le comunicazioni successive non ne nascondono
   la mancata gestione.
5. **Given** il registro delle pratiche non disponibile, **When** arriva
   una letterina, **Then** la ricezione non viene dichiarata completata;
   al ripristino il lavoro rimane recuperabile.
6. **Given** una comunicazione valida gia' disponibile e gli archivi
   interni di Children non accessibili a SantaClaus, **When** la letterina
   viene ricevuta, **Then** la pratica viene registrata usando i dati
   comunicati, senza richiedere accessi aggiuntivi a Children.

---

### User Story 2 - Ottenere valutazioni distinguendole dalle decisioni (Priority: P1)

Come Santa e revisore PirlOverflow, voglio ricevere un'interpretazione
tracciabile dei desideri e riconoscere quelli incerti, senza che una
proposta automatica autorizzi la preparazione di un regalo.

**Why this priority**: Riduce il lavoro di lettura senza trasferire al
valutatore l'autorita di Santa o alterare il significato della letterina.

**Independent Test**: Preparare pratiche sintetiche ricevute, fornire
valutazioni controllate e verificarne esiti, motivazioni e instradamento
alla revisione, senza attivare Elfi o Renne.

**Acceptance Scenarios**:

1. **Given** una pratica ricevuta, **When** la valutazione e' disponibile,
   **Then** ogni proposta rimane collegata all'originale e ai desideri
   gia' registrati, con provenienza, versione e tentativo riconoscibili.
2. **Given** un desiderio completo, non ambiguo e senza altri problemi,
   **When** la confidenza affidabile e calibrata e' 90% o superiore,
   **Then** puo' passare all'esame di Santa senza revisione manuale,
   ma non risulta approvato.
3. **Given** una confidenza inferiore al 90%, un'ambiguita o un requisito
   mancante, **When** viene esaminata la proposta, **Then** il desiderio
   richiede revisione e non avvia il lavoro degli Elfi.
4. **Given** una confidenza non disponibile o non affidabile, **When**
   viene esaminata la proposta, **Then** non viene inventato un punteggio;
   solo completezza e identificazione esplicitamente verificate consentono
   l'accesso diretto all'esame di Santa, altrimenti serve revisione.
5. **Given** quantita omessa, zero, negativa, frazionaria, ambigua o maggiore
   di dieci, **When** si valuta il desiderio, **Then** soltanto quella
   omessa assume valore uno; le altre richiedono revisione senza riduzioni
   o rifiuti automatici.
6. **Given** un timeout, una risposta vuota o non valida, **When** il
   tentativo termina, **Then** il fallimento e' visibile e il lavoro resta
   recuperabile, senza registrare una valutazione riuscita.
7. **Given** una decisione o revisione successiva gia' registrata, **When**
   arriva la risposta tardiva di un tentativo precedente, **Then** la
   storia viene preservata senza sostituire l'esito corrente.

---

### User Story 3 - Decidere sui singoli desideri (Priority: P1)

Come Santa, voglio leggere originale, valutazione e raccomandazioni e
decidere separatamente su ciascun desiderio, mantenendo la motivazione
e impedendo che altri attori prendano decisioni al mio posto.

**Why this priority**: L'approvazione esplicita e' il confine tra una
proposta e l'autorizzazione a organizzare la preparazione.

**Independent Test**: Aprire una pratica sintetica pronta per l'esame
con almeno due desideri e provare i cinque esiti di Santa, anche con due
operatori che agiscono contemporaneamente.

**Acceptance Scenarios**:

1. **Given** un desiderio pronto per l'esame e un attore autorizzato come
   Santa, **When** questi approva, approva un'alternativa, rifiuta, chiede
   chiarimenti o rinvia, **Then** il sistema conserva esito, autore,
   istante e motivazione; l'eventuale alternativa resta esplicita.
2. **Given** due desideri della stessa letterina, **When** Santa ne
   approva uno e rinvia l'altro, **Then** soltanto il primo puo' entrare
   nella pianificazione e i due esiti rimangono distinguibili.
3. **Given** una raccomandazione PirlOverflow, **When** Santa la approva,
   rifiuta o modifica, **Then** rimangono visibili sia la raccomandazione
   motivata sia la decisione finale.
4. **Given** un revisore senza autorita di Santa o una richiesta prodotta
   dal valutatore, **When** tenta di autorizzare il lavoro degli Elfi,
   **Then** l'operazione non e' consentita e non genera autorizzazioni.
5. **Given** un desiderio modificato dopo l'apertura della pagina,
   **When** viene inviata una decisione basata sulla versione precedente,
   **Then** il conflitto viene segnalato e nessuna decisione recente viene
   sostituita implicitamente.
6. **Given** una richiesta di chiarimento, **When** PirlOverflow prepara
   una raccomandazione e Santa fornisce il chiarimento, **Then** originale,
   integrazione e motivazioni restano collegati e il desiderio torna
   all'approvazione senza essere considerato gia' approvato.
7. **Given** una proposta incompleta o riferimenti al bambino/desiderio
   non riconciliati con l'invio, **When** si tenta l'approvazione,
   **Then** il problema viene esplicitato e non viene creato lavoro
   operativo per un destinatario o desiderio inventato.
8. **Given** un desiderio ancora in attesa di approvazione o chiarimento
   al 20 dicembre alle 18:00 UTC, **When** si applica il cutoff confermato,
   **Then** segue l'esito Not Fulfilled - Cutoff Reached senza creare
   una richiesta operativa; un'approvazione tardiva richiede l'eccezione
   esplicita di Santa.
9. **Given** l'inizio della preparazione gia' registrato, **When** viene
   richiesta una modifica del regalo o un annullamento, **Then** il
   sistema non li consente secondo il confine di impegno confermato;
   nessun tentativo tecnico modifica questo vincolo.

---

### User Story 4 - Avvisare il magazzino senza avviare lavoro indebito (Priority: P1)

Come operatore del magazzino, voglio distinguere l'avvenuta valutazione
dall'autorizzazione di Santa e ricevere quest'ultima anche dopo un guasto,
senza creare due richieste per lo stesso desiderio approvato.

**Why this priority**: Un avviso informativo non deve diventare una
richiesta di preparazione, e un'interruzione non deve perdere una decisione.

**Independent Test**: Registrare una valutazione e una successiva
approvazione sintetiche, sospendere e ripristinare il destinatario e
verificare separatamente i due significati e gli effetti delle ripetizioni.

**Acceptance Scenarios**:

1. **Given** una valutazione completata, anche con desideri da revisionare,
   **When** viene notificata al magazzino, **Then** l'avviso e' informativo
   e non autorizza produzione, prenotazione o preparazione.
2. **Given** un desiderio approvato esplicitamente da Santa, **When**
   l'autorizzazione viene comunicata agli Elfi, **Then** identifica
   desiderio, regalo approvato, destinatario sintetico e decisione valida.
3. **Given** il destinatario temporaneamente indisponibile, **When**
   Santa decide, **Then** la decisione e la necessita' di comunicarla
   rimangono registrate; al ripristino l'autorizzazione viene inoltrata.
4. **Given** autorizzazioni ripetute e la notifica informativa della stessa
   valutazione, **When** vengono elaborate, **Then** non nasce una seconda
   richiesta operativa per la medesima approvazione.
5. **Given** un desiderio rifiutato, rinviato o in chiarimento, **When**
   viene comunicato l'esito, **Then** non risulta autorizzata alcuna
   attivita' degli Elfi.

---

### User Story 5 - Monitorare lo stato corrente e la storia (Priority: P2)

Come Santa, voglio consultare dal web elenco, dettaglio e storia delle
letterine e vedere gli avanzamenti effettivamente comunicati, distinguendo
un ritardo tecnico da un esito di business.

**Why this priority**: Offre controllo operativo senza obbligare Santa
a ricostruire il percorso contattando separatamente ogni reparto.

**Independent Test**: Caricare una pratica sintetica con desideri in fasi
diverse e fornire avanzamenti controllati, anche mentre la vista si apre
o recupera una connessione interrotta.

**Acceptance Scenarios**:

1. **Given** una letterina con desideri in fasi diverse, **When** Santa
   apre il dettaglio, **Then** vede originale, proposte, decisioni,
   fasi correnti, problemi e conteggi distinti, senza un esito uniforme
   che nasconda gli stati differenti.
2. **Given** una modifica registrata durante l'apertura o la riconnessione
   della vista, **When** il recupero degli aggiornamenti termina,
   **Then** la pagina rappresenta l'ultimo stato registrato senza
   aggiornamenti persi o regressioni dovute a duplicati.
3. **Given** un collegamento agli aggiornamenti interrotto, **When**
   Santa usa la pagina, **Then** viene avvisato che i dati possono non
   essere aggiornati fino al recupero riuscito dello stato corrente.
4. **Given** comunicazioni valide di preparazione, pacco pronto,
   caricamento e spedizione, **When** vengono ricevute, **Then** la
   storia avanza secondo quei fatti senza dichiarare consegnato il regalo.
5. **Given** caricamento precedente e conferma esplicita del Delivery
   Elf per conto di Santa, riferiti a bambino e desiderio corretti,
   **When** la conferma viene registrata, **Then** il desiderio risulta
   consegnato; una correzione di un esito gia' confermato richiede Santa
   e preserva l'esito precedente.
6. **Given** un attore non autorizzato alla consultazione, **When**
   richiede un dettaglio o relativi aggiornamenti, **Then** non riceve
   dati ne' accesso conoscendo il solo identificatore della letterina.

---

### User Story 6 - Diagnosticare interruzioni e riprendere il lavoro (Priority: P2)

Come operatore PirlOverflow e partecipante alla dimostrazione, voglio
ricostruire dove una letterina si e' fermata e come viene recuperata,
senza leggere il codice o trasformare un guasto tecnico in un rifiuto.

**Why this priority**: L'apprendimento dell'osservabilita del percorso
distribuito e' l'obiettivo educativo confermato del progetto.

**Independent Test**: Introdurre un guasto controllato su una pratica
sintetica, ricostruirlo dalle informazioni operative e riprendere il
lavoro, senza usare il sorgente per individuarne l'origine.

**Acceptance Scenarios**:

1. **Given** una letterina che attraversa ricezione, valutazione,
   approvazione e avanzamenti, **When** l'operatore ne cerca la storia,
   **Then** puo' collegare passaggi, comunicazioni, attese e tentativi
   alla stessa letterina e ai rispettivi desideri.
2. **Given** un guasto intenzionale nella preparazione o nell'inoltro,
   **When** viene investigato, **Then** il punto di arresto, la causa
   riportata, gli effetti e i tentativi di recupero sono distinguibili
   senza esporre testi completi o segreti nelle informazioni diagnostiche.
3. **Given** tentativi tecnici esauriti, **When** il problema rimane
   irrisolto, **Then** viene segnalata l'escalation senza approvare,
   rifiutare, annullare o dichiarare Not Fulfilled il desiderio.
4. **Given** configurazione invalida o ricezione non operativa,
   **When** viene verificata la disponibilita del sistema, **Then**
   la capacita di ricevere non viene dichiarata funzionante; se invece
   manca soltanto il valutatore, la ricezione puo' proseguire durevolmente
   mostrando il degrado e l'attesa della valutazione.

### Edge Cases

- Stessa comunicazione ricevuta dopo una ripartenza o contemporaneamente
  da piu' esecutori: nessuna seconda pratica o autorizzazione.
- Stesso identificatore della letterina con testo diverso: conflitto
  visibile, originale invariato.
- Comunicazione incompleta seguita da altre valide: il problema resta
  recuperabile e non viene perso avanzando il progresso complessivo.
- Letterina senza desideri riconoscibili o con identita non riconciliabile:
  revisione/problema esplicito, non creazione di identita o desideri fittizi.
- Confidenza 89%, 90% e non disponibile; quantita omessa, 1, 10, 11 e
  valori invalidi: applicazione delle regole senza approssimazioni nascoste.
- Valutazione automatica che contiene istruzioni per approvare un regalo:
  il contenuto non concede autorita.
- Risposta tardiva o decisioni concorrenti: la versione recente non viene
  sostituita e il conflitto e' esplicito.
- Approvazione registrata ma non ancora comunicata: distinta da inoltro
  riuscito e presa in carico degli Elfi.
- Comunicazione di avanzamento duplicata, vecchia o incoerente con la
  storia: nessuna regressione implicita; conflitti segnalati.
- Chiusura e riapertura della vista durante un cambiamento: recupero dello
  stato corrente senza affidarsi alla continuita' degli avvisi.
- Superamento del cutoff o guasto dopo l'inizio della preparazione:
  restano applicabili le policy confermate, senza nuove eccezioni
  automatiche introdotte da questa feature.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Il sistema MUST avviare automaticamente la ricezione delle
  comunicazioni di invio Children quando entra in funzione, senza richiedere
  l'apertura della pagina o un invio manuale a SantaClaus.
- **FR-002**: Il sistema MUST conservare durevolmente identificatore della
  letterina, contenuto originale, riferimento sintetico al bambino e
  provenienza prima di dichiarare completata la ricezione.
- **FR-003**: Il sistema MUST riconoscere comunicazioni e letterine
  ripresentate, senza duplicare pratica, lavoro logico o effetti operativi;
  contenuti incompatibili per la stessa letterina MUST essere segnalati.
- **FR-004**: Il sistema MUST riprendere le ricezioni interrotte senza
  saltare comunicazioni non ancora registrate o gestite durevolmente.
- **FR-005**: Il sistema MUST conservare e segnalare comunicazioni
  malformate o non supportate, distinguendole da indisponibilita temporanee
  che richiedono recupero; nessun errore MUST apparire come un successo.
- **FR-006**: SantaClaus MUST usare il proprio stato ricevuto senza leggere
  registri privati di Children o richiamarlo per completare ricezione,
  decisione o avvio della preparazione.
- **FR-007**: Ogni letterina validamente ricevuta MUST avere lavoro di
  valutazione recuperabile dopo un'interruzione; l'attesa del valutatore
  MUST NOT impedire la registrazione di altre letterine.
- **FR-008**: Ogni valutazione MUST mantenere proposte per desiderio,
  motivazioni, provenienza, versione, tentativi e collegamenti all'originale,
  senza sostituire il testo inviato.
- **FR-009**: La progressione senza revisione MUST rispettare la soglia
  iniziale configurabile del 90%, quando la confidenza e' affidabile e
  calibrata, insieme a completezza, identificazione non ambigua del regalo
  e assenza di problemi; in assenza di confidenza affidabile MUST valere
  soltanto la verifica esplicita di completezza e identificazione, con
  revisione per ogni incertezza e senza punteggi inventati.
- **FR-010**: Il sistema MUST applicare quantita uno soltanto quando omessa;
  quantita non intere positive, ambigue o oltre dieci MUST richiedere
  revisione senza rifiuto, riduzione o modifica automatica del valore
  esplicitamente richiesto.
- **FR-011**: PirlOverflow MUST poter raccomandare esame di Santa,
  chiarimento, alternativa, rifiuto o escalation, conservando motivazione
  e proposta; Santa MUST poter accettare o superare la raccomandazione.
- **FR-012**: Tentativi falliti o risposte non valide MUST restare
  riconoscibili e recuperabili; risposte tardive MUST NOT sovrascrivere
  revisioni o decisioni successive.
- **FR-013**: Solo Santa MUST poter approvare, approvare un'alternativa,
  rifiutare, richiedere chiarimenti o rinviare ogni singolo desiderio;
  ciascuna decisione MUST conservare autore, istante e motivazione.
- **FR-014**: Approvazione e alternativa MUST riferirsi a un desiderio e
  bambino gia' identificati e riconciliati con l'invio; il sistema MUST NOT
  inventare identita o assegnare un desiderio a un altro bambino.
- **FR-015**: Chiarimenti MUST essere forniti da Santa e conservati insieme
  a originale e revisione; chiarimento e ritorno all'esame MUST NOT
  equivalere a un'approvazione.
- **FR-016**: Il sistema MUST rilevare decisioni basate su informazioni
  superate e rendere esplicito il conflitto, senza sostituire implicitamente
  una decisione piu' recente.
- **FR-017**: Il valutatore e i revisori MUST NOT autorizzare attivita'
  degli Elfi; contenuti ricevuti o generati MUST NOT attribuire loro
  l'autorita riservata a Santa.
- **FR-018**: Il sistema MUST preservare le policy confermate su
  approvazione, cutoff, cambi e annullamenti per le azioni esposte e i
  fatti trattati: al cutoff del 20 dicembre alle 18:00 UTC i desideri ancora
  in attesa di approvazione o chiarimento seguono Not Fulfilled - Cutoff
  Reached senza lavoro operativo, salvo eccezione esplicita di Santa;
  dopo l'inizio della preparazione MUST NOT essere consentiti cambi del
  regalo o annullamenti. Guasti e retry MUST NOT introdurre ulteriori
  eccezioni o esiti terminali automatici.
- **FR-019**: Ogni valutazione completata MUST produrre una notifica
  informativa destinata al magazzino, distinta dall'autorizzazione
  all'evasione e priva di effetti di prenotazione, produzione o preparazione.
- **FR-020**: Solo una decisione esplicita di approvazione o approvazione
  con alternativa MUST produrre un'autorizzazione alla pianificazione,
  riferita al desiderio e al regalo effettivamente approvati.
- **FR-021**: Una decisione registrata e la necessita' di comunicarla
  MUST rimanere coerenti anche dopo un'interruzione; l'indisponibilita
  del destinatario MUST lasciare il lavoro recuperabile.
- **FR-022**: Ripetizioni della stessa approvazione e ricezione della
  relativa notifica informativa MUST NOT creare richieste operative duplicate.
- **FR-023**: La vista MUST distinguere comunicazione pendente, inoltrata
  e presa in carico downstream; nessun passaggio MUST essere dedotto dalla
  sola intenzione di comunicare.
- **FR-024**: La consultazione web MUST mostrare elenco, originale,
  desideri, valutazioni, raccomandazioni, decisioni, storia e problemi
  con aggiornamenti dei cambiamenti registrati mentre la vista e' aperta.
- **FR-025**: Il riepilogo della letterina MUST mostrare conteggi per
  fase/esito e stati dei singoli desideri; MUST NOT attribuire a tutti
  l'approvazione o la consegna di una sola parte.
- **FR-026**: L'apertura e la riconnessione della vista MUST recuperare
  tutti i cambiamenti registrati nel frattempo; duplicati o avvisi tardivi
  MUST NOT far regredire lo stato e un'interruzione MUST essere visibile.
- **FR-027**: Avanzamenti di preparazione, pacco pronto, caricamento e
  spedizione MUST essere mostrati come fatti distinti; Delivered MUST
  richiedere corretti riferimenti, precedente caricamento e conferma
  esplicita del Delivery Elf per conto di Santa. Solo Santa MUST poter
  correggere un esito gia' confermato, preservandone la storia.
- **FR-028**: Consultazione, ricezione degli aggiornamenti e decisioni
  MUST rispettare l'autorita assegnata all'attore; conoscere un identificatore
  MUST NOT essere sufficiente per ottenere accesso o poteri decisionali.
- **FR-029**: Il personale autorizzato MUST poter correlare ricezione,
  valutazioni, decisioni, comunicazioni, avanzamenti, attese e recuperi
  attraverso riferimenti durevoli della letterina e dei desideri.
- **FR-030**: Problemi e tentativi MUST indicare fase, causa riportata,
  effetto e stato di recupero/escalation, senza testi completi, email,
  contenuti delle istruzioni che includono letterine o segreti nelle
  informazioni diagnostiche.
- **FR-031**: Il sistema MUST distinguere ricezione funzionante, ricezione
  indisponibile e valutazione degradata; configurazioni invalide o ricezione
  ferma MUST NOT essere presentate come capacita' di ricezione disponibile.
- **FR-032**: L'esercizio MUST utilizzare esclusivamente dati sintetici
  e consentire la diagnosi di almeno un guasto intenzionale attraverso
  informazioni operative, senza ispezionare il sorgente o attribuire
  automaticamente un esito di business al guasto.

### Key Entities *(include if feature involves data)*

- **Letterina ricevuta**: Pratica di SantaClaus collegata all'invio Children;
  conserva identificatore, originale, riferimento sintetico al bambino,
  provenienza e ricezione.
- **Desiderio registrato**: Richiesta individuale identificata stabilmente
  nell'invio, con formulazione originale, quantita e collegamento alla
  letterina e al bambino.
- **Valutazione**: Proposte interpretative e problemi rilevati sui desideri,
  con provenienza, versione, tentativi e confidenza quando affidabile.
- **Raccomandazione di revisione**: Proposta motivata PirlOverflow che non
  sostituisce la decisione finale.
- **Decisione di Santa**: Uno dei cinque esiti per desiderio, con eventuale
  alternativa, autorita, motivazione, istante e storia.
- **Notifica informativa**: Comunicazione di valutazione completata al
  magazzino, senza autorizzazione a preparare regali.
- **Autorizzazione all'evasione**: Comunicazione della decisione approvata
  che abilita la pianificazione per uno specifico desiderio.
- **Avanzamento operativo**: Fatto confermato dalla capacita' responsabile,
  collegato a desiderio ed eventuale pacco, distinto da una previsione
  o da una comunicazione ancora da inoltrare.
- **Problema e tentativo di recupero**: Evidenza di blocco, errore,
  escalation o ripresa, separata dall'esito di business del desiderio.

### Scope Boundaries

- Il maintainer ha confermato il 2026-11-17 il perimetro B: SantaClaus
  funzionalmente completo, con Elfi e Renne come integrazioni, non la
  sola predisposizione infrastrutturale e non l'intero reparto operativo.
- Sono inclusi ricezione, valutazione, revisione, decisioni di Santa,
  notifiche affidabili, monitoraggio web e acquisizione degli avanzamenti
  dalle capacita' responsabili.
- Sono inclusi gli adeguamenti di integrazione Children necessari per
  fornire la comunicazione di invio con riferimenti stabili e pubblicazione
  coerente con il carrier; non sono incluse riscritture delle altre
  funzionalita' Children.
- Non sono autorizzati nuovi moduli di business o regole di produzione,
  inventario, composizione dei pacchi e logistica. Le policy gia' confermate
  restano vincolanti; l'implementazione operativa completa di magazzino,
  produzione, prenotazioni, preparazione e spedizioni e' esclusa. Le
  integrazioni ne comunicano autorizzazioni e fatti senza simularne il successo.
- Il dettaglio di trasporti, strumenti, struttura dei progetti e modello
  del valutatore appartiene al carrier e al successivo piano, non ai
  requisiti di business di questa specifica.

## Success Criteria *(mandatory)*

### Measurable Outcomes

Le seguenti misure sono criteri di accettazione su casi sintetici ripetibili,
non SLA di produzione o affermazioni su volumi reali.

- **SC-001**: Nel 100% dei casi di ricezione valida dell'insieme di
  accettazione, anche dopo ripetizione e ripartenza, Santa trova esattamente
  una pratica per letterina, con originale invariato e zero pratiche perse.
- **SC-002**: Nel 100% dei casi che coprono soglia 89%/90%, confidenza
  assente e quantita limite/invalide, il percorso verso revisione o esame
  rispetta le regole senza punteggi inventati o approvazioni automatiche.
- **SC-003**: Tutti i cinque esiti di Santa sono esercitabili su desideri
  distinti; i casi di revisore non autorizzato, decisione concorrente e
  risultato tardivo producono zero autorizzazioni indebite.
- **SC-004**: Per ogni approvazione valida dei casi di accettazione il
  magazzino puo' riconoscere una sola richiesta operativa anche dopo un
  guasto e ripetizioni; nessuna notifica di sola valutazione avvia lavoro.
- **SC-005**: Dopo apertura o ripristino della vista, il 100% degli ultimi
  stati registrati nei casi di accettazione risulta consultabile; duplicati,
  avanzamenti parziali e avvisi tardivi producono zero false approvazioni
  o consegne complessive.
- **SC-006**: Un partecipante puo' ricostruire almeno una letterina
  sintetica fino alla conferma di consegna e spiegare origine, effetti
  e recupero di almeno un guasto intenzionale, senza ispezionare il codice.
- **SC-007**: Nei casi di accesso non autorizzato vengono esposti zero
  dettagli o aggiornamenti riservati; la revisione delle informazioni
  diagnostiche rileva zero testi completi di letterine, email o segreti.

## Assumptions

- La fonte principale e' il
  [carrier SantaClaus](../../.specify/memory/domain/santaclaus-domain-carrier.md),
  con i chiarimenti del maintainer del 2026-11-17 gia' incorporati.
  Le sue scelte tecnologiche sono vincoli educativi del piano, non
  conseguenze necessarie del problema narrativo.
- Il [problem definition](../../.specify/assessments/santa-as-a-service/problem.md)
  definisce autorita, cinque esiti di Santa, chiarimenti, soglia iniziale,
  quantita, cutoff, prenotazioni, ordinamento, confine della preparazione,
  recupero e conferma di consegna. Questa feature non modifica tali policy.
- Il progetto resta una dimostrazione fittizia: bambini reali, dati dei
  partecipanti, nuove regole di merito, politiche commerciali e impegni
  operativi reali sono esclusi.
- Children rimane responsabile dell'invio e della registrazione dei
  desideri. Il suo contratto deve fornire riferimenti stabili sufficienti;
  le carenze gia' rilevate nel carrier sono una dipendenza da risolvere
  prima della verifica integrata, non un permesso di inventare identita
  nel ricevente.
- Il [carrier Children di riferimento](https://github.com/pirloverflow/xmasdev2026/blob/28cc8fca426b652d97d7dbcf23d0a6dda4af8c66/.specify/memory/domain/children-domain-carrier.md)
  e la sua baseline vanno allineati alla pubblicazione richiesta dal
  maintainer; non e' previsto un ponte intermedio come alternativa.
- Le discrepanze tra
  [costituzione corrente](../../.specify/memory/constitution.md),
  [memoria architetturale](../../.specify/memory/architecture/xmasdev2026-module-structure.md)
  e [memoria database](../../.specify/memory/database/xmasdev2026-database.md)
  sono gia' documentate nel carrier. L'allineamento e la conferma della
  governance rimangono prerequisiti dell'implementazione, senza una ratifica
  implicita tramite questa specifica.
- Il riepilogo mostra conteggi e stati individuali, senza introdurre un
  nuovo esito di business complessivo per letterine con risultati misti.
- L'identificazione dell'attore e' disponibile al controllo dei permessi:
  il meccanismo e il provider saranno definiti nel piano. Santa decide,
  PirlOverflow revisiona e investiga, gli operatori consultano soltanto
  quanto autorizzato; non si presume un accesso anonimo al gestionale.
- Il modello del valutatore, la sua disponibilita e la calibrazione sono
  dipendenze da verificare prima dell'uso reale. Gli esempi sintetici con
  risposte controllate servono a verificare le regole, non a simulare
  silenziosamente un servizio operativo disponibile.
- Per verificare la vista fino alla consegna possono essere forniti
  avanzamenti sintetici esplicitamente identificati come dati di prova;
  non dimostrano l'esistenza di un reparto downstream funzionante.
- Non sono concordati obiettivi numerici di latenza, capacita', durata
  della conservazione o numero massimo di retry; il piano deve rendere
  esplicite tali scelte tecniche senza trasformarle in nuove policy.
