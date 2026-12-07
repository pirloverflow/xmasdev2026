# Inbound Contract: Children Letter Submitted

**Producer**: Children, using its existing Muflone Azure Service Bus publisher.

**Consumer**: SantaClaus WebApi, configured for `MufloneServiceBus`.

**Shared type**: `Pirloverflow.SaaS.Children.IntegrationEvents.ChildrenLetterSubmittedIntegrationEvent`,
from the independent `Pirloverflow.SaaS.Children.MufloneIntegrationEvents`
project. The published wire is UTF-8 Muflone JSON, not a CloudEvent. The
producer sends `EventName` with the event's full type name, `MessageId`, and
`CorrelationId`; `Subject` and `ContentType` are not required.
The sender uses the topic `ChildrenLetterSubmittedIntegrationEvent` (the
runtime type's short name). The receiver uses this topic, not the old
`children-letter-submitted` queue.

## Acceptance at the boundary

- Muflone owns topic subscription, wire deserialization, dispatch and
  settlement. `ChildrenLetterSubmittedIntegrationEventHandler` receives
  the typed event through scoped DI, not broker arguments or raw JSON.
- Validate the typed V3 `MessageId`, `OccurredAtUtc`, registration and
  correlation identities against the [data model](../data-model.md).
  Validate optional typed trace context before preserving it. Broker
  headers and wire metadata are not available for the handler to validate.
- Before activation, verify that Muflone restricts deserialization to
  the expected contract types and emits safe diagnostics for rejected
  inputs. Post-deserialization validation cannot provide this protection.

## Required delivery outcomes

Muflone's `IntegrationEventConsumerBase<T>` owns settlement. Its current
package policy abandons failures while delivery count is at most 3, then
dead-letters without a reason. The consumer logs safe handler error codes;
malformed JSON is rejected by the fixed-type serializer and is not written to
the SQL quarantine table.

| Delivery outcome | Receiver action |
| --- | --- |
| Valid new receipt committed | Complete after the intake transaction returns. |
| Unchanged replay | Complete after intake recognizes the replay. |
| Malformed, unsupported, or conflicting | Do not enter normal intake. Muflone retries failures under its package policy and then dead-letters; diagnostics contain only safe error codes, not the body, contact data, or raw exception text. |
| Temporary or unexpected failure | Do not complete; Muflone abandons through delivery count 3, then dead-letters. A transient failure after commit can redeliver and is recognized by the existing inbox. |
| Cancellation or lost lock | Do not report successful settlement. If redelivered after a commit, existing identity checks prevent a second receipt. |

Do not use the stock `AddIntegrationEventHandler<T>()` subscriber for this
route: it completes deliveries after swallowed callback failures. The consumer
uses `<ClientId>-subscription`; topic setup occurs through Muflone and needs
the package's management permissions. Keep publisher and consumer credentials
separate, and keep the route disabled until live Service Bus and SQL validation
is complete. The old CloudEvent queue and Event Hubs routes remain unchanged.
No new HTTP interface.
