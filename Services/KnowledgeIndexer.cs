using Npgsql;
using UglyToad.PdfPig;

namespace api.Services;

public sealed class KnowledgeIndexer
{
    private readonly IWebHostEnvironment _environment;
    private readonly GeminiEmbeddingService _embeddingService;
    private readonly NpgsqlDataSource _dataSource;

    public KnowledgeIndexer(
        IWebHostEnvironment environment,
        GeminiEmbeddingService embeddingService,
        NpgsqlDataSource dataSource)
    {
        _environment = environment;
        _embeddingService = embeddingService;
        _dataSource = dataSource;
    }

    public async Task IndexAsync(
        CancellationToken cancellationToken = default)
    {
        var filePath = Path.Combine(
            _environment.ContentRootPath,
            "Knowledge",
            "resume.pdf");

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                $"Knowledge PDF not found: {filePath}");
        }

        string text;

        using (var pdf = PdfDocument.Open(filePath))
        {
            text = string.Join(
                "\n\n",
                pdf.GetPages().Select(page => page.Text));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException(
                "No text found in the PDF. OCR may be required.");
        }

        var chunks = TextChunker.Split(
            text,
            chunkSize: 1800,
            overlap: 250);

        await using var connection =
            await _dataSource.OpenConnectionAsync(
                cancellationToken);

        await using var transaction =
            await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            const string deleteSql = """
                DELETE FROM document_chunks
                WHERE document_name = @name
                """;

            await using (var deleteCommand = new NpgsqlCommand(
                deleteSql, connection, transaction))
            {
                deleteCommand.Parameters.AddWithValue(
                    "name", "resume.pdf");

                await deleteCommand.ExecuteNonQueryAsync(
                    cancellationToken);
            }

            for (var i = 0; i < chunks.Count; i++)
            {
                var embedding =
                    await _embeddingService.GenerateEmbeddingAsync(
                        chunks[i],
                        "RETRIEVAL_DOCUMENT",
                        cancellationToken);

                var vector =
                    "[" + string.Join(",", embedding) + "]";

                const string insertSql = """
                    INSERT INTO document_chunks
                        (document_name, chunk_index, content, embedding)
                    VALUES
                        (@name, @index, @content, @embedding::vector)
                    """;

                await using var insertCommand = new NpgsqlCommand(
                    insertSql, connection, transaction);

                insertCommand.Parameters.AddWithValue(
                    "name", "resume.pdf");

                insertCommand.Parameters.AddWithValue(
                    "index", i);

                insertCommand.Parameters.AddWithValue(
                    "content", chunks[i]);

                insertCommand.Parameters.AddWithValue(
                    "embedding", vector);

                await insertCommand.ExecuteNonQueryAsync(
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            Console.WriteLine(
                $"Knowledge indexed successfully: {chunks.Count} chunks.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}