using CloudDocs.Domain.Entities;
using CloudDocs.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CloudDocs.Infrastructure.Storage;
using CloudDocs.Infrastructure.Messaging;

namespace CloudDocs.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DocumentsController : ControllerBase
{
   private readonly CloudDocsDbContext _context;
    private readonly BlobStorageService _blobStorageService;
    private readonly DocumentMessagePublisher _messagePublisher;

public DocumentsController(
    CloudDocsDbContext context,
    BlobStorageService blobStorageService,
    DocumentMessagePublisher messagePublisher)
{
    _context = context;
    _blobStorageService = blobStorageService;
    _messagePublisher = messagePublisher;
}

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var documents = await _context.Documents
            .AsNoTracking()
            .OrderByDescending(d => d.CreatedAtUtc)
            .ToListAsync();

        return Ok(documents);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateDocumentRequest request)
    {
        var document = new Document(
            request.FileName,
            request.ContentType,
            request.FileSize,
            request.StoragePath);

        _context.Documents.Add(document);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetAll),
            new { id = document.Id },
            document);
    }

    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Upload(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest("Please select a file.");

        var allowedTypes = new[]
        {
            "application/pdf"
        };

        if (!allowedTypes.Contains(file.ContentType))
            return BadRequest("Only PDF files are allowed.");

        await using var stream = file.OpenReadStream();

        var blobName = await _blobStorageService.UploadAsync(
            stream,
            Path.GetFileName(file.FileName),
            file.ContentType);

        var document = new Document(
            file.FileName,
            file.ContentType,
            file.Length,
            blobName);

        _context.Documents.Add(document);

        await _context.SaveChangesAsync();

        await _messagePublisher.PublishDocumentUploadedAsync(document.Id);

        return CreatedAtAction(
            nameof(GetAll),
            new { id = document.Id },
            document);
    }

    

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id)
    {
        var document = await _context.Documents
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id);

        if (document == null)
            return NotFound("Document not found.");

        var stream = await _blobStorageService.DownloadAsync(
            document.BlobName);

        if (stream == null)
            return NotFound("File not found in storage.");

        return File(stream, document.ContentType, document.FileName);
    }


    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var document = await _context.Documents
            .FirstOrDefaultAsync(d => d.Id == id);

        if (document == null)
            return NotFound("Document not found.");

        // Delete the actual file from Azurite
        await _blobStorageService.DeleteAsync(document.BlobName);

        // Delete the metadata from SQL Server
        _context.Documents.Remove(document);
        await _context.SaveChangesAsync();

        return NoContent();
    }


   
}

public record CreateDocumentRequest(
    string FileName,
    string ContentType,
    long FileSize,
    string StoragePath);