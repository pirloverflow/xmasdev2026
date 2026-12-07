# Quickstart: Validate SantaClaus Letter Intake

The Muflone route is opt-in. It uses the pinned
`Muflone.Transport.Azure` consumer API; it does not add an application-level
Azure SDK receiver or change Children publication.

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

The AppHost adds `santaclaus-webapi` only when the explicit intake selector is
set. Example non-secret selectors:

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
`$type` metadata, scoped handler mapping, V3 receipt metadata, and safe failure
signals. They do not prove broker settlement or SQL commit behavior.

## Isolated live acceptance

No live Muflone broker/SQL integration test is included yet. Before enabling
the route outside tests, use the existing Children Muflone publisher and
synthetic submissions against the isolated resources above. Observe the
broker and SQL receipt state; do not treat handler-only tests as proof of
settlement.

| Exercise | Expected |
| --- | --- |
| Deliver 10 valid V3 submissions with ordered wishes and optional quantity wording | 10 receipts with matching identities, UTC times, letter text and wishes; completion follows commit. |
| Redeliver all 10 unchanged | Still 10 receipts and unchanged original records. |
| Deliver malformed/unsupported events or changed content under an existing identity | No receipt changes; safe error codes are logged; Muflone dead-letters after its package retry count. |
| Simulate a transient SQL failure and recover before package retries are exhausted | No completion while the transaction fails; redelivery records exactly one receipt. |
| Select legacy Event Hubs and CloudEvent Service Bus modes separately | Each continues to resolve only its original receiver path. |

Muflone abandons failed deliveries while `DeliveryCount <= 3` and dead-letters
on a later delivery; this policy is fixed in the pinned package and the
dead-letter has no reason. The package consumer also has no-op stop/dispose
methods. Verify these operational constraints during the live run.

See the [inbound contract](contracts/children-letter-submitted.md) for
settlement behavior and the [data model](data-model.md) for receipt identity.
