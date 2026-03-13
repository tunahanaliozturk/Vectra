using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Vectra.Domain.Abstractions;

namespace Vectra.Infrastructure.Embeddings;

/// <summary>
/// Generates embeddings via the OpenAI-compatible /v1/embeddings endpoint.
/// </summary>
public sealed class OpenAIEmbeddingProvider : IEmbeddingProvider
{
    private readonly HttpClient _httpClient;
    private readonly EmbeddingProviderOptions _options;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public OpenAIEmbeddingProvider(HttpClient httpClient, IOptions<EmbeddingProviderOptions> options)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(options);

        _httpClient = httpClient;
        _options = options.Value;

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "Embedding API key is not configured. Set the 'Embedding:ApiKey' configuration value.");
        }
    }

    /// <inheritdoc />
    public int Dimensions => _options.Dimensions;

    /// <inheritdoc />
    public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var results = await SendEmbeddingRequestAsync([text], ct).ConfigureAwait(false);
        return results[0];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<float[]>> GenerateEmbeddingsAsync(
        IReadOnlyList<string> texts,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(texts);

        if (texts.Count == 0)
        {
            return [];
        }

        var allEmbeddings = new float[texts.Count][];
        var batchSize = _options.MaxBatchSize;
        var offset = 0;

        for (var i = 0; i < texts.Count; i += batchSize)
        {
            ct.ThrowIfCancellationRequested();

            var batchEnd = Math.Min(i + batchSize, texts.Count);
            var batch = texts.Skip(i).Take(batchEnd - i).ToList();
            var batchResults = await SendEmbeddingRequestAsync(batch, ct).ConfigureAwait(false);

            for (var j = 0; j < batchResults.Count; j++)
            {
                allEmbeddings[offset + j] = batchResults[j];
            }

            offset += batchResults.Count;
        }

        return allEmbeddings;
    }

    private async Task<IReadOnlyList<float[]>> SendEmbeddingRequestAsync(
        IReadOnlyList<string> inputs,
        CancellationToken ct)
    {
        var baseUrl = _options.BaseUrl?.TrimEnd('/') ?? "https://api.openai.com";
        var requestUri = $"{baseUrl}/v1/embeddings";

        var payload = new
        {
            model = _options.ModelName,
            input = inputs,
            dimensions = _options.Dimensions
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri)
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };

        request.Headers.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.ApiKey);

        using var response = await _httpClient.SendAsync(request, ct).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            throw new HttpRequestException(
                $"Embedding API returned {(int)response.StatusCode} ({response.ReasonPhrase}): {errorBody}");
        }

        using var responseStream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: ct)
            .ConfigureAwait(false);

        var root = document.RootElement;

        if (!root.TryGetProperty("data", out var dataArray) || dataArray.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                "Embedding API response is missing the expected 'data' array.");
        }

        // The API may return items out of order; sort by index.
        var items = new SortedList<int, float[]>(dataArray.GetArrayLength());

        foreach (var item in dataArray.EnumerateArray())
        {
            var index = item.GetProperty("index").GetInt32();
            var embeddingArray = item.GetProperty("embedding");
            var vector = new float[embeddingArray.GetArrayLength()];
            var vi = 0;

            foreach (var value in embeddingArray.EnumerateArray())
            {
                vector[vi++] = value.GetSingle();
            }

            items[index] = vector;
        }

        if (items.Count != inputs.Count)
        {
            throw new InvalidOperationException(
                $"Expected {inputs.Count} embeddings but received {items.Count} from the API.");
        }

        return items.Values.ToArray();
    }
}
