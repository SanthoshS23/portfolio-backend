
using System.Net.Http.Json;
using System.Text.Json;

namespace api.Services;

public sealed class GeminiEmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;

    public GeminiEmbeddingService(
        HttpClient httpClient,
        IConfiguration configuration)
    {
        _httpClient = httpClient;
        _configuration = configuration;
    }

    public async Task<float[]> GenerateEmbeddingAsync(
        string text,
        string taskType,
        CancellationToken cancellationToken = default)
    {
        var apiKey = _configuration["Gemini:ApiKey"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "Gemini:ApiKey is missing from configuration.");
        }

        var url =
            $"https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-001:embedContent?key={Uri.EscapeDataString(apiKey)}";

        var request = new
        {
            model = "models/gemini-embedding-001",
            content = new
            {
                parts = new[]
                {
                    new { text }
                }
            },
            taskType,
            outputDimensionality = 768
        };

        using var response = await _httpClient.PostAsJsonAsync(
            url,
            request,
            cancellationToken);

        var responseBody = await response.Content.ReadAsStringAsync(
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Gemini embedding request failed ({(int)response.StatusCode}): {responseBody}");
        }

        using var document = JsonDocument.Parse(responseBody);

        if (!document.RootElement.TryGetProperty(
                "embedding", out var embeddingElement) ||
            !embeddingElement.TryGetProperty(
                "values", out var valuesElement))
        {
            throw new InvalidOperationException(
                "Gemini returned a response without embedding values.");
        }

        return valuesElement
            .EnumerateArray()
            .Select(value => value.GetSingle())
            .ToArray();
    }
}