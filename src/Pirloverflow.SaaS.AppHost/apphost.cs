#:sdk Aspire.AppHost.Sdk@13.6.5
#:property AspireUseCliBundle=true
// File-based AppHost package directives carry their own pinned versions.
#:property ManagePackageVersionsCentrally=false
#:package Aspire.Hosting.Azure.Sql@13.6.5
#:package Aspire.Hosting.Azure.ServiceBus@13.6.5
#:package Aspire.Hosting.Azure.EventHubs@13.6.5
#:package Aspire.Hosting.Azure.Storage@13.6.5
#pragma warning disable ASPIRECSHARPAPPS001

using Aspire.Hosting.Azure;

var builder = DistributedApplication.CreateBuilder(args);

var existingSqlServerName = builder.AddParameter("existingSqlServerName");
var existingSqlServerResourceGroup = builder.AddParameter("existingSqlServerResourceGroup");
var eventHubNamespace = builder.AddParameter("eventHubNamespace");
var cesMasterKeyPassword = builder.AddParameter("cesMasterKeyPassword", secret: true);
var runtimeSqlConnection = builder.AddConnectionString("SqlServer");
var migrationsSqlConnection = builder.AddConnectionString("SqlServerMigrations");

var sql = builder.AddAzureSqlServer("sql")
    .AsExisting(existingSqlServerName, existingSqlServerResourceGroup);
_ = sql.AddDatabase("saas");

var eventHubs = builder.AddAzureEventHubs("eventhubs")
    .RunAsEmulator();
var childrenLetters = eventHubs.AddHub("children-letters");
childrenLetters.AddConsumerGroup("santaclaus-intake");

var storage = builder.AddAzureStorage("storage")
    .RunAsEmulator();
var checkpointContainerName = builder.Configuration["SANTA_CHECKPOINT_CONTAINER_NAME"]
    ?? "santaclaus-intake-checkpoints";
var checkpointContainer = storage.AddBlobs("checkpoints")
    .AddBlobContainer(checkpointContainerName);

var serviceBus = builder.AddAzureServiceBus("servicebus")
    .RunAsEmulator();
var santaOperations = serviceBus.AddServiceBusTopic("santa-operations");
santaOperations.AddServiceBusSubscription("elves")
    .WithProperties(subscription =>
    {
        subscription.MaxDeliveryCount = 10;
        subscription.Rules.Clear();
        AddApplicationPropertyRule(subscription, "evaluated", "ce_type", "santaclaus.letter-evaluated.v1");
        AddApplicationPropertyRule(subscription, "approved", "ce_type", "santaclaus.wish-approved.v1");
    });

var elvesOperations = serviceBus.AddServiceBusTopic("elves-operations");
elvesOperations.AddServiceBusSubscription("santa-monitor-elves", "santa-monitor")
    .WithProperties(subscription =>
    {
        subscription.Rules.Clear();
        AddApplicationPropertyRule(subscription, "elves-progressed", "ce_type", "elves.fulfillment-progressed.v1");
    });
elvesOperations.AddServiceBusSubscription("reindeer-subscription", "reindeer")
    .WithProperties(subscription =>
    {
        subscription.Rules.Clear();
        subscription.Rules.Add(new AzureServiceBusRule("package-ready")
        {
            CorrelationFilter = new()
            {
                Properties =
                {
                    ["ce_type"] = "elves.fulfillment-progressed.v1",
                    ["stage"] = "PackageReady"
                }
            }
        });
    });

var reindeerOperations = serviceBus.AddServiceBusTopic("reindeer-operations");
reindeerOperations.AddServiceBusSubscription("santa-monitor-reindeer", "santa-monitor")
    .WithProperties(subscription =>
    {
        subscription.Rules.Clear();
        AddApplicationPropertyRule(subscription, "reindeer-progressed", "ce_type", "reindeer.shipment-progressed.v1");
    });

var childrenMigrations = builder.AddExecutable(
        "children-migrations",
        "dotnet",
        @"..\..",
        "ef",
        "database",
        "update",
        "--project",
        @"src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj",
        "--startup-project",
        @"src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj",
        "--context",
        "Pirloverflow.SaaS.Children.Infrastructure.ChildrenDbContext")
    .WithReference(migrationsSqlConnection, "SqlServer")
    .WithEnvironment("CES_EVENT_HUB_NAMESPACE", eventHubNamespace)
    .WithEnvironment("CES_MASTER_KEY_PASSWORD", cesMasterKeyPassword);
var santaMigrations = builder.AddExecutable(
        "santaclaus-migrations",
        "dotnet",
        @"..\..",
        "ef",
        "database",
        "update",
        "--project",
        @"src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj",
        "--startup-project",
        @"src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj",
        "--context",
        "Pirloverflow.SaaS.SantaClaus.Infrastructure.SantaClausDbContext")
    .WithReference(migrationsSqlConnection, "SqlServer")
    .WaitForCompletion(childrenMigrations);

var childrenWebApi = builder.AddCSharpApp(
        "children-webapi",
        @"..\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj")
    .WithReference(runtimeSqlConnection, "SqlServer")
    .WithEnvironment("CES_EVENT_HUB_NAMESPACE", eventHubNamespace)
    .WithReference(childrenLetters)
    .WaitForCompletion(childrenMigrations)
    .WithEnvironment("Children__UseLocalTransports", "true")
    .WithEnvironment("Children__EventHubName", "children-letters");
