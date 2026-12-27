
using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text.Json;

namespace CloudDocs.Worker;

public class DocumentQueueWorker : BackgroundService
{
    private readonly ServiceBusProcessor _processor;
    private readonly ILogger<DocumentQueueWorker> _logger;

    public DocumentQueueWorker(
        ServiceBusClient client,
        ILogger<DocumentQueueWorker> logger)
    {
        _logger = logger;

        _processor = client.CreateProcessor(
            "document-processing",
            new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = false
            });

        _processor.ProcessMessageAsync += ProcessMessageAsync;
        _processor.ProcessErrorAsync += ProcessErrorAsync;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        await _processor.StartProcessingAsync(stoppingToken);

        _logger.LogInformation("Document queue worker started.");

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Application is stopping.
        }
    }

    private async Task ProcessMessageAsync(
        ProcessMessageEventArgs args)
    {
        try
        {
            var body = args.Message.Body.ToString();

            using var json = JsonDocument.Parse(body);

            var documentId = json.RootElement
                .GetProperty("DocumentId")
                .GetGuid();

            _logger.LogInformation(
                "Received document: {DocumentId}", documentId);

            await args.CompleteMessageAsync(args.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process document message.");

            await args.AbandonMessageAsync(args.Message);
        }
    }

    private Task ProcessErrorAsync(ProcessErrorEventArgs args)
    {
        _logger.LogError(args.Exception, "Service Bus processing error.");

        return Task.CompletedTask;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await _processor.StopProcessingAsync(cancellationToken);
        await _processor.DisposeAsync();

        await base.StopAsync(cancellationToken);
    }
}
