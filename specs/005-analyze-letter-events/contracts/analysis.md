# Contratto interno: analisi

L'handler di `LetterRegistered` recupera il testo dal fatto durevole; un
adapter Microsoft Agent Framework riceve il solo contenuto necessario e
restituisce desideri e quantità testuali. Nessun tool esterno, decisione
di produzione, accesso a SQL o modifica della letterina da parte del modello.
Il contratto strutturato e la validazione di evidenza sono quelli descritti
in [003](..\..\003-refactor-children-letters\contracts\analysis.md) e nel
relativo `wish-analysis.schema.json`.

Ogni desiderio e l'eventuale quantità devono essere non vuoti e verificabili
verbatim nel testo originale, in ordine e senza occorrenze inventate.
Una risposta valida vuota è uno scarto osservabile; timeout, refusal, schema
invalido, contenuto non verificabile o errore sono esiti tecnici visibili,
mai uno scarto artificiale. Non è garantita la ripresa. Identità e ordinali sono assegnati
dall'applicazione, non dal modello.

L'analisi avviene dopo il commit, fuori dal percorso HTTP. Nessun prompt,
risposta, testo o email nei log/traces; acquisizione dei contenuti AI
disabilitata. Le prove automatizzate usano un analyzer deterministico;
il modello reale è un gate separato con soli dati sintetici.
Non esiste un job di analisi persistito.
