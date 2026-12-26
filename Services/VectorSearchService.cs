
using Npgsql;
using System.Globalization;

namespace api.Services;

public sealed class VectorSearchService
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly GeminiEmbeddingService _embeddingService;

    public VectorSearchService(
        NpgsqlDataSource dataSource,
        GeminiEmbeddingService embeddingService)
    {
        _dataSource = dataSource;
        _embeddingService = embeddingService;
    }

    public async Task<List<string>> SearchAsync(
        string question,
        int limit = 5,
        CancellationToken cancellationToken = default)
    {
        var embedding = await _embeddingService.GenerateEmbeddingAsync(
            question,
            "RETRIEVAL_QUERY",
            cancellationToken);

        var vector = "[" + string.Join(
            ",",
            embedding.Select(value =>
                value.ToString(CultureInfo.InvariantCulture))) + "]";

        const string sql = """
            SELECT content
            FROM document_chunks
            ORDER BY embedding <=> @embedding::vector
            LIMIT @limit;
            """;

        var results = new List<string>();

        await using var connection =
            await _dataSource.OpenConnectionAsync(cancellationToken);

        await using var command = new NpgsqlCommand(sql, connection);

        command.Parameters.AddWithValue("embedding", vector);
        command.Parameters.AddWithValue("limit", limit);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(reader.GetString(0));
        }

        return results;
    }
}