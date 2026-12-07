# Quickstart: Validate SantaClaus Letter Intake

The Muflone route is opt-in. SantaClaus Infrastructure owns and registers the
pinned `Muflone.Transport.Azure` package. The SantaClaus WebApi ACL registers
`ChildrenLetterSubmittedIntegrationEventHandler` through Muflone's
`AddIntegrationEventHandler` API. This does not add an application-level Azure
SDK receiver or change Children publication.

## Prerequisites and setup

- .NET SDK 11.0.100 and restored repository dependencies.
- An isolated SQL Server 2025 database with the existing SantaClaus
  migrations applied. Keep runtime and migration credentials separate.
- An isolated Service Bus namespace and a separate SantaClaus consumer
  credential. Muflone creates or checks the event topic and
  `<ClientId>-subscription` during startup, so the credential needs the
  package's topic-management permissions. Use a SantaClaus client ID such as
  `santaclaus`; do not share the Children publisher credential.
- For AppHost, set protected AppHost configuration for
  `ConnectionStrings:SqlServer`,
  `ConnectionStrings:ChildrenMufloneServiceBus` (Children publisher), and
  `ConnectionStrings:SantaClausMufloneServiceBus` (SantaClaus consumer).
  Configure `SantaClaus:Intake:Transport=MufloneServiceBus` and
  `SantaClaus:Muflone:ServiceBus:Enabled=true`; the client ID defaults to
  `santaclaus` but can be overridden with
  `SantaClaus:Muflone:ServiceBus:ClientId`.

The AppHost always lists `santaclaus-webapi` in the dashboard. It starts
automatically only when `MufloneServiceBus` is selected; otherwise it stays
stopped until started manually. Before starting it, configure the usual
SantaClaus settings (identity, AI, and transport) for the WebApi process.
Example non-secret selectors for automatic startup:

```powershell
$env:SantaClaus__Intake__Transport = 'MufloneServiceBus'
$env:SantaClaus__Muflone__ServiceBus__Enabled = 'true'
$env:SantaClaus__Muflone__ServiceBus__ClientId = 'santaclaus'
aspire run --apphost 'src\Pirloverflow.SaaS.AppHost\apphost.cs'
```

For standalone SantaClaus WebApi, configure
`SantaClaus__Intake__Transport=MufloneServiceBus`,
`Muflone__ServiceBus__Enabled=true`,
`Muflone__ServiceBus__ClientId=santaclaus`, and protected
`Muflone__ServiceBus__ConnectionString`, plus the usual SQL and SantaClaus
settings. Missing or inconsistent route configuration must fail startup;
the host must not fall back to Event Hubs or the legacy CloudEvent queue.

## Automated checks

```powershell
dotnet build 'src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj'
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\Pirloverflow.SaaS.SantaClaus.ContractTests.csproj'
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.UnitTests\Pirloverflow.SaaS.SantaClaus.UnitTests.csproj'
```

The contract checks exercise the publisher's Muflone serializer, hostile
`$type` metadata, handler mapping, V3 receipt metadata, safe failure signals,
and package/handler registration. They do not prove that hosted dispatch uses
the configured serializer, how handler failures affect broker settlement, or
SQL commit behavior.

## Isolated live acceptance

No live Muflone broker/SQL integration test is included yet. Before enabling
the route outside tests, use the existing Children Muflone publisher and
synthetic submissions against the isolated resources above. Observe the
broker and SQL receipt state; do not treat handler-only tests as proof of
settlement.

| Exercise | Expected |
| --- | --- |
| Deliver 10 valid V3 submissions with ordered wishes and optional quantity wording | 10 receipts with matching identities, UTC times, letter text and wishes. Observe broker settlement relative to SQL commit. |
| Redeliver all 10 unchanged | Still 10 receipts and unchanged original records. |
| Deliver malformed/unsupported events or changed content under an existing identity | No receipt changes; determine from observed behavior whether failures are surfaced safely and delivery is retried or completed. |
| Simulate a transient SQL failure and recover after the first failed attempt | Verify that failure is not acknowledged prematurely and redelivery records exactly one receipt. |
| Select legacy Event Hubs and CloudEvent Service Bus modes separately | Each continues to resolve only its original receiver path. |

Do not assume the previous package-consumer retry and dead-letter policy applies
to the current `AddIntegrationEventHandler` subscriber. Observe hosted handler
failure behavior, serializer selection, broker settlement, and intake health
directly. Current Muflone registration does not provide the legacy
`IChildrenIntakeStatus` implementation required by the WebApi intake health
check; a healthy process or direct handler test is not proof of receiver
readiness. Do not treat the Muflone route as deployment-ready until these
runtime behaviors are resolved and verified.

See the current [SantaClaus intake startup contract](../007-register-santa-azure-transport/contracts/intake-startup.md)
for route selection and the [data model](data-model.md) for receipt identity.
