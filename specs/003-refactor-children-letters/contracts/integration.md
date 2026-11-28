# Integration Contract: ChildrenLetterSubmittedV2

Contratto autorevole invariato:
`src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\ChildrenLetterSubmittedV2.cs`.
Serializer esistente:
`src\Children\Pirloverflow.SaaS.Children.Infrastructure\Serialization\ChildrenIntegrationEventSerializer.cs`.

## Application CloudEvent

| Campo wire | Vincolo |
|------------|---------|
| specversion | `1.0` |
| id | EventId non vuoto, unico e immutabile. |
| source | `urn:pirloverflow:saas:children` |
| type | `children.letter-submitted.v2` |
| subject | `letters/{LetterId:D}` |
| time | OccurredAtUtc UTC della registrazione dell'evento pubblico. |
| datacontenttype | `application/json` |
| correlationid | Data.LetterId |
| causationid | Data.RequestId, non DomainEventId. |
| traceparent / tracestate | Opzionali, contesto W3C valido. |
| data | ChildrenRegistrationV2 con nomi JSON camelCase. |

`data`: letterId, requestId, childReference UUID non vuoti;
seasonYear 1-9999; childName/childEmail/originalText originali;
wishes array non vuoto.
Wish: wishId UUID distinto, ordinal contiguo 1..N, originalText non blank
verbatim e originalQuantityText nullable. Nessun campo AI/decisione aggiuntivo.

SchemaVersion 2 è proprietà del record; non aggiungere una nuova proprietà
wire `schemaVersion` al CloudEvent serializzato: il parser attuale rifiuta
proprietà non previste. Identità e byte UTF-8 restano invariati nei retry.

## Production and propagation

Solo T3 dopo analisi valida non vuota crea il record pubblico.
No-wishes, provider failure e rollback non generano eventi pubblici.
EventId è pianificato nel job, non ricreato dal serializer o dall'adapter.
Una rielaborazione trova la conclusione già registrata e non richiama AI.

`PayloadJson` conserva l'intero CloudEvent applicativo (massimo 128 KiB UTF-8).
CES lo inserisce nella riga del suo envelope esterno; quel messaggio non
è direttamente questo contratto. [streaming-adapter.md](streaming-adapter.md)
definisce come il target hub riceve il payload originale.

La compatibilità viene verificata con fixture wire V2 e un destinatario di
prova indipendente. Non importare implementazioni SantaClaus in Children.
La deduplicazione nel bounded context SantaClaus è già implementata ed
è una dipendenza, non lavoro da rifare qui.
