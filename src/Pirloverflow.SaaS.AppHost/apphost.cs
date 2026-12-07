#:sdk Aspire.AppHost.Sdk@13.6.5
#:property AspireUseCliBundle=true
#:property UserSecretsId=pirloverflow-saas-apphost-4b13ba02-24e6-41ea-9078-981d8082a9c7
// File-based AppHost package directives carry their own pinned versions.
#:property ManagePackageVersionsCentrally=false
#:package Aspire.Hosting.Azure.ServiceBus@13.6.5
#:package Aspire.Hosting.Azure.EventHubs@13.6.5
#:package Aspire.Hosting.Azure.Storage@13.6.5
#pragma warning disable ASPIRECSHARPAPPS001

using Aspire.Hosting.Azure;

var builder = DistributedApplication.CreateBuilder(args);

var runtimeSqlConnection = builder.AddConnectionString("SqlServer");
var domainEventHubConnection = builder.AddConnectionString("ChildrenDomainEventHub");
var domainCheckpointConnection = builder.AddConnectionString("ChildrenDomainCheckpointBlob");
var mufloneSnapshotSize = builder.AddParameter("mufloneSnapshotSize");
var mufloneEventHubName = builder.AddParameter("mufloneEventHubName");
var mufloneEventHubConsumerGroup = builder.AddParameter("mufloneEventHubConsumerGroup");
var mufloneBlobContainerName = builder.AddParameter("mufloneBlobContainerName");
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

var childrenWebApi = builder.AddCSharpApp(
        "children-webapi",
        @"..\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj")
    .WithEnvironment("Muflone__SqlStore__ConnectionString", runtimeSqlConnection)
    .WithEnvironment("Muflone__EventHub__EventHubConnectionString", domainEventHubConnection)
    .WithEnvironment("Muflone__EventHub__BlobStorageConnectionString", domainCheckpointConnection)
    .WithEnvironment("Muflone__SqlStore__SnapshotSize", mufloneSnapshotSize)
    .WithEnvironment("Muflone__EventHub__EventHubName", mufloneEventHubName)
    .WithEnvironment("Muflone__EventHub__EventHubConsumerGroup", mufloneEventHubConsumerGroup)
    .WithEnvironment("Muflone__EventHub__BlobStorageContainerName", mufloneBlobContainerName)
    .WithEnvironment("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "false");

var analysisEndpoint = builder.Configuration["Children:Analysis:Endpoint"];
var analysisDeployment = builder.Configuration["Children:Analysis:Deployment"];
if (!string.IsNullOrWhiteSpace(analysisEndpoint))
{
    childrenWebApi.WithEnvironment("Children__Analysis__Endpoint", analysisEndpoint);
}
if (!string.IsNullOrWhiteSpace(analysisDeployment))
{
    childrenWebApi.WithEnvironment("Children__Analysis__Deployment", analysisDeployment);
}
if (!string.IsNullOrWhiteSpace(analysisEndpoint) || !string.IsNullOrWhiteSpace(analysisDeployment))
{
    var analysisApiKey = builder.AddParameterFromConfiguration(
        "childrenAnalysisApiKey", "Children:Analysis:ApiKey", secret: true);
    childrenWebApi.WithEnvironment("Children__Analysis__ApiKey", analysisApiKey);
}

var transportEnabledSetting = builder.Configuration["Muflone:ServiceBus:Enabled"];
var mufloneTransportEnabled = transportEnabledSetting is not null && bool.Parse(transportEnabledSetting);
childrenWebApi.WithEnvironment("Muflone__ServiceBus__Enabled", mufloneTransportEnabled ? "true" : "false");
if (mufloneTransportEnabled)
{
    var mufloneServiceBus = builder.AddConnectionString("ChildrenMufloneServiceBus");
    childrenWebApi.WithEnvironment("Muflone__ServiceBus__ConnectionString", mufloneServiceBus);
}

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
    var migrationsSqlConnection = builder.AddConnectionString("SqlServerMigrations");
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
        .WithReference(migrationsSqlConnection, "SqlServer");

    var santaWebApi = builder.AddCSharpApp(
        "santaclaus-webapi",
        @"..\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj")
    .WithReference(runtimeSqlConnection, "SqlServer");
    if (string.Equals(builder.Configuration["Children:Messaging:SantaIntakeEnabled"], "true",
        StringComparison.OrdinalIgnoreCase))
    {
        var santaIntakeConnection = builder.AddConnectionString("ChildrenSantaIntakeServiceBus");
        santaWebApi
            .WithEnvironment("SantaClaus__Intake__Transport", "ServiceBus")
            .WithEnvironment("ConnectionStrings__ChildrenIntakeServiceBus", santaIntakeConnection);
    }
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
    .WithEnvironment("SantaClaus__AiModelVersion", builder.Configuration["SANTA_AI_MODEL_VERSION"] ?? "2026-03-17");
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
