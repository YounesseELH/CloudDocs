# CloudDocs --- Local RAG Setup & Implementation Plan

## 1. Project goal

CloudDocs is a .NET 8 document management API that will evolve into a
local Retrieval-Augmented Generation (RAG) application.

The goal is to upload PDF documents, extract their content, index that
content for semantic search, and answer questions using the relevant
document passages.

The initial development setup is local-first: - No paid Azure AI
services are required. - No external LLM API key is required. - AI
models run locally through Ollama. - Vector search runs locally through
Qdrant.

## 2. Existing solution

Solution: `CloudDocs.sln`

Projects:

``` text
src/
  CloudDocs.Api/
  CloudDocs.Domain/
  CloudDocs.Application/
  CloudDocs.Infrastructure/
  CloudDocs.Worker/
tests/
  CloudDocs.UnitTests/
```

The implementation should remain straightforward: - Use ordinary ASP.NET
Core controllers and services. - Do not introduce CQRS or MediatR. -
Build and verify one step at a time.

## 3. Current application architecture

### Document upload flow

1.  Client uploads a PDF to the ASP.NET Core API.
2.  API stores the original file in Azurite (local Azure Blob Storage
    emulator).
3.  API saves document metadata in SQL Server.
4.  API publishes a `DocumentUploaded` message to the local Azure
    Service Bus Emulator.
5.  The .NET Worker receives the message.

### Current implementation status

  ------------------------------------------------------------------------
  Component               Responsibility          Status
  ----------------------- ----------------------- ------------------------
  CloudDocs.Api           Upload, download, list  Implemented and tested
                          and delete documents    

  SQL Server              Store document metadata Running; database and
                                                  migrations created

  Azurite                 Store original PDF      Running;
                          files                   upload/download/delete
                                                  tested

  Service Bus Emulator    Queue                   Running and healthy
                          document-processing     
                          messages                

  CloudDocs.Worker        Receive queue messages  Receiving messages
                                                  successfully

  Ollama                  Run local AI models     Installed and API tested

  Qdrant                  Store and search        Running locally
                          vectors                 
  ------------------------------------------------------------------------

The Worker currently receives a message, logs the document ID, and
completes the message. It does not yet extract or index PDF content.

## 4. Local development environment

### Host environment

-   Windows
-   PowerShell
-   .NET 8
-   Docker Desktop
-   16 GB RAM
-   NVIDIA GPU availability: not yet confirmed

Project root:

``` text
C:\Users\work\Documents\0\CloudDocs
```

### Existing local services

  -----------------------------------------------------------------------
  Service                             Container / endpoint
  ----------------------------------- -----------------------------------
  SQL Server                          `clouddocs-sql`, port `1433`

  Azurite                             port `10000`

  Service Bus SQL dependency          `clouddocs-sb-sql`

  Service Bus Emulator                `clouddocs-servicebus`, AMQP port
                                      `5672`, health endpoint port `5300`

  Qdrant                              `clouddocs-qdrant`, HTTP port
                                      `6333`, gRPC port `6334`

  Ollama                              `http://localhost:11434`
  -----------------------------------------------------------------------

Qdrant data is persisted in the Docker volume:

``` text
clouddocs-qdrant-data
```

### Useful checks

Check Docker containers:

``` powershell
docker ps
```

Check Ollama version:

``` powershell
ollama --version
```

Check Ollama API:

``` powershell
Invoke-RestMethod http://localhost:11434/api/version
```

Check Qdrant:

``` powershell
Invoke-RestMethod http://localhost:6333
```

Check Service Bus Emulator health:

``` powershell
Invoke-RestMethod http://localhost:5300/health
```

## 5. Local AI models

Ollama is installed and running.

Installed models:

  -----------------------------------------------------------------------
  Model                   Purpose                 Status
  ----------------------- ----------------------- -----------------------
  `nomic-embed-text`      Convert text into       Installed and tested
                          embeddings              

  `llama3.1:8b`           Generate                Installed and tested
                          natural-language        
                          answers                 
  -----------------------------------------------------------------------

### Embedding model test

The following PowerShell request was tested successfully:

