# Transport Contract: CES to application CloudEvent

## Topology and configuration

```text
ChildrenIntegrationEvents INSERT
  -> SQL CES
  -> source Event Hub children-letter-submitted-v1
  -> children-streaming-adapter
  -> target Event Hub children-letters
  -> unchanged SantaClaus receiver (out of scope)
```

Il source hub è reale, già predisposto, non un emulatore CES.
Il target live deve essere quello configurato dal consumer esistente.
Source e target non possono coincidere (validare namespace + hub).
Consumer group source `children-streaming-adapter`; checkpoint container
`children-streaming-adapter-checkpoints`, distinti dal probe e da SantaClaus.
Identità adapter: source Receiver, target Sender e Blob Data Contributor
sul solo container di ownership/checkpoint.

Configurazione `Children:StreamingAdapter`: source namespace/hub/group,
target namespace/hub, checkpoint URI, limiti di buffer/reassembly e retry.
Opzioni validate all'avvio; nessun fallback implicito, no credenziali SQL
o modello AI nell'adapter. Target producer SDK ammesso solo qui e nei test.

## Source wire

Native CES CloudEvent `type=com.microsoft.SQL.CES.DML.V1`,
operation `INS`, JSON. Verificare source/table `dbo.ChildrenIntegrationEvents`
nel database configurato. Ricostruire `data` attraverso logicalid,
segmentindex e finalsegment; poi decodificare `eventrow.current`
ed estrarre PayloadJson.

Verificare consistenza tra riga e payload: EventId, LetterId, RequestId,
EventType, UTC e trace. Accettare V2 conforme al contratto pubblico.
Se la tabella contiene eventi legacy V1, il cutover deve escluderli
dal nuovo stream operativo o predisporre una gestione storica approvata:
non tradurli implicitamente in V2 e non ignorarli come successi.

Il reassembler esistente è test-side e V1-specifico: la sua estrazione
non autorizza a riusare la vecchia validazione V1 per V2.

## Target wire

Inviare i byte UTF-8 di PayloadJson originali, senza wrapping aggiuntivo,
nuovi ID, normalizzazione JSON, nuovo timestamp o rianalisi.
Partition key target LetterId coerente con il producer precedente.
Verificare batch capacity prima del send; payload incompatibile/oversize
è errore esplicito, non troncamento o dropping.

## Delivery and checkpoint

- Almeno una volta: SQL CES e bridge non offrono exactly-once.
- Dopo send confermato, segnare i segmenti coinvolti come inoltrati.
- Checkpoint per partizione solo sul prefisso contiguo risolto; mai oltre
  un logical message incompleto o un send non confermato.
- Crash dopo send prima del checkpoint può duplicare lo stesso EventId.
- Partizione persa o restart: ripartire dal checkpoint sicuro; i buffer
  volatili non sono una fonte durevole.
- Duplicati di segmento identici sono tollerati; dati conflittuali,
  gruppi incompleti oltre il limite e poison bloccano con codice diagnostico
  safe, senza checkpoint oltre il blocco.
- Non associare automaticamente ordinalità logica a singola partizione:
  verificare distribuzione reale dei segmenti prima del rilascio.
  Se il deployment non consente recovery/reassembly corretto con ownership
  adottata, il gate live fallisce; niente perdita come fallback.

Bounded buffer: limiti iniziali 128 gruppi incompleti per ownership,
16 MiB di dati ricostruiti totali, timeout reassembly 120 s.
Sono guardrail operativi validati, non garanzie di delivery entro 120 s.
Rimuovere entry completate solo quando il prefisso checkpoint è sicuro;
il dedup durable degli eventi business rimane del consumer.

## Recovery scope

Retention source/target e spazio log SQL devono coprire l'interruzione
prevista. Oltre retention non si promette recupero automatico.
Monitorare incomplete groups, checkpoint lag, forwarding failures e CES log
growth senza leggere testo/email. Nessun replay storico, reset di checkpoint
o fault injection su risorse condivise senza approvazione.
