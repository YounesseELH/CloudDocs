
namespace CloudDocs.Domain.Entities;

public class Document
{
    public Guid Id { get; private set; }

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long SizeInBytes { get; private set; }

    public string BlobName { get; private set; } = string.Empty;

    public DocumentStatus Status { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    private Document() { }

    public Document(
        string fileName,
        string contentType,
        long sizeInBytes,
        string blobName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.");

        if (sizeInBytes <= 0)
            throw new ArgumentException("File size must be positive.");

        Id = Guid.NewGuid();
        FileName = fileName;
        ContentType = contentType;
        SizeInBytes = sizeInBytes;
        BlobName = blobName;
        Status = DocumentStatus.Pending;
        CreatedAtUtc = DateTime.UtcNow;
    }

    public void MarkAsProcessing()
    {
        Status = DocumentStatus.Processing;
    }

    public void MarkAsCompleted()
    {
        Status = DocumentStatus.Completed;
    }

    public void MarkAsFailed()
    {
        Status = DocumentStatus.Failed;
    }
}