``` powershell
$body = @{
    model = "nomic-embed-text"
    prompt = "CloudDocs is a document management system that uses AI to search PDF files."
} | ConvertTo-Json

$result = Invoke-RestMethod `
    -Uri "http://localhost:11434/api/embeddings" `
    -Method Post `
    -ContentType "application/json" `
    -Body $body

$result.embedding.Count
```

The model returns a 768-dimensional vector.

Note: Ollama also provides newer embedding API patterns. When
implementing the .NET integration, use the API supported by the
installed Ollama version and verify the response shape. Do not assume
that every Ollama version exposes identical endpoints.

### Chat model test

``` powershell
ollama run llama3.1:8b
```

A prompt was sent successfully and the model generated a response. Exit
the interactive session with:

``` text
/bye
```

With 16 GB RAM, monitor memory use when running the 8B model alongside
Docker services. If performance is poor, consider a smaller chat model.

## 6. Qdrant

Qdrant is the local vector database. SQL Server remains responsible for
relational document metadata; Qdrant stores vectors and the payload
needed to identify the source passages.

Qdrant was started with:

``` powershell
docker run -d `
  --name clouddocs-qdrant `
  -p 6333:6333 `
  -p 6334:6334 `
  -v clouddocs-qdrant-data:/qdrant/storage `
  qdrant/qdrant
```

The Qdrant API was tested successfully:

``` powershell
Invoke-RestMethod http://localhost:6333
```

It returned Qdrant version `1.21.0`.

### Planned collection

Collection name:

``` text
document_chunks
```

Vector configuration:

-   Vector size: `768`
-   Distance: `Cosine`

The collection has not yet been created unless separately confirmed. The
next setup action is to create and verify it.

Create collection:

``` powershell
$body = @{
    vectors = @{
        size = 768
        distance = "Cosine"
    }
} | ConvertTo-Json -Depth 5

Invoke-RestMethod `
    -Uri "http://localhost:6333/collections/document_chunks" `
    -Method Put `
    -ContentType "application/json" `
    -Body $body
```

Verify collection:

``` powershell
Invoke-RestMethod http://localhost:6333/collections/document_chunks
```

### Planned point structure

Each Qdrant point will contain: - A unique point ID. - A 768-dimensional
embedding vector. - Payload fields identifying the source document and
text chunk.

Illustrative payload:

``` json
{
  "documentId": "document-id",
  "fileName": "invoice.pdf",
  "pageNumber": 2,
  "chunkIndex": 4,
  "text": "The total invoice amount is 12,500 MAD."
}
```

The vector itself is an array of 768 floating-point values and is
omitted from this abbreviated example.

## 7. Target RAG architecture

### A. Ingestion pipeline

``` text
PDF upload
    |
    v
ASP.NET Core API
    |
    +----> SQL Server (document metadata)
    |
    +----> Azurite (original PDF)
    |
    v
Service Bus queue
    |
    v
.NET Background Worker
    |
    v
Download PDF from Blob Storage
    |
    v
Extract text and page information
    |
    v
Split text into overlapping chunks
    |
    v
Generate embeddings with Ollama
    |
    v
Store vectors and payload in Qdrant
    |
    v
Update document processing status in SQL Server
```

### B. Question-answering pipeline

``` text
User question
    |
    v
ASP.NET Core chat endpoint
    |
    v
Generate question embedding with Ollama
    |
    v
Search Qdrant for similar document chunks
    |
    v
Build prompt using retrieved text
    |
    v
Send prompt and context to Llama through Ollama
    |
    v
Return answer with source citations
```

The answer should be grounded in retrieved document passages. If the
retrieved content does not contain the answer, the API should say that
the available documents do not provide enough information rather than
inventing an answer.

## 8. Planned technology choices

  Area                     Technology
  ------------------------ ---------------------------------------------
  Backend                  ASP.NET Core Web API, .NET 8
  Relational data          SQL Server, EF Core
  Original files           Azure Blob Storage API with Azurite locally
  Asynchronous messaging   Azure Service Bus SDK with local emulator
  PDF text extraction      PdfPig
  Embeddings               Ollama with `nomic-embed-text`
  Vector database          Qdrant
  Answer generation        Ollama with `llama3.1:8b`
  Tests                    xUnit

## 9. Implementation roadmap

Complete each stage and test it before moving to the next.

### Stage 1 --- Complete Worker database access

-   Configure Worker User Secrets for the same SQL Server connection
    string as the API.
-   Configure Worker Blob Storage settings.
-   Register the existing Infrastructure services in the Worker.
-   Update document status through EF Core.

Target status flow:

``` text
Uploaded -> Processing -> Processed
                         \-> Failed
