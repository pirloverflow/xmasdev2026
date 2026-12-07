# Contratti e confini di messaggistica

## Fatto interno: SQL CES -> Event Hubs

`LetterRegistered` è scritto dall'event store SQL. CES sulla tabella degli
eventi committati lo diffonde a un Event Hub dedicato; non esiste publisher
applicativo concorrente per questo fatto. Il wire è l'envelope CES della
riga, non l'evento di integrazione. Consumer di prova dedicato controlla
identità, contenuto, encoding e ricomposizione dei segmenti; nessun consumer
SantaClaus legge o usa questo fatto interno come contratto pubblico.
La configurazione concreta, inclusa compatibilità di colonne binarie,
identità, permessi, retention e dimensioni, è un gate live; non dedurre
validità della configurazione dal solo salvataggio SQL.
Se CES viene disabilitato o il database ripristinato, gli eventi scritti
mentre CES non è attivo non vengono acquisiti retroattivamente: segnalare
l'interruzione, conservare il fatto e non introdurre un publisher
supplementare. Non è garantita la ripresa dell'analisi.

## Evento pubblico: Service Bus -> SantaClaus

Trasporto: una coda Service Bus dedicata `children-letter-submitted`,
con produttore Children e singolo consumer logico SantaClaus. Messaggio:
`ContentType = application/cloudevents+json`, `MessageId = EventId` stabile,
body UTF-8 CloudEvent strutturato. L'identità non cambia nei retry.

Il body usa `children.letter-submitted.v3` del contratto indipendente
`src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV3.cs`
già presente nel working tree; il parser SantaClaus corrente supporta V2
e V3. V3 evita di inventare `seasonYear`, assente nel fatto corrente.
`EventId` coincide con l'identità del fatto; ogni `wishId` è derivato
deterministicamente da `EventId` e dall'ordinale. Il `time` è la data UTC
di registrazione del fatto. Analisi ripetute non garantiscono lo stesso
payload: un'eventuale differenza viene trattata come conflitto dal destinatario.

Campi: `specversion` = `1.0`, `id` = EventId, `source` =
`urn:pirloverflow:saas:children`, `type` = `children.letter-submitted.v3`,
`subject` = `letters/{letterId:D}`, `time` UTC, `datacontenttype` =
`application/json`, `correlationid` = letterId, `causationid` = requestId,
eventuali `traceparent`/`tracestate` validi, `data` con `letterId`,
`requestId`, `childReference`, `childName`, `childEmail`, `originalText`,
`wishes`. Ogni desiderio ha `wishId` distinto, `ordinal` contiguo da 1,
`originalText` verbatim e `originalQuantityText` nullable. `wishes` è non
vuoto; non introdurre proprietà wire aggiuntive.

L'handler invia direttamente dopo l'analisi, senza outbox persistita e senza
garanzia di recupero automatico. Il fatto confermato rimane conservato anche
se l'analisi o l'invio falliscono. SantaClaus
usa peek-lock, valida il body e committa inbox + letterina prima di completare
il messaggio. Errore transiente non completa; messaggio invalido o conflitto
è osservabile e isolato nella dead-letter queue, con percorso operativo di
riesame/redrive senza inventare dati. Scadenza lock, crash e ritentativi
non duplicano effetti. Dimensioni del payload e limiti della coda sono
validati esplicitamente; contenuto troppo grande produce errore esplicito,
il fatto resta conservato e nulla viene troncato silenziosamente.

La demo usa risorse dedicate e vuote; non prevede il drenaggio di ingressi
precedenti. Il receiver corrente non consuma già Service Bus. Non modificare
la messaggistica Service Bus esistente di altri processi SantaClaus.
