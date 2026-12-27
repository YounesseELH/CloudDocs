using Azure.Messaging.ServiceBus;
using CloudDocs.Worker;

var builder = Host.CreateApplicationBuilder(args);

var connectionString =
    builder.Configuration["AzureServiceBus:ConnectionString"]
    ?? throw new InvalidOperationException(
        "Azure Service Bus connection string is missing.");

builder.Services.AddSingleton(_ =>
    new ServiceBusClient(connectionString));

builder.Services.AddHostedService<DocumentQueueWorker>();

var host = builder.Build();

host.Run();
