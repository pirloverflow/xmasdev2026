# Data Model: Receive Children Letter Submission Events

## Incoming submission

The independent `ChildrenLetterSubmittedIntegrationEvent` has an event
identity (`MessageId`), UTC submission time (`OccurredAtUtc`), V3 version,
letter identifier and request/correlation identity. Its `Data` carries
`LetterId`, `RequestId`, `ChildReference`, `ChildName`, `ChildEmail`,
`OriginalText`, and ordered `Wishes`. Each wish has `WishId`, `Ordinal`,
`OriginalText`, and nullable `OriginalQuantityText`. These are source facts;
receipt does not regenerate identities or interpret quantities.

## SantaClaus receipt

The adapter maps the event to `ReceivedRegistration`: source event and request
IDs, original submission time, receiver time, letter/child fields, and a list
of `ReceivedWish`. The typed Muflone handler does not receive broker context;
leave optional broker provenance fields absent rather than inventing values.
Keep provenance separate from semantic hashes, and preserve the existing
Children source identity and store schema.

| Existing record | Role |
| --- | --- |
| Inbox | One key per `(Children source, event ID)`. Canonical payload hash distinguishes unchanged redelivery from a conflict. |
| Received letter | Keyed by letter ID. Registration hash distinguishes the same registration from reuse of the ID with different contents. |
| Received wish | Linked to its owning letter, preserving source wish ID, ordinal and wording. |

Reuse the existing V3 canonical representation and hashing rules, including
normalization to ordinal order. Do not hash the raw Muflone JSON, broker
sequence number, delivery attempt, or `$type` metadata. Keep existing stored
hashes and legacy V2 canonicalization intact.

## Validation and outcomes

- Require V3, nonempty GUID identities, consistent typed event identities,
  an explicit UTC submission time, valid existing intake text/contact
  invariants, and at least one wish with unique nonempty IDs and contiguous
  ordinals beginning at 1. Preserve optional quantity wording verbatim.
- A valid new event records the letter, wishes, and inbox entry in the
  existing intake transaction. An unchanged replay leaves the letter
  unchanged. A distinct event for the same unchanged letter may record only
  its inbox entry, consistent with existing intake.
- Conflicts and invalid events do not create or modify a receipt. A failed
  transaction does not permit completion; retry rechecks the same identities.
- No new aggregate, schema, migration, or cross-module foreign key.
