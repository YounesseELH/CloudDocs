
using Azure.Messaging.ServiceBus;
using System.Text.Json;

namespace CloudDocs.Infrastructure.Messaging;

public class DocumentMessagePublisher
{
    private readonly ServiceBusSender _sender;

    public DocumentMessagePublisher(ServiceBusClient client)
    {
        _sender = client.CreateSender("document-processing");
    }

    public async Task PublishDocumentUploadedAsync(Guid documentId)
    {
        var messageBody = JsonSerializer.Serialize(new
        {
            DocumentId = documentId
        });

        var message = new ServiceBusMessage(messageBody)
        {
            Subject = "DocumentUploaded",
            ContentType = "application/json"
        };

        await _sender.SendMessageAsync(message);
    }
}
