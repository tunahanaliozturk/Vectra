using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Vectra.Domain.Abstractions;
using Vectra.Infrastructure.Caching;
using Vectra.Infrastructure.Embeddings;

namespace Vectra.Infrastructure;

/// <summary>
/// Registers Infrastructure layer services into the DI container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds infrastructure services — embedding providers, caching, HTTP clients — to the
    /// service collection, configured from the supplied <paramref name="configuration"/>.
    /// </summary>
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        // Bind options.
        services.Configure<EmbeddingProviderOptions>(
            configuration.GetSection(EmbeddingProviderOptions.SectionName));

        services.Configure<CacheOptions>(
            configuration.GetSection(CacheOptions.SectionName));

        // Register the typed HttpClient for OpenAI (only wired when OpenAI is the chosen provider,
        // but HttpClientFactory handles idle pooling gracefully).
        services.AddHttpClient<OpenAIEmbeddingProvider>(client =>
        {
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        // Register the concrete embedding provider based on the configured provider name.
        services.AddSingleton<IEmbeddingProvider>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<EmbeddingProviderOptions>>();
            var providerName = options.Value.Provider?.ToLowerInvariant() ?? "openai";

            IEmbeddingProvider inner = providerName switch
            {
                "local" => new LocalEmbeddingProvider(options),
                "openai" => sp.GetRequiredService<OpenAIEmbeddingProvider>(),
                _ => throw new InvalidOperationException(
                    $"Unknown embedding provider '{options.Value.Provider}'. Supported values: 'openai', 'local'.")
            };

            // Wrap with the caching decorator.
            var cache = sp.GetRequiredService<IMemoryCache>();
            var cacheOptions = sp.GetRequiredService<IOptions<CacheOptions>>();

            return new CachedEmbeddingProvider(inner, cache, cacheOptions);
        });

        // Ensure IMemoryCache is available.
        services.AddMemoryCache();

        return services;
    }
}
