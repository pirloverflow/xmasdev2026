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
using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

var runtimeSqlConnection = builder.AddConnectionString("SqlServer");
var domainEventHubConnection = builder.AddConnectionString("ChildrenDomainEventHub");
var domainCheckpointConnection = builder.AddConnectionString("ChildrenDomainCheckpointBlob");
var mufloneSnapshotSize = builder.AddParameter("mufloneSnapshotSize");
var mufloneEventHubName = builder.AddParameter("mufloneEventHubName");
var mufloneEventHubConsumerGroup = builder.AddParameter("mufloneEventHubConsumerGroup");
var mufloneBlobContainerName = builder.AddParameter("mufloneBlobContainerName");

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

var santaClausWebApi = builder.AddCSharpApp(
        "santaclaus-webapi",
        @"..\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj")
    .WithEnvironment("ConnectionStrings__SqlServer", runtimeSqlConnection)
    .WithEnvironment("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "false");

if (string.Equals(builder.Configuration["SantaClaus:Intake:Transport"], "MufloneServiceBus", StringComparison.Ordinal))
{
    var santaClausTransportEnabled = builder.Configuration.GetValue<bool>("SantaClaus:Muflone:ServiceBus:Enabled");
    santaClausWebApi
        .WithEnvironment("SantaClaus__Intake__Transport", "MufloneServiceBus")
        .WithEnvironment("Muflone__ServiceBus__Enabled", santaClausTransportEnabled ? "true" : "false")
        .WithEnvironment(
            "Muflone__ServiceBus__ClientId",
            builder.Configuration["SantaClaus:Muflone:ServiceBus:ClientId"] ?? "santaclaus");

    if (santaClausTransportEnabled)
    {
        var santaClausServiceBus = builder.AddConnectionString("SantaClausMufloneServiceBus");
        santaClausWebApi.WithEnvironment("Muflone__ServiceBus__ConnectionString", santaClausServiceBus);
    }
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
