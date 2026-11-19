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

## Contratto applicativo e trasporto CES

Il JSON schema descrive il contratto applicativo nella colonna pubblica
`PayloadJson`, non il body ricevuto direttamente da Event Hubs.
SQL Server Change Event Streaming genera un proprio envelope CloudEvents
intorno alla modifica della riga. Non esiste un publisher applicativo
che possa sostituire tale envelope con il DTO.

| Elemento | Valore/regola |
|----------|---------------|
| Event hub | `children-letter-submitted-v1`, namespace Azure reale Standard |
| Consumer group di prova | `children-probe`, dedicato; non una subscription Service Bus |
| Produttore tecnico | Motore Azure SQL Database tramite CES, non WebApi |
| Sorgente pubblica | INSERT su `saas.dbo.ChildrenIntegrationEvents` |
| Stream group | `children-letter-submitted-v1`, encoding JSON, partizionamento Table |
| Protocollo SQL -> hub | Kafka/TLS, destination type `AzureEventHubs`, endpoint pubblico porta 9093 |
| Envelope wire | CloudEvent `com.microsoft.SQL.CES.DML.V1`, operation `INS` |
| eventId | UUID assegnato una sola volta |
| type / schemaVersion | `children.letter-submitted.v1` / 1 |
| occurredAt | SubmittedAt originale, invariato |
| letterId / correlationId | Identificatore stabile della letterina, stesso valore |
| requestId / causationId | Idempotency-Key dell'invio, stesso valore |
| data.childName | Nome fittizio necessario per leggere la letterina nel suo contesto |
| data.childEmail | Recapito sintetico originariamente incluso nella letterina; nessun invio email |
| data.originalText | Testo completo originale necessario alla lettura |

Massimo 131072 byte per il JSON UTF-8 applicativo completo. L'envelope
applicativo viene serializzato una sola volta prima del commit e salvato
in `PayloadJson` senza modificarlo. Non e' il limite dell'envelope CES
o del singolo segmento trasmesso.
Nessun trimming, troncamento o riferimento a contenuto da recuperare
tramite API/tabelle Children.

TraceParent/TraceState della riga pubblica contengono soltanto contesto
W3C validato e limitato; CES non promette di trasformarli automaticamente
in application properties o span publisher. Nessun header arbitrario,
nome, email o testo nei metadati diagnostici.

### Decodifica del messaggio wire

1. Verificare versione/type CES, database/schema/tabella sorgenti e
   operation `INS`. UPD/DEL sulla tabella append-only sono un errore
   tecnico esplicito, non una nuova letterina.
2. Ricomporre eventuali segmenti per logicalid, segmentindex e finalsegment,
   tollerando duplicati e ordine di arrivo diverso. Un gruppo incompleto
   non produce un effetto applicativo e deve essere segnalato.
3. Decodificare `data` secondo il formato JSON nativo CES documentato;
   contiene `eventsource` ed `eventrow`. Nel formato documentato `data`
   ed `eventrow.current` possono essere documenti JSON rappresentati come
   stringhe: non deserializzare il body direttamente in ChildrenLetterSubmittedV1.
4. Estrarre `PayloadJson` dalla riga corrente e validarlo con lo schema
   applicativo; EventId/LetterId/RequestId devono coincidere con le
   corrispondenti colonne pubbliche. Non cercare tali dati via query Children.

L'`id` del CloudEvent identifica un messaggio di trasporto; `logicalid`
raggruppa segmenti. Nessuno dei due sostituisce l'EventId applicativo.
Il probe conserva la posizione iniziale per i test e puo' rileggere gli
stessi offset; non implementa checkpoint o proiezioni SantaClaus.
Il formato e i segmenti reali devono essere certificati da fixture CES,
non da un envelope costruito e pubblicato a mano nel test end-to-end.

## Durabilita e consegna

- Letterina, richiesta ed evento sono nello stesso commit EF su Azure SQL.
- CES deve essere configurato prima degli insert: non invia snapshot
  delle righe gia' presenti quando viene abilitato.
- Soltanto modifiche committate sono pubblicabili; rollback senza evento.
- CES gestisce avanzamento e retry dal transaction log: at-least-once,
  non exactly-once. Nessun lease o marcatore Published applicativo.
- Un consumer identifica i duplicati tramite EventId e rende atomici
  registrazione dell'EventId ricevuto ed effetti sulla propria persistenza.
- Il probe di test deve dimostrare due elaborazioni dello stesso EventId ma
  un solo effetto logico, senza creare un modulo SantaClaus.
- Guasti di connessione/configurazione restano tecnici, sono visibili
  e non autorizzano rifiuto dei desideri o annullamento della letterina.

Event Hubs non e' il registro storico: la retention e' finita.
Monitorare log SQL trattenuto durante guasti CES, errori e ricezione probe;
un consumer assente oltre retention richiede un backfill esplicito e non
ha recupero automatico garantito. Non disabilitare CES o ricreare lo stream
come tecnica di retry. La riga immutabile rimane il record applicativo;
il recupero oltre retention non introduce qui un nuovo publisher.

Il futuro worker di ricezione appartiene a SantaClaus e resta fuori scope,
compresi consumer group di business, checkpoint, deduplicazione durevole,
handler e proiezioni. Queste regole descrivono il confine che dovra'
rispettare, non una sua implementazione.

## Compatibilita

Versione 1 chiusa secondo lo schema: i consumer devono poter rifiutare
messaggi non conformi con un errore tecnico esplicito. Cambiamenti al
significato o alla forma richiedono una nuova versione del contratto,
senza reinterpretare eventi storici. Non includere interpretazioni AI,
stati di produzione o decisioni di Babbo Natale.

## Esempio sintetico del PayloadJson applicativo

Questo JSON e' il contenuto estratto dalla riga nel CloudEvent CES,
non l'intero body wire Event Hubs.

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

## Riferimento wire

Formato nativo, schema dati e segmentazione sono definiti da Microsoft:
https://learn.microsoft.com/sql/relational-databases/track-changes/change-event-streaming/message-format?view=sql-server-ver17
Il contratto non impone valori custom a id/type/source del CloudEvent CES.
