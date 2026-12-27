using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace CloudDocs.Infrastructure.Storage;

public class BlobStorageService
{
    private readonly BlobServiceClient _blobServiceClient;

    private const string ContainerName = "documents";

    public BlobStorageService(BlobServiceClient blobServiceClient)
    {
        _blobServiceClient = blobServiceClient;
    }

    public async Task<string> UploadAsync(
        Stream fileStream,
        string fileName,
        string contentType)
    {
        var containerClient =
            _blobServiceClient.GetBlobContainerClient(ContainerName);

        await containerClient.CreateIfNotExistsAsync(
            PublicAccessType.None);

        var blobName = $"{Guid.NewGuid()}/{fileName}";

        var blobClient = containerClient.GetBlobClient(blobName);

        await blobClient.UploadAsync(
            fileStream,
            new BlobHttpHeaders
            {
                ContentType = contentType
            });

        return blobName;
    }

    public async Task<Stream?> DownloadAsync(string blobName)
    {
        var containerClient =
            _blobServiceClient.GetBlobContainerClient(ContainerName);

        var blobClient = containerClient.GetBlobClient(blobName);

        var exists = await blobClient.ExistsAsync();

        if (!exists.Value)
            return null;

        var response = await blobClient.DownloadStreamingAsync();

        return response.Value.Content;
    }


    public async Task DeleteAsync(string blobName)
    {
        var containerClient =
            _blobServiceClient.GetBlobContainerClient(ContainerName);

        var blobClient = containerClient.GetBlobClient(blobName);

        await blobClient.DeleteIfExistsAsync();
    }

}