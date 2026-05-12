using FluentAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SearchEngine.Application.Ai;
using SearchEngine.Infrastructure.Ai;

namespace SearchEngine.UnitTests.Infrastructure.Ai;

public sealed class SemanticSearchRegistrationExtensionsTests
{
    [Fact]
    public void AddSemanticSearch_ShouldRegisterNoOpServiceWhenSemanticSearchIsDisabled()
    {
        var provider = BuildServiceProvider(enabled: false);
        using var scope = provider.CreateScope();

        var service = scope.ServiceProvider.GetRequiredService<ISemanticSearchService>();
        var embeddingGenerator = provider.GetService<IEmbeddingGenerator<string, Embedding<float>>>();

        service.Should().BeOfType<NoOpSemanticSearchService>();
        embeddingGenerator.Should().BeNull();
    }

    [Fact]
    public void AddSemanticSearch_ShouldRegisterOllamaEmbeddingGeneratorWhenSemanticSearchIsEnabled()
    {
        var provider = BuildServiceProvider(enabled: true);

        var embeddingGenerator = provider.GetRequiredService<IEmbeddingGenerator<string, Embedding<float>>>();

        embeddingGenerator.GetType().FullName.Should().Be("OllamaSharp.OllamaApiClient");
    }

    private static ServiceProvider BuildServiceProvider(bool enabled)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ai:SemanticSearch:Enabled"] = enabled.ToString(),
                ["Ai:SemanticSearch:Provider"] = "Ollama",
                ["Ai:SemanticSearch:EndpointUrl"] = "http://localhost:11434",
                ["Ai:SemanticSearch:Model"] = "nomic-embed-text-v2-moe"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSemanticSearch(configuration);

        return services.BuildServiceProvider(validateScopes: true);
    }
}
