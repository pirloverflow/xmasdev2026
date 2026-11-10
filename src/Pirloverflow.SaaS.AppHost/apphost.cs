#:sdk Aspire.AppHost.Sdk@13.6.5
#:property AspireUseCliBundle=true

var builder = DistributedApplication.CreateBuilder(args);

builder.Build().Run();
