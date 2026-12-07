# Implementation Plan: Receive Children Letter Submission Events

**Branch**: `feature/santaclaus-manage-integrationevent` | **Date**: 2026-12-07 | **Spec**: [spec.md](spec.md)

**Input**: [Feature specification](spec.md)

## Summary

Receive the existing Children V3 Muflone event through an opt-in SantaClaus
Service Bus route. Add the scoped
`ChildrenLetterSubmittedIntegrationEventHandler` in SantaClaus WebApi's `Acl`,
implementing Muflone's `IntegrationEventHandlerAsync<T>` contract. Use
`Muflone.Transport.Azure`'s `IntegrationEventConsumerBase<T>` and package
consumer starter for subscription and settlement; adapt each message into a
DI scope so the requested handler remains scoped. Do not use the stock
`AddIntegrationEventHandler<T>()` subscriber path, a direct Azure SDK receiver,
or an app-owned broker callback. The handler adapts the typed event to the
existing SantaClaus receipt transaction.

## Technical Context

**Language/Version**: C#, ASP.NET Core on .NET 11.0; SDK 11.0.100.

**Primary Dependencies**: Centrally pinned `Muflone` 10.2.2 and
`Muflone.Transport.Azure` 10.0.0, plus the independent
`Pirloverflow.SaaS.Children.MufloneIntegrationEvents` contract. The new
application path uses Muflone APIs only; Azure SDK types are not added to the
handler or its wiring. A fixed-type Muflone serializer ignores CLR type
metadata and constructs only the known Children aggregate ID.

**Storage**: Existing SQL Server 2025 and EF Core, SantaClaus-owned `dbo` tables
and `SantaClausDbContext` in Infrastructure. Existing centralized migrations
remain authoritative; no schema change.

**Testing**: xUnit contract/architecture tests and opt-in integration tests on
isolated Service Bus and real SQL Server 2025. Use the pinned publisher/serializer
and inspect settled messages and receipt state, not only handler calls.

**Target Platform**: Existing SantaClaus ASP.NET Core host, standalone or
through the Aspire AppHost. Muflone binds to the publisher's topic and
creates or checks a dedicated subscription derived from SantaClaus's client ID.

**Project Type**: Event-driven intake in the existing SantaClaus WebApi.

**Performance Goals**: No new latency SLA. Validate the 10-submission and
10-replay acceptance run. Keep Muflone's default single-delivery concurrency;
Children's existing 200 KiB publish limit is unchanged.

**Constraints**: Muflone owns subscription and settlement. Its consumer
abandons a failed message while `DeliveryCount <= 3` and dead-letters it on a
later delivery; this policy is package-defined and does not attach a
dead-letter reason. Keep failures redacted and complete only after commit or
unchanged replay. Use the same `Muflone:ServiceBus` configuration shape as
Children, with a SantaClaus client ID and separate consumer credentials.
Keep legacy defaults unchanged. The package consumer currently has no-op
`StopAsync`/`DisposeAsync`; note this lifecycle limitation and require
operational validation before production activation.

**Scale/Scope**: One inbound contract and one dedicated subscription. No
Children publisher changes, UI, gift production, or new persistence.

## Constitution Check

*GATE: Module ownership and persistence checks pass. Production activation
remains blocked on live broker and SQL validation; no requirement is waived.*

| Gate | Design evidence |
| --- | --- |
| I-II: Business ownership | Children remains the publisher; SantaClaus maps and records the receipt locally. No new reading or gift-production behavior. |
| III: Integration isolation and duplicate delivery | WebApi references only the independent Muflone contract, not Children implementation projects. The existing inbox prevents duplicate effects; package settlement is covered by targeted tests and still needs live verification. |
| DB-001 through DB-007: Persistence ownership and migration | Existing EF Core SQL Server 2025 store, `dbo` ownership, and centralized migrations are unchanged. No shared context, new schema, or event-history mutation. |
| DB-008 through DB-009: Configuration and testing | Protected configuration, separate runtime and migration credentials, and real SQL Server 2025 for transaction and replay verification. |

## Project Structure

### Documentation (this feature)

```text
specs/006-receive-letter-event/
  plan.md
  research.md
  data-model.md
  contracts/children-letter-submitted.md
  quickstart.md
```

### Source Code (repository root)

```text
src/
  Contracts/Pirloverflow.SaaS.Children.MufloneIntegrationEvents/  # existing
  Pirloverflow.SaaS.AppHost/apphost.cs
  SantaClaus/
    Pirloverflow.SaaS.SantaClaus.WebApi/
      Acl/ChildrenLetterSubmittedIntegrationEventHandler.cs
      Acl/ChildrenLetterSubmittedIntegrationEventConsumer.cs
      Acl/ChildrenMufloneEventSerializer.cs
      Program.cs                   # DI composition and route selection
    Pirloverflow.SaaS.SantaClaus.Infrastructure/
      Configuration/               # opt-in route validation
      InfrastructureHelper.cs      # select or suppress legacy intake registration
    Pirloverflow.SaaS.SantaClaus.Application/Intake/  # existing use case
tests/SantaClaus/
  Pirloverflow.SaaS.SantaClaus.ContractTests/
  Pirloverflow.SaaS.SantaClaus.IntegrationTests/
```

**Structure Decision**: Keep event mapping at the WebApi boundary. Muflone owns
the receive pipeline; do not reuse or extend the legacy receiver for this
route. The handler is scoped and resolved by a package-handler adapter inside
an async DI scope. Do not call `AddIntegrationEventHandler<T>()`: its stock
subscriber completes messages after swallowed failures and could compete with
the package consumer. Select one intake path, preserve legacy behavior, and
derive readiness from successful package consumer startup. Infrastructure
does not depend on WebApi.

## Implementation and Verification Sequence

1. Register the shared contract reference, `Muflone.Transport.Azure`, fixed-type
   serializer, and scoped handler in WebApi. The consumer base dispatches via
   the typed Muflone handler interface and package starter.
2. Adapt the validated event to `ReceiveLetterHandler` using the existing
   registration hash and a canonical event hash. Preserve V3 identity and
   event type in existing receipt records; do not change schema.
3. Make the package route opt-in and exclusive. Forward the same Service Bus
   environment keys used for Children, with SantaClaus-specific credentials and
   client ID. Leave legacy modes, topic routing and the Children publisher unchanged.
4. Validate normal startup, wire compatibility, receipt integrity, replay and
   failure outcomes. Record package retry/dead-letter and lifecycle
   limitations; keep the route disabled until live broker and SQL validation passes.
