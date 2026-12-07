# Contratto HTTP: invio

`POST /api/letters`, anonimo, `application/json`, header `Idempotency-Key`
UUID non vuoto. Body: `childName`, `childEmail`, `text` come nel contratto
esistente [003](..\..\003-refactor-children-letters\contracts\http.md).
Nome e testo non vuoti, email valida, dimensione massima richiesta 128 KiB;
non troncare o alterare gli originali.

`201` su registrazione durevole; receipt:
`requestId`, `letterId`, `submittedAt`, `status: submitted`. `submitted`
non significa analisi conclusa o ricezione. La chiave correla l'invio,
ma un retry anche identico MAY creare un fatto distinto; non sono richiesti
`200` sul retry o `409` per la stessa chiave con dati diversi.
`400` per validazione, `413` per limite, `415` per media type.
`503` distingue rollback noto (`notRegistered`) da commit non verificabile
(`unknown`, con avviso che un retry può creare un duplicato). Errori inattesi rimangono
espliciti e non rivelano testo, email, credenziali o eccezioni interne.

La route strutturata dismessa resta `410` secondo il contratto precedente.
Non viene introdotto un endpoint pubblico di stato dell'analisi.
