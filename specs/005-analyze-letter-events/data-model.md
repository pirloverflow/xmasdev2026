# Data Model: analisi delle letterine e invio degli eventi

## Ownership

Children usa l'event store SQL di `Muflone.Persistence.Sql` 10.4.0
tramite le API del package e il suo `EventStoreContext`, come autorizzato
da DB-003b. Non si introduce una copia autonoma della letterina né si
persistono lavori di analisi o outbox. `SantaClausDbContext` continua
a possedere inbox e letterine ricevute; nessun accesso tra moduli.

## Fatto `LetterRegistered`

Il fatto append-only contiene identità evento, `LetterId`, `RequestId`,
`ChildReference`, nome, email, testo originale, data UTC e versione.
Nome e testo non sono vuoti, email è valida; il body HTTP è al massimo
128 KiB. I valori serializzati delle colonne CES devono essere entro un
limite verificato inferiore al troncamento per colonna di CES.

La chiave di richiesta serve a correlare: retry anche concorrenti MAY
creare fatti distinti; nessun vincolo di unicità per `RequestId` è richiesto.
Un errore dopo commit non è prova di rollback; se non è possibile verificare
il risultato, la risposta è `unknown` e non viene simulato un successo.

## Analisi e messaggio

Il gestore riceve il fatto e invoca l'analyzer senza job persistito.
Un risultato valido con desideri espliciti produce direttamente un messaggio
V3; un risultato valido vuoto produce uno scarto osservabile. Errori,
refusal e risultati invalidi sono diagnosticati senza inventare desideri.
Analisi, scarto e invio non hanno stato durevole: interruzioni possono
perdere l'elaborazione o la consegna, senza recupero automatico garantito.

Il messaggio contiene evento, riferimenti, nome, email, testo originale
e desideri ordinati con quantità originale opzionale. L'`EventId` pubblico
è l'identità stabile del fatto di dominio; `WishId` è derivato
deterministicamente da tale identità e dall'ordinale. I riferimenti non
sono generati dal modello. Una rielaborazione può dare risultati diversi:
il destinatario segnala il conflitto invece di creare un secondo effetto.

## SantaClaus

L'inbox è unica per `EventId`; hash canonici distinguono riconsegna identica
e conflitto di payload. La transazione locale salva receipt e letterina
insieme. Ricevuta una riconsegna identica non viene creata una seconda
letterina; contenuti diversi per la stessa identità producono conflitto
osservabile. La conferma al broker avviene solo dopo il commit locale.

## Ambiente iniziale

La demo usa un ambiente dedicato vuoto: non sono previsti dati, lavori
preesistenti o conversioni. Database e risorse esistenti non vengono
cancellati o alterati per preparare la demo.
