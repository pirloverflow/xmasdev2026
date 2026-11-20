# ChildrenLetterSubmittedV1

## Ownership e significato

Produttore: Children. Consumer di business previsto: SantaClaus, fuori
ambito di questa implementazione. Il contratto risiede in
`src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents`, dipende solo
da librerie base .NET e non esporta aggregate, eventi Muflone o tipi EF.

L'evento dichiara che la letterina e' stata registrata, non interpretata,
approvata, prodotta o consegnata. Il consumer puo' leggerla dal messaggio
e costruire il proprio stato senza interrogare Children.

Schema: [integration-event.schema.json](integration-event.schema.json).
Campi in camelCase, istanti UTC con sette cifre frazionarie e suffisso `Z`,
UUID in formato `D`. Il formato temporale fisso rende deterministica
la lunghezza dei metadati ai fini del limite di trasporto.

## Envelope e trasporto

| Elemento | Valore/regola |
|----------|---------------|
| Topic | `children-letter-submitted-v1` |
| Subscription locale di prova | `children-probe`, esistente prima del primo invio |
| Subject | `children.letter-submitted.v1` |
| ContentType | `application/json` |
| MessageId | EventId; stabile fra retry e riconsegne |
| CorrelationId AMQP | LetterId |
| eventId | UUID assegnato una sola volta |
| type / schemaVersion | `children.letter-submitted.v1` / 1 |
| occurredAt | SubmittedAt originale, invariato |
| letterId / correlationId | Identificatore stabile della letterina, stesso valore |
| requestId / causationId | Idempotency-Key dell'invio, stesso valore |
| data.childName | Nome fittizio necessario per leggere la letterina nel suo contesto |
| data.childEmail | Recapito sintetico originariamente incluso nella letterina; nessun invio email |
| data.originalText | Testo completo originale necessario alla lettura |

Massimo 131072 byte per il corpo JSON UTF-8 completo. L'envelope viene
serializzato una sola volta prima del commit e salvato senza modificarlo.
Nessun trimming, troncamento o riferimento a contenuto da recuperare
tramite API/tabelle Children.

Le application properties contengono solo trace context W3C validato:
`traceparent` e, se presente, `tracestate`. Nessun header arbitrario,
nome, email o testo in proprieta', Subject o diagnostica.
Un retry conserva l'EventId e il corpo; il singolo tentativo di invio
puo' generare uno span collegato al contesto originale persistito.

## Durabilita e consegna

- Letterina, richiesta, evento e delivery Pending sono nello stesso commit SQL.
- Soltanto dopo il commit il dispatcher puo' pubblicare il record evento.
- L'ack del broker precede il marcatore Published. Un crash fra i due puo'
  riconsegnare lo stesso evento: at-least-once, non exactly-once.
- Un consumer identifica i duplicati tramite EventId e rende atomici
  registrazione dell'EventId ricevuto ed effetti sulla propria persistenza.
- Il probe di test deve dimostrare due consegne dello stesso EventId ma
  un solo effetto logico, senza creare un modulo SantaClaus.
- Guasti di connessione/configurazione restano tecnici, sono visibili
  e non autorizzano rifiuto dei desideri o annullamento della letterina.

Il broker non e' il registro storico. Un riavvio dell'emulatore non
certifica la durabilita di un servizio gestito: i test di recupero outbox
interrompono la connettivita prima dell'ack o mantengono lo stato broker.
La perdita dei dati di un emulatore dopo un ack non equivale a una normale
interruzione di consegna e non deve essere presentata come tale.

## Compatibilita

Versione 1 chiusa secondo lo schema: i consumer devono poter rifiutare
messaggi non conformi con un errore tecnico esplicito. Cambiamenti al
significato o alla forma richiedono una nuova versione del contratto,
senza reinterpretare eventi storici. Non includere interpretazioni AI,
stati di produzione o decisioni di Babbo Natale.

## Esempio sintetico

```json
{
  "eventId": "7ef69445-a272-4373-aacd-d52da1aa2c96",
  "type": "children.letter-submitted.v1",
  "schemaVersion": 1,
  "occurredAt": "2026-11-10T21:00:00.0000000Z",
  "letterId": "ad86e507-4640-4b17-9ca4-ea901c601db7",
  "requestId": "2c052476-3cfa-49e1-9e90-d32e7380412a",
  "correlationId": "ad86e507-4640-4b17-9ca4-ea901c601db7",
  "causationId": "2c052476-3cfa-49e1-9e90-d32e7380412a",
  "data": {
    "childName": "Bambino Demo",
    "childEmail": "bambino@example.invalid",
    "originalText": "Caro Babbo Natale, vorrei un trenino di fantasia."
  }
}
```
