# Research: SantaClaus Azure Transport Registration

## Package and ownership

**Decision**: Put the direct `Muflone.Transport.Azure` reference and `AddMufloneTransportAzure(new AzureServiceBusConfiguration(...))` call in SantaClaus Infrastructure, using the existing centrally pinned version. Leave the ACL's `Muflone` handler registration unchanged.

**Rationale**: [Children's Infrastructure registration](../../src/Children/Pirloverflow.SaaS.Children.Infrastructure/InfrastructureHelper.cs) already uses this package API and passes the connection string, an empty default entity name, and client ID. [SantaClaus's ACL registration](../../src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Acl/ChildrenLetterSubmittedIntegrationEventRegistration.cs) already uses the same API. The required behavior is a change of ownership, with no API change or new dependency version.

**Alternatives considered**: Keeping a direct WebApi package reference, adding a second registration, or adding a direct SDK receiver would defeat the requested ownership or create a competing consumer. Sharing Children Infrastructure would violate module isolation.

## Route selection and validation

**Decision**: Use the existing `MufloneServiceBus` branch in SantaClaus Infrastructure. Validate `Enabled`, `ConnectionString`, and `ClientId` before invoking package registration. Keep the existing `SantaClausOptionsValidator`, including its rejection of an enabled Muflone flag on a legacy route.

**Rationale**: [SantaClaus Infrastructure](../../src/SantaClaus/Pirloverflow.SaaS.SantaClaus.Infrastructure/InfrastructureHelper.cs) already chooses the two legacy receivers and leaves the Muflone route to the ACL. The host supplies the same settings in either standalone or AppHost execution. The explicit selector prevents duplicate receivers, and validation before registration prevents a partially configured subscriber.

**Alternatives considered**: Gating only on `Enabled`, falling back to Event Hubs on bad Muflone settings, and adding new AppHost parameters were rejected because they change route selection or hide invalid configuration.

## Runtime evidence and inherited limits

**Decision**: Keep the current `AddIntegrationEventHandler<T>()` path and distinguish wiring verification from hosted delivery and release acceptance. Use synthetic submissions in an isolated broker and existing SantaClaus SQL store.

**Rationale**: The existing direct serializer/handler tests bypass hosted dispatch. Earlier investigation found that DI registration of the custom serializer does not by itself select it in the hosted subscriber, and that callback failures may not propagate to broker settlement. Feature 006's [inbound contract](../006-receive-letter-event/contracts/children-letter-submitted.md) describes an older consumer adapter, not the current registration. The existing [health check](../../src/SantaClaus/Pirloverflow.SaaS.SantaClaus.WebApi/Health/ChildrenIntakeHealthCheck.cs) requires `IChildrenIntakeStatus`, which the legacy receiver branches supply but the Muflone branch does not. Moving the package registration alone does not resolve these issues.

**Alternatives considered**: Restoring the former adapter would reverse the requested handler-registration design. Treating a successful build, direct handler invocation, or an artificial healthy status as broker readiness would not verify the specified startup and delivery behavior.
