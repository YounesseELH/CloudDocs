using CloudDocs.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Azure.Storage.Blobs;
using CloudDocs.Infrastructure.Storage;
using Azure.Messaging.ServiceBus;
using CloudDocs.Infrastructure.Messaging;

namespace CloudDocs.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<CloudDocsDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("DefaultConnection")));

        var blobConnectionString =
            configuration["AzureBlobStorage:ConnectionString"];

        services.AddSingleton(
            new BlobServiceClient(blobConnectionString));

        var serviceBusConnectionString =
            configuration["AzureServiceBus:ConnectionString"];

        services.AddSingleton(_ =>
            new ServiceBusClient(serviceBusConnectionString));

        services.AddSingleton<DocumentMessagePublisher>();

        services.AddScoped<BlobStorageService>();

        return services;
    }
}