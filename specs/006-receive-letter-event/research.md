# Research: Receive Children Letter Submission Events

## R1. Use the Muflone package consumer path

**Decision**: Implement
`ChildrenLetterSubmittedIntegrationEventHandler` as
`IntegrationEventHandlerAsync<ChildrenLetterSubmittedIntegrationEvent>` from
Muflone 10.2.2 and register it as a scoped DI service. Use
`IntegrationEventConsumerBase<T>` from `Muflone.Transport.Azure` 10.0.0 with
`AddMufloneTransportAzure(...)` and the package's `AzureBrokerStarter`. A
typed handler adapter opens an async DI scope per event and invokes the
requested handler through Muflone's handler interface. Do not call
`AddIntegrationEventHandler<T>()` for this path.

**Rationale**: The stock `AzureServiceBusSubscriber` path catches dispatch and
deserialization failures before completing the message, so a handler exception
does not provide redelivery. The package consumer base instead completes
after a successful typed handler call, abandons failures while delivery count
is at most 3, and dead-letters after that. This is the package-only route
requested by the user; no application-level Azure SDK receiver or settlement
callback is added. The standard starter also registers a stock subscriber,
but without static handler registration it has no Children event handler and
does not compete with the dedicated consumer.

**Limitations**: Retry count is fixed by the package, and its dead-letter call
does not include a reason. `ConsumerBase<T>.StopAsync` and `DisposeAsync` are
no-ops; it also constructs its own Service Bus client and synchronously checks
topic existence. Topic creation therefore needs management permissions at
startup, and shutdown/resource cleanup must be validated before production
activation. These limitations are recorded rather than hidden.

**Alternatives considered**: A direct Azure SDK receiver, custom subscriber,
or custom settlement callback remains out of scope. The stock
`AddIntegrationEventHandler<T>()` subscriber is avoided because it can
complete failed deliveries.

## R2. Keep the existing Muflone wire contract

**Decision**: Subscribe to the existing Muflone V3 contract and validate the
typed event's version, identities, submission time and registration data
before mapping it to local intake. Supply the package consumer with an
`ISerializer` configured for `TypeNameHandling.None` and ignored metadata
properties. Its `IDomainId` converter constructs only
`ChildrenLetterIntegrationId`; the publisher's `$type` metadata is never used
to activate arbitrary CLR types. No app-owned broker decoder is added.

**Rationale**: The existing publisher calls `IEventBus.PublishAsync` with the
Muflone event. The pinned Azure sender supplies message/correlation identifiers
and the `EventName` application property, not a `Subject` or `ContentType`.
The default Muflone serializer emits CLR metadata (`TypeNameHandling.Objects`).
The package consumer accepts an `ISerializer` directly, unlike the default
hosted handler subscriber. A contract test serializes through the pinned
publisher serializer, substitutes an unapproved root `$type`, and verifies
that the fixed-type deserializer still returns the shared event and known
aggregate-ID type. Rejections are surfaced with safe error codes. Verify the
same behavior in an isolated live broker run.

**Alternatives considered**: Treating the body as a CloudEvent rejects the
publisher's format. Relying on the default deserializer or only limiting topic
writers does not prove rejection of unsafe type metadata. Replacing the
publisher wire format or adding a parallel decoder is out of scope.

## R3. Use the existing SantaClaus receipt transaction and identity rules

**Decision**: Map the validated event to `ReceivedRegistration` and invoke
the scoped `ReceiveLetterHandler`. Reuse the existing canonical registration
hash and calculate a canonical Muflone event hash from source event identity,
timestamp, type and normalized registration. Exclude raw wire metadata and
broker delivery details. Store the supplied registration version and event
type in existing receipt fields, preserving CloudEvent V2/V3 values without a
schema change. Translate a conflict to a safe handler failure. Only new or
unchanged receipts return normally.

**Rationale**: `LetterCaseStore` commits inbox, letter, wishes, and existing
intake side effects in a serializable transaction. It already distinguishes
exact event replay from event-identity conflicts; it also checks the
registration hash when a distinct event uses an existing letter identity.
The receipt model already has registration-version and event-type fields;
using those fields preserves the V3 contract rather than writing V3
submissions as V2. Muflone retries handler failures under its fixed policy,
so the handler emits safe error codes and does not expose exception details
containing submission data.

**Alternatives considered**: Hashing raw JSON would make metadata and property
order affect identity. A new inbox or separate pre-commit acknowledgment would
duplicate state or introduce loss. Changing historical data, database schema,
or business workflow is outside the feature.

## R4. Select the new intake route explicitly

**Decision**: Add an opt-in `MufloneServiceBus` intake mode. The current
AppHost runs Children only by default. Add the SantaClaus WebApi when
`SantaClaus:Intake:Transport` explicitly selects the route, and forward the
existing SQL runtime connection and SantaClaus-specific
`SantaClaus:Muflone:ServiceBus:{Enabled,ConnectionString,ClientId}` settings
under the same `Muflone__ServiceBus__*` environment keys Children uses.
Use a separate consumer credential and a distinct, stable client ID such
as `santaclaus`. Do not restore the removed AppHost topology or configuration.
Leave standalone Event Hubs and legacy CloudEvent queue modes unchanged.

**Rationale**: The pinned `ServiceBusSenderFactory` creates a sender from the
runtime event type's short name, without creating a topic. Muflone's Azure
subscriber checks or creates the topic and `<ClientId>-subscription` on
startup via package administration APIs. The pinned startup therefore needs
management permission; a listen-only credential or pre-provisioned entities
alone are not a verified substitute. Scope consumer permissions to dedicated
resources and verify them in the package gate.

**Alternatives considered**: Substituting the queue name alone does not make
the wire or topology compatible. Running legacy and new receivers concurrently
changes intake configuration and is not required by this feature.
