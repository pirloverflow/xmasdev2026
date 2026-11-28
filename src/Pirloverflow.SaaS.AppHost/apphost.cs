#:sdk Aspire.AppHost.Sdk@13.6.5
#:property AspireUseCliBundle=true
// File-based AppHost package directives carry their own pinned versions.
#:property ManagePackageVersionsCentrally=false
#:package Aspire.Hosting.Azure.ServiceBus@13.6.5
#:package Aspire.Hosting.Azure.EventHubs@13.6.5
#:package Aspire.Hosting.Azure.Storage@13.6.5
#pragma warning disable ASPIRECSHARPAPPS001

using Aspire.Hosting.Azure;

var builder = DistributedApplication.CreateBuilder(args);

var eventHubNamespace = builder.AddParameter("eventHubNamespace");
var cesMasterKeyPassword = builder.AddParameter("cesMasterKeyPassword", secret: true);
var runtimeSqlConnection = builder.AddConnectionString("SqlServer");
var migrationsSqlConnection = builder.AddConnectionString("SqlServerMigrations");
var includeSantaClaus = !string.Equals(
    builder.Configuration["CHILDREN_TEST_EXCLUDE_SANTACLAUS"],
    "true",
    StringComparison.OrdinalIgnoreCase);
var includeChildrenStreamingAdapter = string.Equals(
    builder.Configuration["CHILDREN_STREAMING_ADAPTER_ENABLED"],
    "true",
    StringComparison.OrdinalIgnoreCase);
var useLocalTransports = bool.TryParse(
    builder.Configuration["SANTA_USE_LOCAL_TRANSPORTS"],
    out var configuredUseLocalTransports)
    ? configuredUseLocalTransports
    : !includeChildrenStreamingAdapter;
var adapterSourceNamespace = builder.Configuration["CHILDREN_CES_SOURCE_NAMESPACE"];
var adapterTargetNamespace = builder.Configuration["CHILDREN_TARGET_EVENTHUB_NAMESPACE"]
    ?? builder.Configuration["SANTA_EVENTHUBS_NAMESPACE"];
var adapterCheckpointContainerUri = builder.Configuration["CHILDREN_STREAMING_CHECKPOINT_CONTAINER_URI"];
var adapterSourceDatabase = builder.Configuration["CHILDREN_CES_SOURCE_DATABASE"];

if (includeChildrenStreamingAdapter)
{
    if (useLocalTransports)
    {
        throw new InvalidOperationException(
            "The live Children streaming adapter requires SANTA_USE_LOCAL_TRANSPORTS=false.");
    }

    if (string.IsNullOrWhiteSpace(adapterSourceNamespace)
        || string.IsNullOrWhiteSpace(adapterTargetNamespace)
        || string.IsNullOrWhiteSpace(adapterCheckpointContainerUri)
        || string.IsNullOrWhiteSpace(adapterSourceDatabase))
    {
        throw new InvalidOperationException(
            "The Children streaming adapter requires CES source, target namespace, source database, and checkpoint container URI configuration.");
    }

    if (includeSantaClaus
        && !string.IsNullOrWhiteSpace(builder.Configuration["SANTA_EVENTHUBS_NAMESPACE"])
        && !string.Equals(
            adapterTargetNamespace,
            builder.Configuration["SANTA_EVENTHUBS_NAMESPACE"],
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "The Children adapter target must match the existing SantaClaus Event Hubs namespace.");
    }
}

var eventHubs = builder.AddAzureEventHubs("eventhubs")
    .RunAsEmulator();
var childrenLetters = eventHubs.AddHub("children-letters");
var checkpointContainerName = "santaclaus-intake-checkpoints";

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
var childrenWebApi = builder.AddCSharpApp(
        "children-webapi",
        @"..\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj")
    .WithReference(runtimeSqlConnection, "SqlServer")
    .WithEnvironment("CES_EVENT_HUB_NAMESPACE", eventHubNamespace)
    .WaitForCompletion(childrenMigrations)
    .WithEnvironment("Children__SeasonYear", builder.Configuration["CHILDREN_SEASON_YEAR"] ?? "2026")
    .WithEnvironment("Children__Analysis__Endpoint", builder.Configuration["CHILDREN_AI_ENDPOINT"] ?? string.Empty)
    .WithEnvironment("Children__Analysis__Deployment", builder.Configuration["CHILDREN_AI_DEPLOYMENT"] ?? string.Empty)
    .WithEnvironment("Children__Analysis__Revision", builder.Configuration["CHILDREN_ANALYSIS_REVISION"] ?? "wish-schema-v1")
    .WithEnvironment("Children__Analysis__TestFake", builder.Configuration["CHILDREN_ANALYSIS_TEST_FAKE"] ?? "false")
    .WithEnvironment("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "false");

builder.AddCSharpApp(
        "children-web",
        @"..\Children\Pirloverflow.SaaS.Children.Web\Pirloverflow.SaaS.Children.Web.csproj")
    .WithReference(childrenWebApi);

if (includeChildrenStreamingAdapter)
{
    builder.AddCSharpApp(
            "children-streaming-adapter",
            @"..\Children\Pirloverflow.SaaS.Children.StreamingAdapter\Pirloverflow.SaaS.Children.StreamingAdapter.csproj")
        .WithEnvironment("Children__StreamingAdapter__SourceNamespace", adapterSourceNamespace!)
        .WithEnvironment("Children__StreamingAdapter__SourceHub", "children-letter-submitted-v1")
        .WithEnvironment("Children__StreamingAdapter__TargetNamespace", adapterTargetNamespace!)
        .WithEnvironment("Children__StreamingAdapter__TargetHub", "children-letters")
        .WithEnvironment("Children__StreamingAdapter__ConsumerGroup", "children-streaming-adapter")
        .WithEnvironment("Children__StreamingAdapter__CheckpointContainer", "children-streaming-adapter-checkpoints")
        .WithEnvironment("Children__StreamingAdapter__CheckpointContainerUri", adapterCheckpointContainerUri!)
        .WithEnvironment("Children__StreamingAdapter__SourceDatabaseName", adapterSourceDatabase!);
}

if (includeSantaClaus)
{
    childrenLetters.AddConsumerGroup("santaclaus-intake");
    var storage = builder.AddAzureStorage("storage")
        .RunAsEmulator();
    checkpointContainerName = builder.Configuration["SANTA_CHECKPOINT_CONTAINER_NAME"]
        ?? checkpointContainerName;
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

    var santaWebApi = builder.AddCSharpApp(
        "santaclaus-webapi",
        @"..\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj")
    .WithReference(runtimeSqlConnection, "SqlServer");
    if (useLocalTransports)
    {
        santaWebApi
            .WithReference(childrenLetters)
            .WithReference(checkpointContainer);
    }

    santaWebApi
    .WithReference(serviceBus)
    .WaitForCompletion(santaMigrations)
    .WithEnvironment("SantaClaus__UseLocalTransports", useLocalTransports ? "true" : "false")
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
if (!useLocalTransports)
{
    santaWebApi.WithEnvironment(
        "SantaClaus__EventHubsNamespace",
        adapterTargetNamespace ?? santaEventHubsNamespace ?? string.Empty);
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
}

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