```

### Stage 2 --- Create and verify Qdrant collection

-   Create `document_chunks`.
-   Configure 768-dimensional vectors with cosine distance.
-   Verify collection configuration through the Qdrant API.

### Stage 3 --- Extract PDF text

-   Add PdfPig to the appropriate project.
-   Download the uploaded PDF from Blob Storage in the Worker.
-   Extract text while preserving page numbers.
-   Handle PDFs that contain no extractable text as a separate case.

### Stage 4 --- Chunk extracted text

-   Split text into manageable chunks.
-   Preserve page number and chunk index.
-   Use a small overlap between adjacent chunks so context is not lost
    at boundaries.
-   Keep chunking logic in a simple, testable service.

### Stage 5 --- Generate embeddings

-   Call Ollama from .NET.
-   Generate an embedding for each text chunk.
-   Confirm the vector dimension is 768.
-   Handle Ollama errors and transient failures.

### Stage 6 --- Index chunks in Qdrant

-   Store vectors with payload containing document ID, filename, page
    number, chunk index and text.
-   Add payload indexes for fields used in filters, such as document ID.
-   Ensure indexing can be retried without creating duplicate chunks.

### Stage 7 --- Implement question answering

-   Add a `POST /api/chat` endpoint.
-   Embed the user's question.
-   Search Qdrant for the most relevant chunks.
-   Optionally filter by document ID.
-   Send retrieved context and the question to Llama.
-   Return a grounded answer and source references.

### Stage 8 --- Improve reliability and quality

-   Add retry handling and Dead Letter Queue inspection.
-   Handle document deletion by removing its vectors from Qdrant.
-   Prevent failed or incomplete ingestion from being treated as
    successful.
-   Test answers against known PDF content.
-   Add conversation history only after basic RAG works reliably.

### Stage 9 --- Prepare for Azure

After the local implementation works: - Replace Azurite with Azure Blob
Storage. - Replace Service Bus Emulator with Azure Service Bus. -
Replace local Ollama models with Azure-hosted AI models if desired. -
Use Azure AI Search or a hosted Qdrant deployment for vector search. -
Add configuration-based provider selection so local and cloud
implementations can be swapped without rewriting business logic.

## 10. Planned API endpoints

Existing endpoints:

``` http
GET    /api/documents
POST   /api/documents/upload
GET    /api/documents/{id}/download
DELETE /api/documents/{id}
```

Planned additions:

``` http
GET  /api/documents/{id}/status
POST /api/chat
```

Example chat request:

``` json
{
  "question": "What is the total amount of this invoice?",
  "documentId": "your-document-id"
}
```

Illustrative response:

``` json
{
  "answer": "The total amount is 12,500 MAD.",
  "sources": [
    {
      "fileName": "invoice.pdf",
      "pageNumber": 2,
      "chunkIndex": 4,
      "relevanceScore": 0.91
    }
  ]
}
```

The example values are illustrative, not results from a real document.

## 11. Important implementation principles

-   Keep the project local-first and avoid paid services during initial
    development.
-   Do not hardcode secrets or database passwords in `appsettings.json`.
-   Use User Secrets for local development credentials.
-   Keep the existing simple controller/service architecture.
-   Do not add CQRS or MediatR.
-   Keep original documents in Blob Storage, metadata in SQL Server, and
    vectors in Qdrant.
-   Store document IDs and source metadata with every vector so
    citations and deletion are possible.
-   Make ingestion retry-safe.
-   Do not claim an answer is supported unless it can be traced to
    retrieved document content.
-   Work one step at a time and verify each stage.

## 12. Current next action

The local Ollama API and models are working, and Qdrant is running.

Before implementing PDF extraction or RAG code: 1. Create the Qdrant
`document_chunks` collection. 2. Verify its vector size is 768 and
distance is cosine. 3. Then connect Qdrant to the .NET Infrastructure
project.
