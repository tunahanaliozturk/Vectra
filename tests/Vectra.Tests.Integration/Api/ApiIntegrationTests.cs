using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using Vectra.Tests.Integration.Infrastructure;

namespace Vectra.Tests.Integration.Api;

/// <summary>
/// End-to-end tests that exercise the Vectra HTTP API through a real
/// in-process server backed by a PostgreSQL + pgvector Testcontainer.
/// </summary>
[Collection(nameof(PostgresCollection))]
public sealed class ApiIntegrationTests : IClassFixture<VectraWebApplicationFactory>, IDisposable
{
    private readonly HttpClient _client;

    // JSON options that match the API's camelCase + string-enum configuration.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public ApiIntegrationTests(PostgresContainerFixture fixture)
    {
        var factory = new VectraWebApplicationFactory(fixture);
        _client = factory.CreateClient();
    }

    public void Dispose() => _client.Dispose();

    // =========================================================================
    // Health check
    // =========================================================================

    [Fact]
    public async Task GET_Health_Returns200()
    {
        var response = await _client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // =========================================================================
    // POST /api/documents  — index a single document
    // =========================================================================

    [Fact]
    public async Task POST_Documents_ValidRequest_Returns201WithId()
    {
        var body = new
        {
            title = "Integration Test Document",
            content = "This is a test document for integration testing.",
            source = "integration-test",
            metadata = new Dictionary<string, string> { ["env"] = "test" }
        };

        var response = await _client.PostAsJsonAsync("/api/documents", body, JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        json.GetProperty("id").GetGuid().Should().NotBeEmpty();
    }

    [Fact]
    public async Task POST_Documents_ValidRequest_LocationHeaderPointsToNewDocument()
    {
        var body = new
        {
            title = "Location Header Test",
            content = "Checking the Location header is set correctly.",
            source = (string?)null,
            metadata = (object?)null
        };

        var response = await _client.PostAsJsonAsync("/api/documents", body, JsonOptions);

        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.ToString().Should().StartWith("/api/documents/");
    }

    [Fact]
    public async Task POST_Documents_MinimalRequest_Returns201()
    {
        // Only required fields — no source or metadata.
        var body = new { title = "Minimal", content = "Minimal content." };

        var response = await _client.PostAsJsonAsync("/api/documents", body, JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // =========================================================================
    // POST /api/search/semantic
    // =========================================================================

    [Fact]
    public async Task POST_SearchSemantic_Returns200()
    {
        // Index a document first so search has data to return.
        await IndexDocumentAsync("Semantic Search Doc", "content about vector similarity search");

        var searchRequest = new { query = "vector similarity", topK = 5, distanceMetric = "cosine" };

        var response = await _client.PostAsJsonAsync("/api/search/semantic", searchRequest, JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task POST_SearchSemantic_ReturnsJsonArray()
    {
        await IndexDocumentAsync("Semantic Result Doc", "content about embeddings and vectors");

        var searchRequest = new { query = "embeddings", topK = 10, distanceMetric = "cosine" };

        var response = await _client.PostAsJsonAsync("/api/search/semantic", searchRequest, JsonOptions);

        var results = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        results.ValueKind.Should().Be(JsonValueKind.Array);
    }

    [Fact]
    public async Task POST_SearchSemantic_ResultsHaveRequiredFields()
    {
        await IndexDocumentAsync("Field Check Doc", "verifying result fields are present");

        var searchRequest = new { query = "fields", topK = 5, distanceMetric = "cosine" };
        var response = await _client.PostAsJsonAsync("/api/search/semantic", searchRequest, JsonOptions);
        var results = await response.Content.ReadFromJsonAsync<JsonElement[]>(JsonOptions);

        // If there is at least one result, verify the expected fields are present.
        if (results is { Length: > 0 })
        {
            var first = results[0];
            first.TryGetProperty("documentId", out _).Should().BeTrue("documentId must be present");
            first.TryGetProperty("title", out _).Should().BeTrue("title must be present");
            first.TryGetProperty("content", out _).Should().BeTrue("content must be present");
            first.TryGetProperty("score", out _).Should().BeTrue("score must be present");
            first.TryGetProperty("rank", out _).Should().BeTrue("rank must be present");
        }
    }

    // =========================================================================
    // DELETE /api/documents/{id}
    // =========================================================================

    [Fact]
    public async Task DELETE_Documents_ExistingDocument_Returns204()
    {
        var id = await IndexDocumentAsync("Delete Me", "document to be deleted");

        var response = await _client.DeleteAsync($"/api/documents/{id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DELETE_Documents_NonExistentDocument_Returns404()
    {
        var nonExistentId = Guid.NewGuid();

        var response = await _client.DeleteAsync($"/api/documents/{nonExistentId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DELETE_Documents_DeletedDocument_CannotBeDeletedAgain()
    {
        var id = await IndexDocumentAsync("Delete Twice", "only deleted once");

        await _client.DeleteAsync($"/api/documents/{id}");
        var secondDelete = await _client.DeleteAsync($"/api/documents/{id}");

        secondDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DELETE_Documents_InvalidGuidFormat_Returns400OrNotFound()
    {
        var response = await _client.DeleteAsync("/api/documents/not-a-guid");

        // ASP.NET Core route constraints will reject the request before it reaches the handler.
        response.StatusCode.Should().BeOneOf(HttpStatusCode.BadRequest, HttpStatusCode.NotFound);
    }

    // =========================================================================
    // POST /api/documents/batch
    // =========================================================================

    [Fact]
    public async Task POST_DocumentsBatch_ValidRequest_Returns201WithIds()
    {
        var body = new
        {
            items = new[]
            {
                new { title = "Batch Doc 1", content = "First batch document content.", source = (string?)null, metadata = (object?)null },
                new { title = "Batch Doc 2", content = "Second batch document content.", source = (string?)null, metadata = (object?)null }
            }
        };

        var response = await _client.PostAsJsonAsync("/api/documents/batch", body, JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        var ids = json.GetProperty("ids").EnumerateArray().ToList();
        ids.Should().HaveCount(2);
    }

    // =========================================================================
    // POST /api/search/hybrid
    // =========================================================================

    [Fact]
    public async Task POST_SearchHybrid_Returns200()
    {
        await IndexDocumentAsync("Hybrid Search Doc", "hybrid search uses both keywords and vectors");

        var searchRequest = new
        {
            query = "hybrid search",
            keyword = "keywords",
            topK = 5,
            semanticWeight = 0.7
        };

        var response = await _client.PostAsJsonAsync("/api/search/hybrid", searchRequest, JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // =========================================================================
    // POST /api/search/similar
    // =========================================================================

    [Fact]
    public async Task POST_SearchSimilar_Returns200()
    {
        var id = await IndexDocumentAsync("Similar Doc", "reference document for similarity search");

        var searchRequest = new { documentId = id, topK = 5 };

        var response = await _client.PostAsJsonAsync("/api/search/similar", searchRequest, JsonOptions);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    /// <summary>
    /// Indexes a document via the API and returns its new identifier.
    /// </summary>
    private async Task<Guid> IndexDocumentAsync(string title, string content)
    {
        var body = new { title, content, source = (string?)null, metadata = (object?)null };
        var response = await _client.PostAsJsonAsync("/api/documents", body, JsonOptions);

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        return json.GetProperty("id").GetGuid();
    }
}