var childrenEventHubsNamespace = builder.Configuration["CHILDREN_EVENTHUBS_NAMESPACE"];
if (!string.IsNullOrWhiteSpace(childrenEventHubsNamespace))
{
    childrenWebApi.WithEnvironment("Children__EventHubsNamespace", childrenEventHubsNamespace);
}

var replayRequestId = builder.Configuration["CHILDREN_REPLAY_REQUEST_ID"];
var replayFromUtc = builder.Configuration["CHILDREN_REPLAY_FROM_UTC"];
var replayReason = builder.Configuration["CHILDREN_REPLAY_REASON"];
if (replayRequestId is not null)
{
    childrenWebApi.WithEnvironment("Children__ReplayRequestId", replayRequestId);
}

if (replayFromUtc is not null)
{
    childrenWebApi.WithEnvironment("Children__ReplayFromUtc", replayFromUtc);
}

if (replayReason is not null)
{
    childrenWebApi.WithEnvironment("Children__ReplayReason", replayReason);
}

builder.AddCSharpApp(
        "children-web",
        @"..\Children\Pirloverflow.SaaS.Children.Web\Pirloverflow.SaaS.Children.Web.csproj")
    .WithReference(childrenWebApi);

var santaWebApi = builder.AddCSharpApp(
        "santaclaus-webapi",
        @"..\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj")
    .WithReference(runtimeSqlConnection, "SqlServer")
    .WithReference(childrenLetters)
    .WithReference(checkpointContainer)
    .WithReference(serviceBus)
    .WaitForCompletion(santaMigrations)
    .WithEnvironment("SantaClaus__UseLocalTransports", "true")
    .WithEnvironment("SantaClaus__Intake__EventHubName", "children-letters")
    .WithEnvironment("SantaClaus__Intake__ConsumerGroupName", "santaclaus-intake")
    .WithEnvironment("SantaClaus__Intake__CheckpointContainerName", checkpointContainerName)
    .WithEnvironment("SantaClaus__Identity__TenantId", builder.Configuration["SANTA_TENANT_ID"] ?? string.Empty)
    .WithEnvironment("SantaClaus__Identity__ApiClientId", builder.Configuration["SANTA_API_CLIENT_ID"] ?? string.Empty)
    .WithEnvironment("SantaClaus__AiEndpoint", builder.Configuration["SANTA_AI_ENDPOINT"] ?? string.Empty)
    .WithEnvironment("SantaClaus__AiDeployment", builder.Configuration["SANTA_AI_DEPLOYMENT"] ?? string.Empty)
    .WithEnvironment("SantaClaus__AiModelId", builder.Configuration["SANTA_AI_MODEL_ID"] ?? "gpt-5.4-mini")
    .WithEnvironment("SantaClaus__AiModelVersion", builder.Configuration["SANTA_AI_MODEL_VERSION"] ?? "2026-03-17")
    .WithEnvironment("SantaClaus__SeasonYear", builder.Configuration["SANTA_SEASON_YEAR"] ?? "2026");
var santaEventHubsNamespace = builder.Configuration["SANTA_EVENTHUBS_NAMESPACE"];
if (!string.IsNullOrWhiteSpace(santaEventHubsNamespace))
{
    santaWebApi.WithEnvironment("SantaClaus__EventHubsNamespace", santaEventHubsNamespace);
}

var santaServiceBusNamespace = builder.Configuration["SANTA_SERVICEBUS_NAMESPACE"];
if (!string.IsNullOrWhiteSpace(santaServiceBusNamespace))
{
    santaWebApi.WithEnvironment("SantaClaus__ServiceBusNamespace", santaServiceBusNamespace);
}

var checkpointContainerUri = builder.Configuration["SANTA_CHECKPOINT_CONTAINER_URI"];
if (!string.IsNullOrWhiteSpace(checkpointContainerUri))
{
    santaWebApi.WithEnvironment("SantaClaus__Intake__CheckpointContainerUri", checkpointContainerUri);
}

var genAiCapture = builder.Configuration["OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT"];
if (!string.IsNullOrWhiteSpace(genAiCapture))
{
    santaWebApi.WithEnvironment("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", genAiCapture);
}

builder.AddCSharpApp(
        "santaclaus-web",
        @"..\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Pirloverflow.SaaS.SantaClaus.Web.csproj")
    .WithReference(santaWebApi)
    .WithEnvironment("SantaClaus__WebIdentity__TenantId", builder.Configuration["SANTA_TENANT_ID"] ?? string.Empty)
    .WithEnvironment("SantaClaus__WebIdentity__WebClientId", builder.Configuration["SANTA_WEB_CLIENT_ID"] ?? string.Empty)
    .WithEnvironment("SantaClaus__WebIdentity__ApiClientId", builder.Configuration["SANTA_API_CLIENT_ID"] ?? string.Empty)
    .WithEnvironment("SantaClaus__WebIdentity__ApiScope", builder.Configuration["SANTA_API_SCOPE"] ?? string.Empty)
    .WithEnvironment("SantaClaus__WebIdentity__CertificateThumbprint", builder.Configuration["SANTA_WEB_CERT_THUMBPRINT"] ?? string.Empty)
    .WithEnvironment("SantaClaus__WebIdentity__CertificateStorePath", builder.Configuration["SANTA_WEB_CERT_STORE_PATH"] ?? "CurrentUser/My");

builder.Build().Run();

static void AddApplicationPropertyRule(
    AzureServiceBusSubscriptionResource subscription,
    string ruleName,
    string propertyName,
    string value)
{
    subscription.Rules.Add(new AzureServiceBusRule(ruleName)
    {
        CorrelationFilter = new()
        {
            Properties = { [propertyName] = value }
        }
    });
}
