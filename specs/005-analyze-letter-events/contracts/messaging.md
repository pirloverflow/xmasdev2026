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

Il produttore pubblica `ChildrenLetterSubmittedIntegrationEvent` tramite
`IEventBus` e il transport Azure Muflone. Il sender predefinito usa come
nome dell'entità Service Bus il nome del tipo
`ChildrenLetterSubmittedIntegrationEvent`; l'entità deve essere predisposta
prima dell'invio. Il messaggio usa la serializzazione JSON Muflone, non un
CloudEvent, e ha `MessageId` uguale all'identità del fatto.
Il tipo condiviso è in `src\Contracts\Pirloverflow.SaaS.Children.MufloneIntegrationEvents\`
e riutilizza i dati V3 del contratto indipendente. Ogni `wishId` è derivato
deterministicamente da `EventId` e dall'ordinale. Il `time` è la data UTC
di registrazione del fatto. Analisi ripetute non garantiscono lo stesso
payload: un'eventuale differenza viene trattata come conflitto dal destinatario.

L'evento contiene `OccurredAtUtc` e `Data` con `LetterId`, `RequestId`,
`ChildReference`, `ChildName`, `ChildEmail`, `OriginalText` e `Wishes`.
Ogni desiderio ha `WishId` distinto, `Ordinal` contiguo da 1,
`OriginalText` verbatim e `OriginalQuantityText` nullable. `Wishes` non è
vuoto. Il serializer Muflone include metadati di tipo e proprietà dell'evento.
Prima di usare il deserializer Muflone su messaggi non fidati occorre
valutare e mitigare il suo uso di `TypeNameHandling.Objects`.

L'handler invia direttamente dopo l'analisi, senza outbox persistita e senza
garanzia di recupero automatico. Il fatto confermato rimane conservato anche
se l'analisi o l'invio falliscono. Il futuro handler SantaClaus
deve usare peek-lock, validare il body e committare inbox + letterina prima di completare
il messaggio. Errore transiente non completa; messaggio invalido o conflitto
è osservabile e isolato nella dead-letter queue, con percorso operativo di
riesame/redrive senza inventare dati. Scadenza lock, crash e ritentativi
non duplicano effetti. Dimensioni del payload e limiti della coda sono
validati esplicitamente; contenuto troppo grande produce errore esplicito,
il fatto resta conservato e nulla viene troncato silenziosamente.

La demo usa risorse dedicate e vuote; non prevede il drenaggio di ingressi
precedenti. Il consumer SantaClaus attuale non è compatibile con questo
messaggio e sarà sostituito da un `IntegrationEventHandlerAsync` Muflone.
Non modificare la messaggistica Service Bus di altri processi SantaClaus.
