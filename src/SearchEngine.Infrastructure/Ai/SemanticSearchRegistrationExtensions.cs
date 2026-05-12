using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OllamaSharp;
using SearchEngine.Application.Ai;

namespace SearchEngine.Infrastructure.Ai;

/// <summary>
/// Registers semantic search services and the configured embedding provider.
/// </summary>
public static class SemanticSearchRegistrationExtensions
{
    private const string OllamaProviderName = "Ollama";

    /// <summary>
    /// Adds semantic search infrastructure using Microsoft.Extensions.AI abstractions.
    /// </summary>
    public static IServiceCollection AddSemanticSearch(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SemanticSearchOptions>(configuration.GetSection(SemanticSearchOptions.SectionName));

        var options = configuration
            .GetSection(SemanticSearchOptions.SectionName)
            .Get<SemanticSearchOptions>() ?? new SemanticSearchOptions();

        if (options.Enabled && IsOllamaProvider(options.Provider))
        {
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(serviceProvider =>
            {
                var semanticOptions = serviceProvider.GetRequiredService<IOptions<SemanticSearchOptions>>().Value;

                // OllamaApiClient implements IEmbeddingGenerator, so the rest of the
                // application stays provider-agnostic behind Microsoft.Extensions.AI.
                return new OllamaApiClient(new Uri(semanticOptions.EndpointUrl), semanticOptions.Model);
            });
        }

        services.AddScoped<ISemanticSearchService>(serviceProvider =>
        {
            var semanticOptions = serviceProvider.GetRequiredService<IOptions<SemanticSearchOptions>>().Value;
            var generator = serviceProvider.GetService<IEmbeddingGenerator<string, Embedding<float>>>();

            return semanticOptions.Enabled && generator is not null
                ? ActivatorUtilities.CreateInstance<SemanticSearchService>(serviceProvider, generator)
                : ActivatorUtilities.CreateInstance<NoOpSemanticSearchService>(serviceProvider);
        });

        return services;
    }

    private static bool IsOllamaProvider(string provider)
    {
        return string.Equals(provider, OllamaProviderName, StringComparison.OrdinalIgnoreCase);
    }
}
