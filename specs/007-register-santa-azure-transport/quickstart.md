# Quickstart: Verify SantaClaus Transport Registration

Run the following after implementation, from the repository root in PowerShell.
The first group needs the pinned SDK and restored dependencies; no external
services are needed for unit and contract tests.

```powershell
dotnet build 'src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj'
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.UnitTests\Pirloverflow.SaaS.SantaClaus.UnitTests.csproj'
dotnet test 'tests\SantaClaus\Pirloverflow.SaaS.SantaClaus.ContractTests\Pirloverflow.SaaS.SantaClaus.ContractTests.csproj'
```

Expect one transport registration on the selected Muflone path, none on the
legacy paths, and connection-free coverage of the invalid configuration
cases in the [startup contract](./contracts/intake-startup.md).

The Aspire AppHost starts `santaclaus-webapi` automatically with its other
resources. Configure SantaClaus identity, AI, SQL, and the desired intake
transport before running it; selecting Muflone controls the intake route, not
whether the WebApi starts.

## Isolated live acceptance

Use a dedicated Service Bus namespace, separate protected publisher and
subscriber credentials (including the package's required subscription
permissions), and a dedicated SQL Server 2025 test database with the existing
migrations. Configure the existing SantaClaus identity, AI, and transport
settings before starting. Never point this check at shared services.

For standalone verification, supply the protected `Muflone__ServiceBus__ConnectionString`
and `ConnectionStrings__SqlServer` settings to the SantaClaus process, then run:

```powershell
$env:SantaClaus__Intake__Transport = 'MufloneServiceBus'
$env:Muflone__ServiceBus__Enabled = 'true'
$env:Muflone__ServiceBus__ClientId = 'santaclaus'
dotnet run --project 'src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj'
```

1. With the unchanged Children publisher targeting the same isolated topic, publish one synthetic letter. Verify one active SantaClaus receiver and one matching committed receipt. Redeliver the same event and verify the receipt count and contents stay unchanged.
2. Restart for each invalid setup: disable the flag, remove the consumer connection, or remove the client ID. Each run must fail without starting a fallback receiver or disclosing credentials.
3. With the Muflone settings removed, run each existing alternative route with its own isolated infrastructure and matching event format. Verify a receipt and no Muflone receiver.
4. Record hosted health, deserialization, and settlement observations separately. If those checks fail or isolated resources are unavailable, do not report live acceptance or deployment readiness as verified.

## Validation status

The implementation checks did not run isolated live acceptance: the required
Service Bus and SQL configuration was not present in the environment. No
external resources were contacted. Broker startup, receipt delivery and replay,
and live checks of either legacy route remain unverified.
